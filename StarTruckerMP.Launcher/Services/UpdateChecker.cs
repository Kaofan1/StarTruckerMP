using System;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace StarTruckerMP.Launcher.Services;

/// <summary>A newer launcher release found on GitHub.</summary>
internal sealed record LauncherUpdate(
    string Tag,
    string Name,
    Version Version,
    string PageUrl,
    string? PortableUrl,
    string? PortableDigest,
    string? InstallerUrl,
    string? InstallerDigest,
    string? Notes);

/// <summary>
/// Checks GitHub releases for a newer launcher build. A release is published under the tag
/// <c>alpha-v&lt;version&gt;</c>, for example <c>alpha-v1.1.0</c>, and carries the same version the
/// launcher assembly is stamped with. Older releases used a bare build number
/// (<c>alpha-v101</c>), which stands for <c>1.0.101</c>, so they still compare correctly.
/// A locally built launcher (1.0.0) simply reports the newest published release.
/// </summary>
internal static class UpdateChecker
{
    public const string ReleasesPageUrl = "https://github.com/Kaofan1/StarTruckerMP/releases";

    /// <summary>Asset with the portable launcher, used for an in-place update.</summary>
    public const string PortableAssetName = "StarTruckerMP-Launcher-win-x64.zip";

    /// <summary>Fallback asset when the launcher folder cannot be written in place.</summary>
    public const string InstallerAssetName = "StarTruckerMP-Setup.exe";

    private const string RequestUri = "https://api.github.com/repos/Kaofan1/StarTruckerMP/releases?per_page=30";

    private static readonly Regex TagRegex = new(
        @"^alpha-v(?<version>[0-9]+(?:\.[0-9]+){0,2})$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static Version CurrentVersion => typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(1, 0, 0);

    /// <summary>
    /// Reads the version out of a release tag. A dotted tag is that exact version; a bare number is
    /// the old scheme and means <c>1.0.&lt;number&gt;</c>.
    /// </summary>
    private static bool TryReadVersion(string tag, out Version version)
    {
        version = new Version(1, 0, 0);

        var match = TagRegex.Match(tag);
        if (!match.Success)
            return false;

        var text = match.Groups["version"].Value;
        if (text.Contains('.', StringComparison.Ordinal))
        {
            if (!Version.TryParse(text, out var parsed) || parsed is null)
                return false;

            version = parsed;
            return true;
        }

        if (!int.TryParse(text, out var build))
            return false;

        version = new Version(1, 0, build);
        return true;
    }

    /// <summary>
    /// Assembly versions carry four parts and a tag may carry two or three, so the comparison uses
    /// only major, minor and build; otherwise a release tag would look newer than its own build.
    /// </summary>
    private static Version CompareKey(Version version) =>
        new(version.Major, version.Minor, version.Build < 0 ? 0 : version.Build);

    /// <summary>
    /// Returns the newest release newer than this build, or null when the launcher is current.
    /// Throws on transport/API errors so the caller can log a useful message.
    /// </summary>
    public static async Task<LauncherUpdate?> FindUpdateAsync(CancellationToken cancellationToken)
    {
        using var response = await Downloader.Client
            .GetAsync(RequestUri, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"GitHub returned {(int)response.StatusCode} for the release list.");

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(json);

        if (document.RootElement.ValueKind != JsonValueKind.Array)
            return null;

        var current = CompareKey(CurrentVersion);
        LauncherUpdate? newest = null;

        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True)
                continue;

            var tag = release.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() : null;
            if (tag is null)
                continue;

            if (!TryReadVersion(tag, out var version) || CompareKey(version) <= current)
                continue;

            if (newest is not null && CompareKey(version) <= CompareKey(newest.Version))
                continue;

            var name = release.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
            var pageUrl = release.TryGetProperty("html_url", out var urlElement) ? urlElement.GetString() : null;

            var (portableUrl, portableDigest, installerUrl, installerDigest) = ReadAssetUrls(release);
            var notes = release.TryGetProperty("body", out var bodyElement) ? bodyElement.GetString() : null;

            newest = new LauncherUpdate(
                tag,
                string.IsNullOrWhiteSpace(name) ? tag : name,
                version,
                string.IsNullOrWhiteSpace(pageUrl) ? ReleasesPageUrl : pageUrl,
                portableUrl,
                portableDigest,
                installerUrl,
                installerDigest,
                notes);
        }

        return newest;
    }

    /// <summary>
    /// Reads the download links and, when GitHub reports one, the SHA-256 digest of each asset, so
    /// the download can be checked before anything is installed.
    /// </summary>
    private static (string? Portable, string? PortableDigest, string? Installer, string? InstallerDigest)
        ReadAssetUrls(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return (null, null, null, null);

        string? portable = null;
        string? portableDigest = null;
        string? installer = null;
        string? installerDigest = null;

        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
            var url = asset.TryGetProperty("browser_download_url", out var urlElement) ? urlElement.GetString() : null;

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
                continue;

            var digest = asset.TryGetProperty("digest", out var digestElement) &&
                         digestElement.ValueKind == JsonValueKind.String
                ? digestElement.GetString()
                : null;

            if (string.Equals(name, PortableAssetName, StringComparison.OrdinalIgnoreCase))
            {
                portable = url;
                portableDigest = digest;
            }
            else if (string.Equals(name, InstallerAssetName, StringComparison.OrdinalIgnoreCase))
            {
                installer = url;
                installerDigest = digest;
            }
        }

        return (portable, portableDigest, installer, installerDigest);
    }
}
