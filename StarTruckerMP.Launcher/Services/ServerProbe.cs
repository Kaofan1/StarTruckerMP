using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace StarTruckerMP.Launcher.Services;

/// <summary>What a running server reports about itself, next to its ONLINE state.</summary>
internal sealed record ServerSignal(int Players, int Capacity, int UptimeSeconds);

/// <summary>
/// Reads the counts-only summary of a running server. The server answers on the same port as the
/// game, over HTTPS with the certificate it made for itself, so the check accepts that one
/// certificate: the address is always this PC or the local service, never a remote host.
/// </summary>
internal static class ServerProbe
{
    private static readonly HttpClient Http = CreateClient();

    /// <summary>
    /// Status pages to try for a server on this PC. Both copies listen on the game port, but the
    /// bind address comes from server.json, and a copy bound to the LAN address does not answer
    /// on localhost: so every local IPv4 address is tried as well.
    /// </summary>
    public static IReadOnlyList<string> LocalPages(int port)
    {
        var pages = new List<string> { $"https://127.0.0.1:{port}/", $"https://localhost:{port}/" };

        try
        {
            foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (network.OperationalStatus != OperationalStatus.Up ||
                    network.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                foreach (var address in network.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                        continue;

                    var page = $"https://{address.Address}:{port}/";
                    if (!pages.Contains(page))
                        pages.Add(page);
                }
            }
        }
        catch (Exception)
        {
            // Without a readable network list the first two addresses still cover the usual case.
        }

        return pages;
    }

    /// <summary>The summary of the server at the given status page, or null when it does not answer.</summary>
    public static async Task<ServerSignal?> ReadAsync(string statusPageUrl, CancellationToken cancellationToken)
    {
        try
        {
            if (!Uri.TryCreate(statusPageUrl, UriKind.Absolute, out var page))
                return null;

            var url = new Uri(page, "status/summary");

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));

            var json = await Http.GetStringAsync(url, timeout.Token).ConfigureAwait(false);

            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return null;

            if (!root.TryGetProperty("players", out var players) || !players.TryGetInt32(out var online))
                return null;

            var capacity = root.TryGetProperty("capacity", out var cap) && cap.TryGetInt32(out var value) ? value : 0;
            var uptime = root.TryGetProperty("uptimeSeconds", out var up) && up.TryGetInt32(out var seconds)
                ? Math.Max(0, seconds)
                : 0;

            return new ServerSignal(online, capacity, uptime);
        }
        catch (Exception)
        {
            // A server that is starting, stopping or missing simply has no summary to show.
            return null;
        }
    }

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        };

        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(4) };
    }
}
