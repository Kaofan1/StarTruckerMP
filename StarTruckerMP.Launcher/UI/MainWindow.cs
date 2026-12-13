using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using StarTruckerMP.Launcher.Localization;
using StarTruckerMP.Launcher.Models;
using StarTruckerMP.Launcher.Services;

namespace StarTruckerMP.Launcher.UI;

internal sealed partial class MainWindow : Window
{
    private readonly LauncherLogger _log = new();
    private readonly SettingsStore _store = new();
    private readonly ModInstaller _installer;
    private readonly LauncherSettings _settings;

    private GameInstall? _install;
    private bool _busy;
    private LauncherUpdate? _pendingUpdate;
    // Every two minutes, which stays well inside the unauthenticated GitHub rate limit while
    // letting a release that appears mid-session show up without a restart.
    private readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromMinutes(2) };
    private DateTime _lastUpdateCheck = DateTime.MinValue;
    private bool _updateCheckRunning;
    private string? _announcedUpdateTag;
    private bool _updateFailureLogged;
    private LocalServerStatus? _localServer;
    private readonly DispatcherTimer _serverTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _serverProbeRunning;

    private Border? _statusDot;

    /// <summary>Download strips of the client card, the loader card and the update card.</summary>
    private readonly ProgressStrip _modProgress = new();
    private readonly ProgressStrip _loaderProgress = new();
    private readonly ProgressStrip _updateProgress = new();

    private static readonly Regex PercentLine = new(@"(\d{1,3})\s*%", RegexOptions.Compiled);

    private readonly TextBlock _gamePathText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = LauncherTheme.TextBrush
    };

    private readonly TextBlock _modStatusText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = LauncherTheme.MutedBrush
    };

    private readonly TextBlock _loaderStatusText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = LauncherTheme.MutedBrush
    };

    private readonly TextBlock _localServerStatusText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = LauncherTheme.MutedBrush
    };

    /// <summary>Shows which copy the card is driving, so the service and the launcher copy never blur.</summary>
    private readonly TextBlock _localServerPathText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 11.5,
        Foreground = LauncherTheme.MutedBrush
    };

    private readonly Button _serverToggleButton = LauncherTheme.MakeButton(
        Strings.StartLocalServer,
        ActionVariant.Secondary);

    private readonly TextBlock _statusText = new()
    {
        Text = Strings.Standby,
        TextWrapping = TextWrapping.NoWrap,
        Foreground = LauncherTheme.MutedBrush,
        FontSize = 11.5,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock _versionText = new()
    {
        Foreground = LauncherTheme.MutedBrush,
        FontSize = 11.5,
        HorizontalAlignment = HorizontalAlignment.Right
    };

    private readonly Button _languageButton = LauncherTheme.MakeButton(
        "English",
        ActionVariant.Ghost,
        stretch: false);

    private readonly TextBox _logBox = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        FontFamily = LauncherTheme.MonoFont,
        FontSize = 11.5,
        Height = 110,
        Background = new SolidColorBrush(Color.Parse("#070D14")),
        Foreground = LauncherTheme.LogBrush,
        BorderBrush = LauncherTheme.EdgeBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(12, 9)
    };

    private readonly Button _detectButton = LauncherTheme.MakeButton(
        Strings.DetectGame,
        ActionVariant.Secondary,
        stretch: false);

    private readonly Button _browseButton = LauncherTheme.MakeButton(
        Strings.ChooseFolder,
        ActionVariant.Secondary,
        stretch: false);

    private readonly Button _installButton = LauncherTheme.MakeButton(
        Strings.InstallAction,
        ActionVariant.Accent);

    private readonly Button _repairButton = LauncherTheme.MakeButton(
        Strings.RepairMod,
        ActionVariant.Secondary);

    private readonly Button _uninstallButton = LauncherTheme.MakeButton(
        Strings.UninstallAction,
        ActionVariant.Ghost);

    private readonly Button _installLoaderButton = LauncherTheme.MakeButton(
        Strings.InstallAction,
        ActionVariant.Accent);

    private readonly Button _repairLoaderButton = LauncherTheme.MakeButton(
        Strings.RepairLoader,
        ActionVariant.Secondary);

    private readonly Button _uninstallLoaderButton = LauncherTheme.MakeButton(
        Strings.UninstallAction,
        ActionVariant.Ghost);

    private readonly Button _addPluginButton = LauncherTheme.MakeButton(
        Strings.AddPluginAction,
        ActionVariant.Accent);

    private readonly Button _openPluginsButton = LauncherTheme.MakeButton(
        Strings.OpenPluginsFolder,
        ActionVariant.Secondary);

    private readonly Button _removePluginButton = LauncherTheme.MakeButton(
        Strings.RemovePluginAction,
        ActionVariant.Secondary);

    private readonly Button _togglePluginButton = LauncherTheme.MakeButton(
        Strings.DisablePluginAction,
        ActionVariant.Secondary);

    private readonly Button _refreshPluginsButton = LauncherTheme.MakeButton(
        Strings.RefreshPlugins,
        ActionVariant.Ghost,
        stretch: false,
        fontSize: 11.5,
        padding: new Thickness(12, 8));

    private readonly TextBlock _pluginsStatusText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = LauncherTheme.MutedBrush
    };

    private readonly StackPanel _pluginList = new() { Spacing = 4 };

    /// <summary>Path of the plugin row the player picked, so Remove knows what to delete.</summary>
    private string? _selectedPluginPath;

    /// <summary>Shown while the local server runs, so its status page is one click away.</summary>
    private readonly Button _serverPageButton = LauncherTheme.MakeButton(
        LocalServer.StatusPageUrl,
        ActionVariant.Secondary,
        stretch: false,
        fontSize: 12);

    /// <summary>
    /// Status page that answered the last probe, so the button opens an address that works.
    /// The local copy can listen on the LAN address only, and then localhost answers nothing.
    /// </summary>
    private string? _serverPageUrl;

    private readonly Button _openGameFolderButton = LauncherTheme.MakeButton(
        Strings.OpenGameFolder,
        ActionVariant.Secondary,
        icon: IconKind.Folder,
        chevron: true,
        fontSize: 12,
        padding: new Thickness(14, 10));

    private readonly Button _openConfigButton = LauncherTheme.MakeButton(
        Strings.OpenConfig,
        ActionVariant.Secondary,
        icon: IconKind.Settings,
        chevron: true,
        fontSize: 12,
        padding: new Thickness(14, 10));

    /// <summary>Opens server.json of the launcher's own copy.</summary>
    private readonly Button _serverConfigButton = LauncherTheme.MakeButton(
        Strings.EditServerConfig,
        ActionVariant.Ghost,
        stretch: false,
        fontSize: 12);

    private readonly TextBlock _dedicatedStatusText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = LauncherTheme.MutedBrush
    };

    /// <summary>The Program Files installation this card drives, separate from the local copy.</summary>
    private readonly TextBlock _dedicatedPathText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 11.5,
        Foreground = LauncherTheme.MutedBrush
    };

    private readonly Button _dedicatedToggleButton = LauncherTheme.MakeButton(
        Strings.StartDedicatedServer,
        ActionVariant.Secondary);

    private readonly Button _dedicatedConfigButton = LauncherTheme.MakeButton(
        Strings.EditServerConfig,
        ActionVariant.Ghost,
        stretch: false,
        fontSize: 12);

    private readonly Button _dedicatedPageButton = LauncherTheme.MakeButton(
        DedicatedServer.StatusPageUrl,
        ActionVariant.Secondary,
        stretch: false,
        fontSize: 12);

    /// <summary>Shows the address players use for this server, which is not localhost.</summary>
    private readonly TextBlock _dedicatedCaptionText = LauncherTheme.Caption(string.Empty);

    private DedicatedServerStatus? _dedicatedServer;

    private readonly Button _playButton = LauncherTheme.MakeButton(
        Strings.Play,
        ActionVariant.Primary,
        fontSize: 17,
        padding: new Thickness(24, 13));

    private readonly ComboBox _microphoneCombo = LauncherTheme.StyleCombo(new ComboBox
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        MinWidth = 200
    });

    private readonly Button _refreshMicrophoneButton = LauncherTheme.MakeButton(
        Strings.MicRefresh,
        ActionVariant.Ghost,
        stretch: false);

    private readonly CheckBox _steamCheck = LauncherTheme.StyleCheck(new CheckBox
    {
        Content = Wrap(Strings.LaunchThroughSteam)
    });

    private readonly CheckBox _sslCheck = LauncherTheme.StyleCheck(new CheckBox
    {
        Content = Wrap(Strings.IgnoreSsl)
    });

    private readonly CheckBox _closeCheck = LauncherTheme.StyleCheck(new CheckBox
    {
        Content = Wrap(Strings.CloseAfterLaunch)
    });

    public MainWindow(LauncherLogger? log = null)
    {
        if (log is not null)
            _log = log;

        _settings = _store.Load();
        Strings.Set(Strings.Parse(_settings.Language));
        _installer = new ModInstaller(_log);

        Title = "Star Trucker Multiplayer";
        Width = 1180;
        Height = 720;
        MinWidth = 1000;
        MinHeight = 660;
        RestoreSavedSize();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = LauncherTheme.SpaceBrush;

        // The launcher paints its own title bar, so the system chrome is dropped and the
        // dashboard owns the header, the rail and the window buttons.
        SystemDecorations = SystemDecorations.Full;
        ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaChromeHints = Avalonia.Platform.ExtendClientAreaChromeHints.NoChrome;
        ExtendClientAreaTitleBarHeightHint = -1;

        _steamCheck.IsChecked = _settings.LaunchThroughSteam;
        _sslCheck.IsChecked = _settings.IgnoreSslValidation;
        _closeCheck.IsChecked = _settings.CloseLauncherAfterLaunch;
        _versionText.Text = $"Launcher v{GetType().Assembly.GetName().Version?.ToString(3) ?? "1.0.0"}  ·  github.com/Kaofan1/StarTruckerMP";
        Content = BuildLayout();

        var history = _log.Snapshot();
        if (history.Count > 0)
            _logBox.Text = string.Join(Environment.NewLine, history.Skip(Math.Max(0, history.Count - 300)));

        _microphoneCombo.ItemTemplate = new FuncDataTemplate<MicrophoneEntry>((entry, _) =>
            new TextBlock { Text = entry?.Display ?? string.Empty });

        RefreshMicrophoneList();
        TryApplyWindowIcon();

        WireEvents();

        _languageButton.HorizontalAlignment = HorizontalAlignment.Right;
        _languageButton.Margin = new Thickness(0, 0, 0, 2);
        _languageButton.Flyout = BuildLanguageMenu();
        UpdateLanguageButton();
        _log.Log(Strings.LanguageActive(Strings.Current));

        _log.LineWritten += OnLogLine;

        // The release list is polled while the window is open, so a new build shows up
        // without closing and reopening the launcher.
        _updateTimer.Tick += (_, _) => _ = CheckForUpdatesAsync(logUpToDate: false);
        _serverTimer.Tick += (_, _) =>
        {
            RefreshLocalServerState();
            RefreshDedicatedServerState();
        };

        Opened += (_, _) =>
        {
            RestoreSavedPosition();
            FitToWorkingArea();
            _ = BootAsync();
        };
        // Coming back to the launcher is the moment a player looks for an update again, so a
        // stale answer from minutes ago is refreshed right away.
        Activated += (_, _) =>
        {
            if (DateTime.UtcNow - _lastUpdateCheck > TimeSpan.FromSeconds(30))
                _ = CheckForUpdatesAsync(logUpToDate: false);
        };
        Closing += (_, _) =>
        {
            _updateTimer.Stop();
            _serverTimer.Stop();
            SaveSettings();
        };
    }

    private static TextBlock Wrap(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5,
        Foreground = LauncherTheme.MutedBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    private void WireEvents()
    {
        _detectButton.Click += (_, _) => DetectGame();
        _browseButton.Click += async (_, _) => await BrowseGameAsync();
        _refreshMicrophoneButton.Click += (_, _) => RefreshMicrophoneList();
        _installButton.Click += async (_, _) => await InstallModAsync();
        _repairButton.Click += async (_, _) => await RepairModAsync();
        _uninstallButton.Click += async (_, _) => await UninstallModAsync();
        _installLoaderButton.Click += async (_, _) => await InstallLoaderAsync();
        _repairLoaderButton.Click += async (_, _) => await RepairLoaderAsync();
        _uninstallLoaderButton.Click += async (_, _) => await UninstallLoaderAsync();
        _addPluginButton.Click += async (_, _) => await AddPluginAsync();
        _removePluginButton.Click += async (_, _) => await RemovePluginAsync();
        _togglePluginButton.Click += async (_, _) => await TogglePluginAsync();
        _openPluginsButton.Click += (_, _) => OpenPluginsFolder();
        _refreshPluginsButton.Click += (_, _) => RefreshPlugins();
        _serverPageButton.Click += (_, _) => OpenServerPage();
        _playButton.Click += async (_, _) => await PlayAsync();
        _openGameFolderButton.Click += (_, _) => OpenPath(_install?.Path);
        _openConfigButton.Click += (_, _) => OpenPath(_install is null ? null : PluginConfigWriter.GetConfigPath(_install.Path));
        _serverToggleButton.Click += async (_, _) => await ToggleLocalServerAsync();
        _serverConfigButton.Click += (_, _) => OpenServerConfig();
        _dedicatedToggleButton.Click += async (_, _) => await ToggleDedicatedServerAsync();
        _dedicatedConfigButton.Click += (_, _) => OpenDedicatedConfig();
        _dedicatedPageButton.Click += (_, _) => OpenDedicatedServerPage();
    }

    private void DetectGame()
    {
        _install = GameLocator.Locate(_settings.GamePath);

        if (_install is null)
        {
            _settings.GamePath = null;
            _gamePathText.Text = Strings.GameNotFoundHint;
            _gamePathText.Foreground = LauncherTheme.AmberBrush;
            _log.Log(Strings.GameNotDetected);
        }
        else
        {
            _settings.GamePath = _install.Path;
            _gamePathText.Text = _install.Path;
            _gamePathText.Foreground = LauncherTheme.TextBrush;
            _log.Log(Strings.GameDetected(_install.Path));

            if (_install.Warning is not null)
                _log.Log(Strings.WarningPrefix + _install.Warning);
        }

        RefreshModState();
        SaveSettings();
    }

    private async System.Threading.Tasks.Task BrowseGameAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select the Star Trucker folder (the one with Star Trucker.exe)",
            AllowMultiple = false
        });

        var localPath = folders.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(localPath))
            return;

        var install = GameInstall.FromPath(localPath);
        if (install is null)
        {
            _log.Log(Strings.FolderHasNoGame);
            return;
        }

        _settings.GamePath = install.Path;
        _store.Save(_settings);
        DetectGame();
    }

    private async System.Threading.Tasks.Task InstallModAsync()
    {
        if (_install is null || _busy)
            return;

        // Install only fills what is missing; repairing and updating is the button next to it.
        if (ModInstaller.HasPlugin(_install.Path) && ModInstaller.HasOverlay(_install.Path) && ModInstaller.HasBepInEx(_install.Path))
        {
            _log.Log(Strings.ModAlreadyInstalled);
            return;
        }

        SetBusy(true, Strings.ModInstalling);

        var gamePath = _install.Path;
        var progress = ProgressFor(_modProgress);

        try
        {
            // The loader is a separate, optional component: the client installer never downloads
            // BepInEx, and the launcher itself works without either of them.
            await System.Threading.Tasks.Task.Run(async () =>
            {
                await StarTruckerMP.Launcher.Mod.BepInExRuntime.InstallAsync(
                    gamePath,
                    StarTruckerMP.Launcher.Mod.BepInExRuntime.DefaultPayloadRoot,
                    progress,
                    System.Threading.CancellationToken.None);

                await _installer.InstallAsync(gamePath, progress, System.Threading.CancellationToken.None);
            });
            _log.Log(Strings.ModInstallCompleted);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.ModInstallFailed(exception.Message));
        }
        finally
        {
            _modProgress.Clear();
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    /// <summary>
    /// Installs only the BepInEx loader. Separate from <see cref="InstallModAsync"/> so a missing
    /// client package, or a player who only wants the loader, never blocks this step.
    /// </summary>
    private async System.Threading.Tasks.Task InstallLoaderAsync()
    {
        if (_install is null || _busy)
            return;

        SetBusy(true, Strings.LoaderInstalling);

        var gamePath = _install.Path;
        var progress = ProgressFor(_loaderProgress);

        try
        {
            await System.Threading.Tasks.Task.Run(async () =>
                await StarTruckerMP.Launcher.Mod.BepInExRuntime.InstallAsync(
                    gamePath,
                    StarTruckerMP.Launcher.Mod.BepInExRuntime.DefaultPayloadRoot,
                    progress,
                    System.Threading.CancellationToken.None));

            _log.Log(Strings.LoaderInstallCompleted);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.LoaderInstallFailed(exception.Message));
        }
        finally
        {
            _loaderProgress.Clear();
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    /// <summary>Reopens the launcher with the size it was left at.</summary>
    private void RestoreSavedSize()
    {
        if (_settings.WindowWidth is not double width || _settings.WindowHeight is not double height)
            return;

        Width = Math.Max(MinWidth, width);
        Height = Math.Max(MinHeight, height);
    }

    /// <summary>
    /// Reopens the launcher where it was left, but only when that spot is still on a screen -
    /// a monitor unplugged since the last run must not leave the window off the desktop.
    /// </summary>
    private void RestoreSavedPosition()
    {
        if (_settings.WindowX is not int x || _settings.WindowY is not int y)
            return;

        try
        {
            var scale = RenderScaling;
            var rect = new PixelRect(
                x,
                y,
                (int)Math.Round(Width * scale),
                (int)Math.Round(Height * scale));

            var onScreen = Screens.All.Any(screen =>
            {
                var area = screen.WorkingArea;
                return rect.X < area.Right && rect.Right > area.X && rect.Y < area.Bottom && rect.Bottom > area.Y;
            });

            if (!onScreen)
                return;

            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(x, y);
        }
        catch
        {
            // Placement is a convenience: fall back to the default centred window.
        }
    }

    /// <summary>
    /// The window is sized for the full dashboard; on a screen with a smaller work area it
    /// shrinks to fit instead of hanging off the desktop, and the columns scroll again.
    /// </summary>
    private void FitToWorkingArea()
    {
        try
        {
            var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen is null)
                return;

            var scale = RenderScaling;
            var area = screen.WorkingArea;
            var available = area.Height / scale;

            if (Height > available - 40)
                Height = Math.Max(MinHeight, available - 40);

            // Keep the title bar reachable when the window is as tall as the work area.
            var physicalHeight = (int)Math.Round(Height * scale);
            var maxTop = area.Y + area.Height - physicalHeight - 4;
            var top = Math.Max(area.Y, Math.Min(Position.Y, maxTop));

            if (top != Position.Y)
                Position = new PixelPoint(Position.X, top);
        }
        catch
        {
            // Screen information is best effort; the fixed size is a safe fallback.
        }
    }

    /// <summary>Rebuilds the microphone picker from the devices Windows currently reports.</summary>
    private void RefreshMicrophoneList()
    {
        var selected = GetSelectedMicrophone();
        var devices = AudioDevices.CaptureDeviceNames();

        var items = new List<MicrophoneEntry> { new(Strings.MicSystemDefault, string.Empty) };
        items.AddRange(devices.Select(name => new MicrophoneEntry(name, name)));

        // A device that is unplugged right now stays visible, so the saved choice is not lost.
        if (selected.Length > 0 && devices.All(name => !string.Equals(name, selected, StringComparison.OrdinalIgnoreCase)))
            items.Add(new MicrophoneEntry(selected, selected));

        _microphoneCombo.ItemsSource = null;
        _microphoneCombo.ItemsSource = items;
        _microphoneCombo.SelectedItem = items.FirstOrDefault(entry =>
            string.Equals(entry.Value, selected, StringComparison.OrdinalIgnoreCase)) ?? items[0];
    }

    private string GetSelectedMicrophone() =>
        (_microphoneCombo.SelectedItem as MicrophoneEntry)?.Value ?? _settings.MicrophoneDeviceName ?? string.Empty;

    /// <summary>Renders the header mark into a window icon so the taskbar is not blank either.</summary>
    private void TryApplyWindowIcon()
    {
        try
        {
            const int size = 64;
            var logo = LogoMark.Create(size);
            logo.Measure(new Size(size, size));
            logo.Arrange(new Rect(0, 0, size, size));

            var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
            bitmap.Render(logo);
            Icon = new WindowIcon(bitmap);
        }
        catch
        {
            // The header mark is the important part; the taskbar icon is a bonus.
        }
    }

    private sealed record MicrophoneEntry(string Display, string Value)
    {
        public override string ToString() => Display;
    }

    private MenuFlyout BuildLanguageMenu()
    {
        var menu = new MenuFlyout();

        foreach (var language in new[] { AppLanguage.English, AppLanguage.Polish })
        {
            var isCurrent = Strings.Current == language;

            var header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    FlagIcon.Create(language),
                    new TextBlock
                    {
                        Text = Strings.LanguageName(language),
                        FontSize = 12.5,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };

            if (isCurrent)
                header.Children.Add(new TextBlock
                {
                    Text = "✓",
                    FontSize = 12,
                    Foreground = LauncherTheme.AmberBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });

            var item = new MenuItem { Header = header };

            var target = language;
            item.Click += (_, _) => SwitchLanguage(target);
            menu.Items.Add(item);
        }

        return menu;
    }

    /// <summary>Header button always shows the flag and name of the selected language.</summary>
    private void UpdateLanguageButton()
    {
        if (_languageButton.Content is not Border surface)
            return;

        surface.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                FlagIcon.Create(Strings.Current),
                new TextBlock
                {
                    Text = Strings.LanguageName(Strings.Current),
                    FontSize = 12.5,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = LauncherTheme.MutedBrush,
                    VerticalAlignment = VerticalAlignment.Center
                },
                new TextBlock
                {
                    Text = "▾",
                    FontSize = 10,
                    Foreground = LauncherTheme.MutedBrush,
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };
    }

    /// <summary>
    /// Every label is built from <see cref="Strings"/> at construction time, so a language
    /// change recreates the window and hands it the same logger to keep the session log.
    /// </summary>
    private void SwitchLanguage(AppLanguage language)
    {
        if (Strings.Current == language)
            return;

        Strings.Set(language);
        _settings.Language = Strings.StorageCode(language);
        _store.Save(_settings);
        _log.Log(Strings.LanguageSwitched(language));

        // The replacement window restores geometry from the settings, so store it first.
        SaveSettings();

        var replacement = new MainWindow(_log);
        replacement.Show();
        Close();
    }

    private async System.Threading.Tasks.Task CheckForUpdatesAsync(bool logUpToDate = true)
    {
        // Installing the mod or updating the launcher keeps the network and the log to itself.
        if (_busy || _updateCheckRunning)
            return;

        if (logUpToDate)
            _log.Log(Strings.UpdateChecking);

        _updateCheckRunning = true;
        _lastUpdateCheck = DateTime.UtcNow;

        try
        {
            var update = await UpdateChecker.FindUpdateAsync(System.Threading.CancellationToken.None);

            if (update is null)
            {
                _pendingUpdate = null;

                // The card stays in the rail either way: with nothing to install it says the
                // running build is the newest, which is the answer a player opens it for.
                ShowUpdateBadge(null);

                // A release can be deleted or rolled back, so the poll keeps running until one
                // is actually found.
                _updateTimer.Start();

                if (logUpToDate)
                    _log.Log(Strings.UpToDate(UpdateChecker.CurrentVersion.ToString(3)));

                return;
            }

            _pendingUpdate = update;
            ShowUpdateBadge(update);

            // Announced once per release, whether the check ran at boot, on the timer or by hand,
            // so the log always explains where the banner came from. Finding it also stops the
            // poll: there is nothing newer to look for until this update is installed.
            if (!string.Equals(_announcedUpdateTag, update.Tag, StringComparison.Ordinal))
            {
                _announcedUpdateTag = update.Tag;
                _log.Log(Strings.UpdateFound(update.Name, update.Tag, update.PageUrl));
            }

            _updateTimer.Stop();

            // Finding an update only fills the card and the banner: nothing is downloaded or
            // installed until the player presses "Update now", so a background check can never
            // restart the launcher on its own.
        }
        catch (Exception exception)
        {
            // A failed update check must never get in the way of launching the game, but the
            // first one is worth a line: silence is what made a missed release look invisible.
            if (logUpToDate || !_updateFailureLogged)
                _log.Log(Strings.UpdateCheckSkipped(exception.Message));

            _updateFailureLogged = true;
        }
        finally
        {
            _updateCheckRunning = false;
        }
    }

    /// <summary>
    /// Fills the rail badge and the popup behind it for both states: a pending release with its
    /// changelog and download button, or the news that this build is already the newest one.
    /// The dashboard used to grow a whole card for it, which pushed the tiles down.
    /// </summary>
    private void ShowUpdateBadge(LauncherUpdate? update)
    {
        if (_railUpdateButton is null)
            return;

        var hasUpdate = update is not null;

        if (_updateBadgeKicker is not null)
        {
            _updateBadgeKicker.Text = hasUpdate ? Strings.UpdateBadgeKicker : Strings.UpdateBadgeCurrentKicker;
            _updateBadgeKicker.Foreground = hasUpdate ? LauncherTheme.AmberBrush : LauncherTheme.TealBrush;
        }

        if (_updateBadgeKickerDot is not null)
            _updateBadgeKickerDot.Background = hasUpdate ? LauncherTheme.AmberBrush : LauncherTheme.TealBrush;

        if (_updateBadgeTitle is not null)
        {
            _updateBadgeTitle.Text = hasUpdate
                ? update!.Name
                : Strings.UpdateBadgeCurrentTitle(UpdateChecker.CurrentVersion.ToString(3));
        }

        if (_updateBadgeNotes is not null)
            _updateBadgeNotes.Text = hasUpdate ? FormatNotes(update!.Notes) : Strings.UpdateBadgeCurrentHint;

        if (_updateBadgeAction is not null)
            _updateBadgeAction.IsVisible = hasUpdate;

        // The dot and the amber tint mean "something to install", so neither is shown when the
        // launcher is current.
        if (_railUpdateDot is not null)
            _railUpdateDot.IsVisible = hasUpdate;

        // The sidebar row says the state in one word: a release is waiting, or this build is it.
        if (_railUpdateSubtitle is not null)
        {
            _railUpdateSubtitle.Text = hasUpdate
                ? Strings.NavUpdateReady
                : $"v{UpdateChecker.CurrentVersion.ToString(3)}";
            _railUpdateSubtitle.Foreground = hasUpdate ? LauncherTheme.AmberBrush : LauncherTheme.DimBrush;
        }

        if (_railUpdateIconBrush is not null)
            _railUpdateIconBrush.Color = hasUpdate ? LauncherTheme.AmberColor : LauncherTheme.TealColor;

        _railUpdateButton.IsVisible = true;
        _railUpdateButton.IsEnabled = !_busy;
        ToolTip.SetTip(_railUpdateButton, hasUpdate ? Strings.UpdateBadgeHint : Strings.UpdateBadgeStatusHint);
    }

    /// <summary>
    /// GitHub writes the release notes as Markdown with author and commit links. The popup
    /// has one narrow column, so headings, bullets and links are reduced to plain lines.
    /// </summary>
    private static string FormatNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
            return Strings.UpdateNoNotes;

        var lines = new List<string>();

        foreach (var raw in notes.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();

            if (line.StartsWith("## ", StringComparison.Ordinal) || line.StartsWith("### ", StringComparison.Ordinal))
                line = line.TrimStart('#').Trim();
            else if (line.StartsWith("* ", StringComparison.Ordinal) || line.StartsWith("- ", StringComparison.Ordinal))
                line = "• " + line[2..].Trim();

            line = line.Replace("**", string.Empty).Replace("`", string.Empty);

            // Generated notes end each entry with "by @author in <commit url>" - useless here.
            line = Regex.Replace(line, @"\s+by\s+@\S+\s+in\s+https?://\S+$", string.Empty).Trim();

            // GitHub's own "Full Changelog" line points at this repository, so only the tags stay.
            line = Regex.Replace(line, @"^Full Changelog:\s*", Strings.UpdateCompareLabel + " ", RegexOptions.IgnoreCase);
            line = line.Replace("https://github.com/Kaofan1/StarTruckerMP/compare/", string.Empty)
                .Replace("https://github.com/Kaofan1/StarTruckerMP/", string.Empty)
                .Replace("https://github.com/", string.Empty)
                .Trim();

            if (line.Length > 0)
                lines.Add(line);
        }

        var text = string.Join(Environment.NewLine, lines);
        if (text.Length == 0)
            return Strings.UpdateNoNotes;

        return text.Length > 1200 ? text[..1200].TrimEnd() + "…" : text;
    }

    /// <summary>
    /// Clicks on the update banner download the release and let a helper replace the
    /// launcher files after this window closes, so the new build starts on its own.
    /// </summary>
    private async System.Threading.Tasks.Task UpdateLauncherAsync()
    {
        if (_pendingUpdate is null)
        {
            OpenUpdatePage();
            return;
        }

        if (_busy)
            return;

        // A release can appear on GitHub a few seconds before its files finish uploading, and the
        // cached card would then carry no download link. The release is read again right here, so
        // the button always works from fresh data.
        try
        {
            var latest = await UpdateChecker.FindUpdateAsync(System.Threading.CancellationToken.None);

            if (latest is null)
            {
                await CheckForUpdatesAsync(logUpToDate: false);
                _log.Log(Strings.UpToDate(UpdateChecker.CurrentVersion.ToString(3)));
                return;
            }

            if (latest.PortableUrl is null && latest.InstallerUrl is null)
            {
                _log.Log(Strings.UpdateFailed(Strings.UpdateAssetMissing));
                return;
            }

            _pendingUpdate = latest;
            await StageAndRestartAsync(latest);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.UpdateFailed(exception.Message));
        }
    }

    /// <summary>
    /// Downloads the release and lets a helper replace the launcher files after this window closes,
    /// so the new build starts on its own. The update check and the banner button both end here.
    /// </summary>
    private async System.Threading.Tasks.Task StageAndRestartAsync(LauncherUpdate update)
    {
        SetBusy(true, Strings.UpdateDownloading(update.Name));
        if (_railUpdateButton is not null)
            _railUpdateButton.IsEnabled = false;

        try
        {
            await LauncherUpdater.StageAsync(update, ProgressFor(_updateProgress), System.Threading.CancellationToken.None);

            _log.Log(Strings.UpdateReady(update.Name));
            SetBusy(false, Strings.UpdateReady(update.Name));

            // Give the helper a moment to arm itself before the files get unlocked.
            await System.Threading.Tasks.Task.Delay(900);
            Close();
        }
        catch (Exception exception)
        {
            _log.Log(Strings.UpdateFailed(exception.Message));
            _updateProgress.Clear();
            SetBusy(false, string.Empty);
            if (_railUpdateButton is not null)
                _railUpdateButton.IsEnabled = true;
        }
    }

    /// <summary>Progress that also drives the strip of a card, so a long job shows up there.</summary>
    private IProgress<string> ProgressFor(ProgressStrip strip) =>
        new Progress<string>(message =>
        {
            _log.Log(message);
            TrackProgress(message, strip);
        });

    /// <summary>A "… 40%" line fills the strip; any other line keeps it dim and full.</summary>
    private static void TrackProgress(string message, ProgressStrip strip)
    {
        var match = PercentLine.Match(message);
        if (match.Success && int.TryParse(match.Groups[1].Value, out var percent))
            strip.SetPercent(percent);
        else
            strip.Begin();
    }

    /// <summary>Reads the live server state; a timer keeps it current even if the server was started outside the launcher.</summary>
    private void RefreshLocalServerState()
    {
        if (_busy)
            return;

        var status = LocalServer.Detect();
        _localServer = status;
        _serverPageButton.IsVisible = status.State == LocalServerState.Running;
        _localServerPathText.Text = Strings.LocalServerFolderPath(LocalServer.InstallDirectory);

        switch (status.State)
        {
            case LocalServerState.Running:
                _localServerStatusText.Text = Strings.LocalServerRunning(status.ProcessId);
                _localServerStatusText.Foreground = LauncherTheme.TealBrush;
                SetButtonText(_serverToggleButton, Strings.StopLocalServer);
                break;

            case LocalServerState.Stopped:
                _localServerStatusText.Text = Strings.LocalServerStopped;
                _localServerStatusText.Foreground = LauncherTheme.AmberBrush;
                SetButtonText(_serverToggleButton, Strings.StartLocalServer);
                break;

            default:
                _localServerStatusText.Text = Strings.LocalServerMissing;
                _localServerStatusText.Foreground = LauncherTheme.MutedBrush;
                SetButtonText(_serverToggleButton, Strings.StartLocalServer);
                break;
        }

        RefreshOverview();
        ProbeServer();
    }

    /// <summary>
    /// Reads the player count and uptime from a running server, so the tile shows the real load
    /// and not only the fact that a process exists. A server that does not answer keeps the
    /// process state, because the HTTPS port can be busy for a moment while it starts.
    /// </summary>
    private void ProbeServer()
    {
        if (_serverProbeRunning)
            return;

        var pages = new List<string>();
        var localPages = new List<string>();

        if (_localServer?.State == LocalServerState.Running)
        {
            localPages.AddRange(ServerProbe.LocalPages(LocalServer.Port));
            pages.AddRange(localPages);
        }

        if (_dedicatedServer?.State == DedicatedServerState.Running)
        {
            var dedicatedPage = _dedicatedServer?.StatusPageUrl ?? DedicatedServer.StatusPageUrl;
            if (!pages.Contains(dedicatedPage))
                pages.Add(dedicatedPage);
        }

        if (pages.Count == 0)
        {
            if (LiveServerSignal is not null)
            {
                LiveServerSignal = null;
                RefreshOverview();
            }

            return;
        }

        _serverProbeRunning = true;

        _ = System.Threading.Tasks.Task.Run(async () =>
        {
            ServerSignal? signal = null;
            string? answeredPage = null;
            foreach (var page in pages)
            {
                signal = await ServerProbe.ReadAsync(page, System.Threading.CancellationToken.None);
                if (signal is not null)
                {
                    answeredPage = page;
                    break;
                }
            }

            var localAnswer = answeredPage is not null && localPages.Contains(answeredPage) ? answeredPage : null;

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _serverProbeRunning = false;
                LiveServerSignal = signal;
                ShowServerPageUrl(localAnswer);
                RefreshOverview();
            });
        });
    }

    /// <summary>
    /// Reads the Program Files installation. It is a different server from the launcher copy even
    /// though both listen on 7777, so this card reports only the service and its own paths.
    /// </summary>
    private void RefreshDedicatedServerState()
    {
        if (_busy)
            return;

        var status = DedicatedServer.Detect();
        _dedicatedServer = status;
        _dedicatedPageButton.IsVisible = status.State == DedicatedServerState.Running;
        _dedicatedToggleButton.IsVisible = status.State != DedicatedServerState.Missing;
        _dedicatedConfigButton.IsVisible = status.State != DedicatedServerState.Missing;
        _dedicatedPathText.Text = Strings.DedicatedServerInstallFolder(DedicatedServer.InstallDirectory);
        SetButtonText(_dedicatedPageButton, status.StatusPageUrl);
        _dedicatedCaptionText.Text = Strings.DedicatedServerCaption(status.StatusPageUrl);

        switch (status.State)
        {
            case DedicatedServerState.Running:
                _dedicatedStatusText.Text = Strings.DedicatedServerRunning(status.ProcessId);
                _dedicatedStatusText.Foreground = LauncherTheme.TealBrush;
                SetButtonText(_dedicatedToggleButton, Strings.StopDedicatedServer);
                break;

            case DedicatedServerState.Stopped:
                _dedicatedStatusText.Text = Strings.DedicatedServerStopped;
                _dedicatedStatusText.Foreground = LauncherTheme.AmberBrush;
                SetButtonText(_dedicatedToggleButton, Strings.StartDedicatedServer);
                break;

            default:
                _dedicatedStatusText.Text = Strings.DedicatedServerMissing;
                _dedicatedStatusText.Foreground = LauncherTheme.MutedBrush;
                SetButtonText(_dedicatedToggleButton, Strings.StartDedicatedServer);
                break;
        }
    }

    private async System.Threading.Tasks.Task ToggleDedicatedServerAsync()
    {
        if (_busy)
            return;

        var status = _dedicatedServer ?? DedicatedServer.Detect();
        if (status.State == DedicatedServerState.Missing)
            return;

        var running = status.State == DedicatedServerState.Running;
        SetBusy(true, running ? Strings.StopDedicatedServer : Strings.StartDedicatedServer);

        try
        {
            // sc start and stop may sit behind a UAC prompt, so the UI thread stays free.
            var result = await System.Threading.Tasks.Task.Run(() => running ? DedicatedServer.Stop() : DedicatedServer.Start());

            switch (result)
            {
                case ServiceActionResult.Success:
                    _log.Log(running ? Strings.DedicatedServerStoppedLog : Strings.DedicatedServerStartedLog);
                    break;

                case ServiceActionResult.NeedsElevation:
                    _log.Log(Strings.DedicatedServerNeedsAdmin);
                    break;

                default:
                    _log.Log(Strings.DedicatedServerTimeout);
                    break;
            }
        }
        catch (Exception exception)
        {
            _log.Log(Strings.DedicatedServerFailed(exception.Message));
        }
        finally
        {
            SetBusy(false, string.Empty);
            RefreshDedicatedServerState();
            RefreshLocalServerState();
        }
    }

    private void OpenDedicatedConfig()
    {
        try
        {
            if (!DedicatedServer.OpenConfig())
                _log.Log(Strings.DedicatedServerConfigMissing);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.DedicatedServerConfigFailed(exception.Message));
        }
    }

    /// <summary>
    /// Pulls a newer local server package on start, so the card never runs last release's build.
    /// A running server is left alone: Windows keeps its files locked until it stops.
    /// </summary>
    private async System.Threading.Tasks.Task UpdateLocalServerAsync()
    {
        if (_busy)
            return;

        try
        {
            var tag = await LocalServer.UpdateIfOutdatedAsync(
                new Progress<string>(_log.Log),
                System.Threading.CancellationToken.None);

            if (string.IsNullOrEmpty(tag))
                return;

            // The timer may fire while the package is unpacking, so refresh once more.
            _log.Log(Strings.LocalServerUpdated(tag));
            RefreshLocalServerState();
        }
        catch (Exception exception)
        {
            // An update problem must never block the launcher; the start path retries it.
            _log.Log(Strings.LocalServerUpdateFailed(exception.Message));
        }
    }

    private void OpenServerConfig()
    {
        try
        {
            if (!LocalServer.OpenConfig())
                _log.Log(Strings.LocalServerConfigMissing);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.LocalServerConfigFailed(exception.Message));
        }
    }

    private async System.Threading.Tasks.Task ToggleLocalServerAsync()
    {
        if (_busy)
            return;

        var status = _localServer ?? LocalServer.Detect();

        if (status.State == LocalServerState.Running)
        {
            SetBusy(true, Strings.StopLocalServer);

            try
            {
                if (LocalServer.Stop())
                    _log.Log(Strings.LocalServerStoppedLog);
                else
                    _log.Log(Strings.LocalServerStopFailed);
            }
            catch (Exception exception)
            {
                _log.Log(Strings.LocalServerStopFailed + " " + exception.Message);
            }
            finally
            {
                SetBusy(false, string.Empty);
                RefreshLocalServerState();
            }

            return;
        }

        // The dedicated service owns port 7777 while it runs, so the launcher copy cannot start.
        if (DedicatedServer.Detect().State == DedicatedServerState.Running)
        {
            _log.Log(Strings.LocalServerPortTakenByDedicated);
            return;
        }

        SetBusy(true, Strings.LocalServerLookingUp);

        try
        {
            var started = await LocalServer.StartAsync(new Progress<string>(_log.Log), System.Threading.CancellationToken.None);
            _log.Log(Strings.LocalServerStarted(started.ExecutablePath ?? string.Empty));
            SetBusy(false, Strings.LocalServerRunning(started.ProcessId));
        }
        catch (Exception exception)
        {
            _log.Log(Strings.LocalServerStartFailed(exception.Message));
            SetBusy(false, string.Empty);
        }

        RefreshLocalServerState();
    }

    /// <summary>
    /// Repair keeps install and update apart: the plugin folder is deleted first, so a half-copied
    /// or hand-edited install cannot survive the download.
    /// </summary>
    private async System.Threading.Tasks.Task RepairModAsync()
    {
        if (_install is null || _busy)
            return;

        var gamePath = _install.Path;

        if (ModInstaller.IsGameRunning())
        {
            _log.Log(Strings.GameRunningBlock);
            return;
        }

        SetBusy(true, Strings.ModRepairing);

        var progress = new Progress<string>(message => _log.Log(message));

        try
        {
            await System.Threading.Tasks.Task.Run(async () =>
            {
                await StarTruckerMP.Launcher.Mod.BepInExRuntime.InstallAsync(
                    gamePath,
                    StarTruckerMP.Launcher.Mod.BepInExRuntime.DefaultPayloadRoot,
                    progress,
                    System.Threading.CancellationToken.None);

                ModInstaller.Uninstall(gamePath);
                await _installer.InstallAsync(gamePath, progress, System.Threading.CancellationToken.None);
            });

            _log.Log(Strings.ModRepairCompleted);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.ModRepairFailed(exception.Message));
        }
        finally
        {
            _modProgress.Clear();
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    private async System.Threading.Tasks.Task UninstallModAsync()
    {
        if (_install is null || _busy)
            return;

        var gamePath = _install.Path;

        if (!ModInstaller.IsModInstalled(gamePath))
        {
            _log.Log(Strings.ModUninstallSkipped);
            return;
        }

        if (ModInstaller.IsGameRunning())
        {
            _log.Log(Strings.GameRunningBlock);
            return;
        }

        if (!await ConfirmDialog.AskAsync(
                this,
                Strings.ModUninstallConfirmTitle,
                Strings.ModUninstallConfirm(gamePath),
                Strings.UninstallAction,
                Strings.CancelAction))
        {
            _log.Log(Strings.UninstallCancelled);
            return;
        }

        SetBusy(true, Strings.ModUninstalling);

        try
        {
            var removed = await System.Threading.Tasks.Task.Run(() => ModInstaller.Uninstall(gamePath));
            _log.Log(removed ? Strings.ModUninstallCompleted : Strings.ModUninstallSkipped);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.ModUninstallFailed(exception.Message));
        }
        finally
        {
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    private async System.Threading.Tasks.Task RepairLoaderAsync()
    {
        if (_install is null || _busy)
            return;

        var gamePath = _install.Path;

        if (ModInstaller.IsGameRunning())
        {
            _log.Log(Strings.GameRunningBlock);
            return;
        }

        SetBusy(true, Strings.LoaderRepairing);

        var progress = new Progress<string>(message => _log.Log(message));

        try
        {
            await System.Threading.Tasks.Task.Run(async () =>
            {
                StarTruckerMP.Launcher.Mod.BepInExRuntime.Uninstall(gamePath);

                await StarTruckerMP.Launcher.Mod.BepInExRuntime.InstallAsync(
                    gamePath,
                    StarTruckerMP.Launcher.Mod.BepInExRuntime.DefaultPayloadRoot,
                    progress,
                    System.Threading.CancellationToken.None);
            });

            _log.Log(Strings.LoaderRepairCompleted);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.LoaderRepairFailed(exception.Message));
        }
        finally
        {
            _loaderProgress.Clear();
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    private async System.Threading.Tasks.Task UninstallLoaderAsync()
    {
        if (_install is null || _busy)
            return;

        var gamePath = _install.Path;

        if (!ModInstaller.HasBepInEx(gamePath) && !ModInstaller.HasMonoBepInEx(gamePath))
        {
            _log.Log(Strings.LoaderNotInstalled);
            return;
        }

        if (ModInstaller.IsGameRunning())
        {
            _log.Log(Strings.GameRunningBlock);
            return;
        }

        if (!await ConfirmDialog.AskAsync(
                this,
                Strings.LoaderUninstallConfirmTitle,
                Strings.LoaderUninstallConfirm(gamePath),
                Strings.UninstallAction,
                Strings.CancelAction))
        {
            _log.Log(Strings.UninstallCancelled);
            return;
        }

        SetBusy(true, Strings.LoaderUninstalling);

        try
        {
            var removed = await System.Threading.Tasks.Task.Run(
                () => StarTruckerMP.Launcher.Mod.BepInExRuntime.Uninstall(gamePath));

            if (removed)
            {
                _log.Log(Strings.LoaderUninstallCompleted);
                _log.Log(Strings.LoaderUninstallKeptPlugins);
            }
            else
            {
                _log.Log(Strings.LoaderNotInstalled);
            }
        }
        catch (Exception exception)
        {
            _log.Log(Strings.LoaderUninstallFailed(exception.Message));
        }
        finally
        {
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    /// <summary>
    /// Points the card button at the address that answered, so the click does not go to localhost
    /// when the server listens on the LAN address only.
    /// </summary>
    private void ShowServerPageUrl(string? answeredPage)
    {
        if (!string.IsNullOrWhiteSpace(answeredPage))
            _serverPageUrl = answeredPage;

        var url = _serverPageUrl ?? LocalServer.StatusPageUrl;
        if ((_serverPageButton.Content as Border)?.Child is TextBlock label && label.Text == url)
            return;

        SetButtonText(_serverPageButton, url);
    }

    /// <summary>Opens the local server status page in the default browser.</summary>
    private void OpenServerPage()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_serverPageUrl ?? LocalServer.StatusPageUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            _log.Log(Strings.ReleasePageFailed(exception.Message));
        }
    }

    /// <summary>Opens the address players reach the dedicated server at, not localhost.</summary>
    private void OpenDedicatedServerPage()
    {
        try
        {
            var url = _dedicatedServer?.StatusPageUrl ?? DedicatedServer.StatusPageUrl;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url)
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            _log.Log(Strings.ReleasePageFailed(exception.Message));
        }
    }

    /// <summary>Swaps the label of a themed button without losing its border and palette.</summary>
    private static void SetButtonText(Button button, string text)
    {
        if (button.Content is Border { Child: TextBlock block })
            block.Text = text;
        else
            button.Content = text;
    }

    private void OpenUpdatePage()
    {
        var url = _pendingUpdate?.PageUrl ?? UpdateChecker.ReleasesPageUrl;

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            _log.Log(Strings.ReleasePageOpened(url));
        }
        catch (Exception exception)
        {
            _log.Log(Strings.ReleasePageFailed(exception.Message));
        }
    }

    private async System.Threading.Tasks.Task PlayAsync()
    {
        if (_install is null || _busy)
            return;

        if (!ModInstaller.HasBepInEx(_install.Path) || !ModInstaller.HasPlugin(_install.Path))
        {
            _log.Log(Strings.ModMissingHint);
        }

        try
        {
            // Picking a server belongs to the game's Multiplayer panel, which stores the address
            // itself. Only the options from this window are written, and an address already in the
            // config is left untouched, so PLAY simply starts the game.
            PluginConfigWriter.Apply(
                _install.Path,
                null,
                null,
                _sslCheck.IsChecked == true,
                GetSelectedMicrophone());

            var throughSteam = _steamCheck.IsChecked != false;
            GameLauncher.Launch(_install, throughSteam);
            _log.Log(throughSteam ? Strings.LaunchedThroughSteam : Strings.LaunchedDirectly);

            if (_closeCheck.IsChecked == true)
            {
                await System.Threading.Tasks.Task.Delay(1500);
                Close();
            }
        }
        catch (Exception exception)
        {
            _log.Log(Strings.LaunchFailed(exception.Message));
        }
    }

    private void RefreshModState()
    {
        if (_railUpdateButton is not null)
            _railUpdateButton.IsEnabled = !_busy && _pendingUpdate is not null;

        if (_install is null)
        {
            _modStatusText.Text = Strings.ModUnknown;
            _modStatusText.Foreground = LauncherTheme.MutedBrush;
        }
        else
        {
            var hasBepInEx = ModInstaller.HasBepInEx(_install.Path);
            var hasPlugin = ModInstaller.HasPlugin(_install.Path);
            var hasOverlay = ModInstaller.HasOverlay(_install.Path);
            var hasMonoBepInEx = ModInstaller.HasMonoBepInEx(_install.Path);

            if (hasBepInEx && hasPlugin && hasOverlay)
            {
                _modStatusText.Text = Strings.ModInstalled;
                _modStatusText.Foreground = LauncherTheme.TealBrush;
            }
            else if (hasMonoBepInEx)
            {
                _modStatusText.Text = Strings.ModMono;
                _modStatusText.Foreground = LauncherTheme.DangerBrush;
            }
            else if (!hasBepInEx && !hasPlugin)
            {
                _modStatusText.Text = Strings.ModNotInstalled;
                _modStatusText.Foreground = LauncherTheme.AmberBrush;
            }
            else
            {
                var missing = new List<string>();
                if (!hasBepInEx) missing.Add(Strings.MissingBepInEx);
                if (!hasPlugin) missing.Add(Strings.MissingClient);
                if (!hasOverlay) missing.Add(Strings.MissingOverlay);
                _modStatusText.Text = Strings.ModPartial(string.Join(", ", missing));
                _modStatusText.Foreground = LauncherTheme.AmberBrush;
            }
        }

        if (_install is null)
        {
            _loaderStatusText.Text = Strings.ModUnknown;
            _loaderStatusText.Foreground = LauncherTheme.MutedBrush;
        }
        else if (ModInstaller.HasBepInEx(_install.Path))
        {
            _loaderStatusText.Text = Strings.LoaderInstalled;
            _loaderStatusText.Foreground = LauncherTheme.TealBrush;
        }
        else if (ModInstaller.HasMonoBepInEx(_install.Path))
        {
            _loaderStatusText.Text = Strings.LoaderMono;
            _loaderStatusText.Foreground = LauncherTheme.DangerBrush;
        }
        else
        {
            _loaderStatusText.Text = Strings.LoaderMissing;
            _loaderStatusText.Foreground = LauncherTheme.AmberBrush;
        }

        _installButton.IsEnabled = _install is not null && !_busy;
        _repairButton.IsEnabled = _install is not null && !_busy;
        _uninstallButton.IsEnabled = _install is not null && !_busy;
        _installLoaderButton.IsEnabled = _install is not null && !_busy;
        _repairLoaderButton.IsEnabled = _install is not null && !_busy;
        _uninstallLoaderButton.IsEnabled = _install is not null && !_busy;
        _playButton.IsEnabled = _install is not null && !_busy;
        _openGameFolderButton.IsEnabled = _install is not null;
        _openConfigButton.IsEnabled = _install is not null;

        RefreshPlugins();
        RefreshOverview();
    }

    /// <summary>Rebuilds the plugin list from disk; called after every install and when the path changes.</summary>
    private void RefreshPlugins()
    {
        _pluginList.Children.Clear();

        if (_install is null)
        {
            _pluginsStatusText.Text = Strings.ModUnknown;
            _pluginsStatusText.Foreground = LauncherTheme.MutedBrush;
            _addPluginButton.IsEnabled = false;
            _openPluginsButton.IsEnabled = false;
            _refreshPluginsButton.IsEnabled = false;
            return;
        }

        var entries = BepInExPlugins.List(_install.Path);
        if (_selectedPluginPath is not null && entries.All(entry => entry.Path != _selectedPluginPath))
            _selectedPluginPath = null;

        _pluginsStatusText.Text = entries.Count == 0 ? Strings.PluginsEmpty : Strings.PluginsCount(entries.Count);
        _pluginsStatusText.Foreground = entries.Count == 0 ? LauncherTheme.AmberBrush : LauncherTheme.TealBrush;

        foreach (var entry in entries)
            _pluginList.Children.Add(BuildPluginRow(entry));

        var selected = entries.FirstOrDefault(entry =>
            string.Equals(entry.Path, _selectedPluginPath, StringComparison.OrdinalIgnoreCase));

        SetButtonText(
            _togglePluginButton,
            selected is null || selected.IsEnabled ? Strings.DisablePluginAction : Strings.EnablePluginAction);

        _addPluginButton.IsEnabled = !_busy;
        _openPluginsButton.IsEnabled = !_busy;
        _refreshPluginsButton.IsEnabled = !_busy;
        _removePluginButton.IsEnabled = !_busy && selected is not null && !selected.IsOwnClient;
        _togglePluginButton.IsEnabled = !_busy && selected is not null && !selected.IsOwnClient;
    }

    /// <summary>One plugin row; clicking it selects the plugin that Remove will delete.</summary>
    private Control BuildPluginRow(PluginEntry entry)
    {
        var selected = string.Equals(_selectedPluginPath, entry.Path, StringComparison.OrdinalIgnoreCase);

        var name = new TextBlock
        {
            Text = entry.Name,
            FontSize = 11.5,
            Foreground = entry.IsEnabled ? LauncherTheme.TextBrush : LauncherTheme.MutedBrush,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var tagText = entry.IsOwnClient
            ? Strings.OwnClientTag
            : !entry.IsEnabled
                ? Strings.PluginDisabledTag
                : entry.IsDirectory ? Strings.PluginFolderTag : Strings.PluginDllTag;

        var tag = LauncherTheme.Caption(tagText, 10, entry.IsEnabled ? null : LauncherTheme.AmberBrush);
        tag.VerticalAlignment = VerticalAlignment.Center;

        // A filled row with a state dot instead of a bordered box: the list reads as one
        // modern stack, and only the picked plugin gets the amber outline.
        var dot = new Border
        {
            Width = 5,
            Height = 5,
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(
                !entry.IsEnabled ? LauncherTheme.AmberColor : entry.IsOwnClient ? LauncherTheme.MutedColor : LauncherTheme.TealColor),
            Margin = new Thickness(0, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        var list = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        list.Children.Add(dot);
        list.Children.Add(name);
        list.Children.Add(tag);
        Grid.SetColumn(name, 1);
        Grid.SetColumn(tag, 2);

        var surface = new Border
        {
            Background = selected ? new SolidColorBrush(Color.Parse("#1FF2A33C")) : new SolidColorBrush(Color.Parse("#121B25")),
            BorderBrush = selected ? LauncherTheme.AmberBrush : Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 7),
            Child = list
        };

        var path = entry.Path;
        var rowButton = new Button
        {
            Content = surface,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = LauncherTheme.HandCursor
        };

        LauncherTheme.Flatten(rowButton);

        rowButton.Click += (_, _) =>
        {
            _selectedPluginPath = path;
            RefreshPlugins();
        };

        return rowButton;
    }

    /// <summary>
    /// Switches the selected plugin off or on without deleting anything: a loose DLL gets the
    /// .disabled extension, a plugin folder moves to BepInEx\plugins-disabled.
    /// </summary>
    private async System.Threading.Tasks.Task TogglePluginAsync()
    {
        if (_install is null || _busy || string.IsNullOrWhiteSpace(_selectedPluginPath))
        {
            _log.Log(Strings.PluginSelectHint);
            return;
        }

        if (ModInstaller.IsGameRunning())
        {
            _log.Log(Strings.GameRunningBlock);
            return;
        }

        var gamePath = _install.Path;
        var pluginPath = _selectedPluginPath;
        var entry = BepInExPlugins.List(gamePath).FirstOrDefault(item =>
            string.Equals(item.Path, pluginPath, StringComparison.OrdinalIgnoreCase));

        if (entry is null)
        {
            _log.Log(Strings.PluginSelectHint);
            RefreshPlugins();
            return;
        }

        SetBusy(true, entry.IsEnabled ? Strings.PluginDisabling(entry.Name) : Strings.PluginEnabling(entry.Name));

        try
        {
            var moved = await System.Threading.Tasks.Task.Run(
                () => entry.IsEnabled
                    ? BepInExPlugins.Disable(gamePath, pluginPath)
                    : BepInExPlugins.Enable(gamePath, pluginPath));

            _selectedPluginPath = moved;
            _log.Log(entry.IsEnabled ? Strings.PluginDisabled(entry.Name) : Strings.PluginEnabled(entry.Name));
        }
        catch (Exception exception)
        {
            _log.Log(Strings.PluginToggleFailed(exception.Message));
        }
        finally
        {
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    /// <summary>Deletes the selected plugin after a confirmation dialog.</summary>
    private async System.Threading.Tasks.Task RemovePluginAsync()
    {
        if (_install is null || _busy)
            return;

        if (string.IsNullOrWhiteSpace(_selectedPluginPath))
        {
            _log.Log(Strings.PluginSelectHint);
            return;
        }

        if (ModInstaller.IsGameRunning())
        {
            _log.Log(Strings.GameRunningBlock);
            return;
        }

        var gamePath = _install.Path;
        var pluginPath = _selectedPluginPath;
        var pluginName = System.IO.Path.GetFileName(pluginPath);

        if (!await ConfirmDialog.AskAsync(
                this,
                Strings.RemovePluginConfirmTitle,
                Strings.RemovePluginConfirm(pluginName, pluginPath),
                Strings.RemovePluginAction,
                Strings.CancelAction))
        {
            _log.Log(Strings.UninstallCancelled);
            return;
        }

        SetBusy(true, Strings.PluginRemoving(pluginName));

        try
        {
            var removed = await System.Threading.Tasks.Task.Run(() => BepInExPlugins.Remove(gamePath, pluginPath));
            _log.Log(removed ? Strings.PluginRemoved(pluginName) : Strings.PluginAlreadyGone(pluginName));

            if (removed)
                _selectedPluginPath = null;
        }
        catch (Exception exception)
        {
            _log.Log(Strings.PluginRemoveFailed(exception.Message));
        }
        finally
        {
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    /// <summary>Adds a plugin DLL or a plugin archive from anywhere on disk into BepInEx\plugins.</summary>
    private async System.Threading.Tasks.Task AddPluginAsync()
    {
        if (_install is null || _busy)
            return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Strings.PluginPickerTitle,
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType(Strings.PluginPickerType)
                {
                    Patterns = new[] { "*.dll", "*.zip" }
                }
            }
        });

        var source = files.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(source))
            return;

        if (ModInstaller.IsGameRunning())
        {
            _log.Log(Strings.GameRunningBlock);
            return;
        }

        var gamePath = _install.Path;
        var fileName = System.IO.Path.GetFileName(source);
        SetBusy(true, Strings.PluginInstalling(fileName));

        try
        {
            var target = await System.Threading.Tasks.Task.Run(() => BepInExPlugins.Install(gamePath, source));
            _log.Log(Strings.PluginInstalled(fileName, target));
        }
        catch (Exception exception)
        {
            _log.Log(Strings.PluginInstallFailed(exception.Message));
        }
        finally
        {
            SetBusy(false, string.Empty);
            RefreshModState();
        }
    }

    private void OpenPluginsFolder()
    {
        if (_install is null)
            return;

        try
        {
            var directory = BepInExPlugins.PluginsDirectory(_install.Path);
            System.IO.Directory.CreateDirectory(directory);
            GameLauncher.OpenFolder(directory);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.CouldNotOpen(BepInExPlugins.PluginsDirectory(_install.Path), exception.Message));
        }
    }

    private void SaveSettings()
    {
        _settings.LaunchThroughSteam = _steamCheck.IsChecked != false;
        _settings.IgnoreSslValidation = _sslCheck.IsChecked == true;
        _settings.CloseLauncherAfterLaunch = _closeCheck.IsChecked == true;
        _settings.MicrophoneDeviceName = GetSelectedMicrophone();

        if (WindowState == WindowState.Normal)
        {
            _settings.WindowWidth = Width;
            _settings.WindowHeight = Height;
            _settings.WindowX = Position.X;
            _settings.WindowY = Position.Y;
        }

        _store.Save(_settings);
    }

    private void SetBusy(bool busy, string status)
    {
        _busy = busy;
        _statusText.Text = string.IsNullOrWhiteSpace(status) ? Strings.Standby : status;

        if (_statusDot is not null)
            _statusDot.Background = busy ? LauncherTheme.AmberBrush : LauncherTheme.TealBrush;

        _installButton.IsEnabled = !busy && _install is not null;
        _repairButton.IsEnabled = !busy && _install is not null;
        _uninstallButton.IsEnabled = !busy && _install is not null;
        _installLoaderButton.IsEnabled = !busy && _install is not null;
        _repairLoaderButton.IsEnabled = !busy && _install is not null;
        _uninstallLoaderButton.IsEnabled = !busy && _install is not null;
        _playButton.IsEnabled = !busy && _install is not null;
        _detectButton.IsEnabled = !busy;
        _browseButton.IsEnabled = !busy;
        if (_railUpdateButton is not null)
            _railUpdateButton.IsEnabled = !busy && _pendingUpdate is not null;
        _serverToggleButton.IsEnabled = !busy;
        _addPluginButton.IsEnabled = !busy && _install is not null;
        _openPluginsButton.IsEnabled = !busy && _install is not null;
        _refreshPluginsButton.IsEnabled = !busy && _install is not null;
        _removePluginButton.IsEnabled = !busy && _install is not null && _selectedPluginPath is not null;
        _togglePluginButton.IsEnabled = !busy && _install is not null && _selectedPluginPath is not null;
    }

    private void OnLogLine(string line)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var snapshot = _log.Snapshot();
            _logBox.Text = string.Join(Environment.NewLine, snapshot.Skip(Math.Max(0, snapshot.Count - 300)));
            _logBox.CaretIndex = _logBox.Text?.Length ?? 0;
            _boot?.AddLine(line);
        });
    }

    private void OpenPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            _log.Log(Strings.NothingToOpen);
            return;
        }

        try
        {
            GameLauncher.OpenFolder(path);
        }
        catch (Exception exception)
        {
            _log.Log(Strings.CouldNotOpen(path, exception.Message));
        }
    }
}
