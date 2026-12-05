using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StarTruckerMP.Launcher.Localization;
using StarTruckerMP.Launcher.Services;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// Window shell: custom title bar, the icon rail and the five dashboard pages. The behaviour
/// (install, servers, plugins, updates) stays in MainWindow.cs; this file only arranges it.
/// </summary>
internal sealed partial class MainWindow
{
    private enum Page
    {
        Home,
        Game,
        Server,
        Mods,
        Settings
    }

    private static readonly IBrush NavHoverBrush = new SolidColorBrush(Color.Parse("#14F2A33C"));

    private static readonly IBrush ActiveNavBrush = new SolidColorBrush(Color.Parse("#1FF2A33C"));

    private static string LauncherVersion =>
        typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    private readonly List<NavEntry> _nav = new();
    private readonly List<Control> _pages = new();


    private BootOverlay? _boot;
    private bool _pageShown;

    /// <summary>
    /// Update card in the rail, under the launcher mark. It is always there: with a newer release
    /// it offers the download, without one it says the running build is the newest.
    /// </summary>
    private Button? _railUpdateButton;

    /// <summary>Release details that open from the badge, so the rail itself stays icons only.</summary>
    private Popup? _updateBadgePopup;
    private TextBlock? _updateBadgeKicker;
    private Border? _updateBadgeKickerDot;
    private TextBlock? _updateBadgeTitle;
    private TextBlock? _updateBadgeNotes;
    private Button? _updateBadgeAction;

    /// <summary>The dot that marks a pending release, and the icon tint that follows the state.</summary>
    private Border? _railUpdateDot;
    private SolidColorBrush? _railUpdateIconBrush;
    private OverviewTile? _serverTile;
    private OverviewTile? _clientTile;
    private OverviewTile? _loaderTile;

    private readonly TextBlock _footerPathText = new()
    {
        FontSize = 10.5,
        FontFamily = LauncherTheme.MonoFont,
        Foreground = LauncherTheme.MutedBrush,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly Border _heroStatusDot = new()
    {
        Width = 8,
        Height = 8,
        CornerRadius = new CornerRadius(4),
        VerticalAlignment = VerticalAlignment.Center,
        Background = LauncherTheme.EmberBrush
    };

    private readonly TextBlock _heroStatusText = new()
    {
        FontSize = 11.5,
        FontWeight = FontWeight.SemiBold,
        FontFamily = LauncherTheme.DisplayFont,
        Foreground = LauncherTheme.AmberBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    private Control BuildLayout()
    {
        var shell = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        shell.Children.Add(BuildTitleBar());

        var workspace = new Grid { ColumnDefinitions = new ColumnDefinitions("78,*") };
        workspace.Children.Add(BuildRail());

        var body = BuildPages();
        workspace.Children.Add(body);
        Grid.SetColumn(body, 1);

        shell.Children.Add(workspace);
        Grid.SetRow(workspace, 1);

        var statusBar = BuildStatusBar();
        shell.Children.Add(statusBar);
        Grid.SetRow(statusBar, 2);

        var root = new Grid();
        root.Children.Add(new StarfieldPanel());
        root.Children.Add(new WorkspaceArt());
        root.Children.Add(shell);

        _boot = new BootOverlay(LauncherVersion);
        root.Children.Add(_boot);

        ShowPage(Page.Home);
        return root;
    }

    /// <summary>
    /// The title bar is drawn by the launcher: the window itself has no system chrome, so the
    /// drag surface, the status pill and the window buttons all belong to the dashboard look.
    /// </summary>
    private Control BuildTitleBar()
    {
        var mark = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(7),
            Background = LauncherTheme.FieldBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#59F2A33C")),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = LogoMark.Create(18)
        };

        _versionText.Text = $"Launcher v{LauncherVersion}";
        _versionText.HorizontalAlignment = HorizontalAlignment.Left;

        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                mark,
                new TextBlock
                {
                    Text = "STARTRUCKERMP",
                    FontFamily = LauncherTheme.DisplayFont,
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = LauncherTheme.TextBrush,
                    VerticalAlignment = VerticalAlignment.Center
                },
                new Border
                {
                    Width = 1,
                    Height = 14,
                    Background = LauncherTheme.EdgeBrush,
                    VerticalAlignment = VerticalAlignment.Center
                },
                _versionText
            }
        };

        var statusDot = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = LauncherTheme.TealBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        _statusDot = statusDot;

        var pill = new Border
        {
            Background = LauncherTheme.FieldBrush,
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 4),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 7,
                Children = { statusDot, _statusText }
            }
        };

        _languageButton.VerticalAlignment = VerticalAlignment.Center;
        _languageButton.Margin = new Thickness(0);

        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _languageButton,
                new Border
                {
                    Width = 1,
                    Height = 16,
                    Background = LauncherTheme.EdgeBrush,
                    Margin = new Thickness(6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                },
                WindowButton(IconKind.Minimize, () => WindowState = WindowState.Minimized),
                MaximizeButton(),
                WindowButton(IconKind.Close, Close, danger: true)
            }
        };

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        layout.Children.Add(brand);
        layout.Children.Add(pill);
        layout.Children.Add(controls);
        Grid.SetColumn(pill, 1);
        Grid.SetColumn(controls, 2);

        var bar = new Border
        {
            Height = 48,
            Background = new SolidColorBrush(Color.Parse("#F2070B11")),
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 0),
            Child = layout
        };

        bar.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;

            // The window buttons and the language menu live in this bar: dragging must not
            // swallow their clicks.
            if (e.Source is Visual source && source.FindAncestorOfType<Button>() is not null)
                return;

            if (e.ClickCount == 2)
                ToggleMaximize();
            else
                BeginMoveDrag(e);
        };

        return bar;
    }

    /// <summary>
    /// Bottom status bar: which game folder the launcher drives and the build it is. It is a
    /// desktop convention, and it keeps the last line of every page anchored to the window.
    /// </summary>
    private Control BuildStatusBar()
    {
        var label = new TextBlock
        {
            Text = Strings.FooterGame,
            FontSize = 9.5,
            FontFamily = LauncherTheme.DisplayFont,
            FontWeight = FontWeight.SemiBold,
            Foreground = LauncherTheme.MutedBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { label, _footerPathText }
        };

        var right = new TextBlock
        {
            Text = $"StarTruckerMP v{LauncherVersion} · github.com/Kaofan1/StarTruckerMP",
            FontSize = 10,
            FontFamily = LauncherTheme.MonoFont,
            Foreground = new SolidColorBrush(Color.Parse("#FF5E6C7A")),
            VerticalAlignment = VerticalAlignment.Center
        };

        // A check the player can trigger at any time: the banner only appears while a release
        // is pending, so without this the only way to ask was to wait for the timer.
        var check = LauncherTheme.MakeButton(
            Strings.CheckUpdates,
            ActionVariant.Ghost,
            stretch: false,
            fontSize: 9.5,
            padding: new Thickness(9, 3));

        check.FontFamily = LauncherTheme.DisplayFont;
        check.FontWeight = FontWeight.SemiBold;
        check.Margin = new Thickness(0, 0, 12, 0);
        check.VerticalAlignment = VerticalAlignment.Center;
        check.Cursor = LauncherTheme.HandCursor;
        check.Click += (_, _) => _ = CheckForUpdatesAsync(logUpToDate: true);
        ToolTip.SetTip(check, Strings.CheckUpdatesHint);

        var rightGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { check, right }
        };

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        layout.Children.Add(left);
        layout.Children.Add(rightGroup);
        Grid.SetColumn(rightGroup, 1);

        return new Border
        {
            Height = 30,
            Background = new SolidColorBrush(Color.Parse("#F2070B11")),
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 0),
            Child = layout
        };
    }

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    /// <summary>Maximize toggles, and the glyph follows the window state like a native button.</summary>
    private Control MaximizeButton()
    {
        var button = WindowButton(IconKind.Maximize, ToggleMaximize);

        if (button is Button { Content: Border surface })
        {
            PropertyChanged += (_, args) =>
            {
                if (args.Property != WindowStateProperty)
                    return;

                var glyph = WindowState == WindowState.Maximized ? IconKind.Restore : IconKind.Maximize;
                surface.Child = new Grid { Children = { LauncherIcons.Create(glyph, 13, LauncherTheme.MutedBrush) } };
            };
        }

        return button;
    }

    private Control WindowButton(IconKind icon, Action onClick, bool danger = false)
    {
        var brush = new SolidColorBrush(LauncherTheme.MutedColor);

        var surface = new Border
        {
            Width = 34,
            Height = 30,
            CornerRadius = new CornerRadius(7),
            Background = Brushes.Transparent,
            Child = new Grid { Children = { LauncherIcons.Create(icon, 13, brush) } }
        };

        var button = new Button
        {
            Content = surface,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = LauncherTheme.HandCursor,
            VerticalAlignment = VerticalAlignment.Center
        };

        LauncherTheme.Flatten(button);

        button.PointerEntered += (_, _) =>
        {
            surface.Background = new SolidColorBrush(Color.Parse(danger ? "#33E2573F" : "#1AF3E7D0"));
            brush.Color = danger ? LauncherTheme.DangerColor : LauncherTheme.CreamColor;
        };

        button.PointerExited += (_, _) =>
        {
            surface.Background = Brushes.Transparent;
            brush.Color = LauncherTheme.MutedColor;
        };

        button.Click += (_, _) => onClick();
        return button;
    }

    private Control BuildRail()
    {
        var brand = new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(13),
            Background = LauncherTheme.FieldBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#4DF2A33C")),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 14, 0, 16),
            Child = LogoMark.Create(28)
        };

        var nav = new StackPanel
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center,
            // Centred in the rail, so the five pages sit in the middle of the left column
            // instead of hanging under the logo.
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                BuildNavButton(Page.Home, IconKind.Home, Strings.NavHome),
                BuildNavButton(Page.Game, IconKind.Truck, Strings.NavGame),
                BuildNavButton(Page.Server, IconKind.Server, Strings.NavServer),
                BuildNavButton(Page.Mods, IconKind.Modules, Strings.NavMods),
                BuildNavButton(Page.Settings, IconKind.Settings, Strings.NavSettings)
            }
        };

        _railUpdateButton = BuildRailUpdateButton();

        var quit = RailAction(IconKind.Power, Strings.NavQuit, Close);

        var rail = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        rail.Children.Add(brand);
        rail.Children.Add(nav);
        rail.Children.Add(quit);
        Grid.SetRow(nav, 1);
        Grid.SetRow(quit, 2);

        quit.Margin = new Thickness(0, 0, 0, 14);
        quit.HorizontalAlignment = HorizontalAlignment.Center;

        // The badge hangs in its own layer just under the mark (14 + 42 + 16 = 72, plus 2 px
        // of air), so a pending release never pushes the five pages down: the navigation keeps
        // the full rail height and stays centred whether the badge is showing or not.
        _railUpdateButton.VerticalAlignment = VerticalAlignment.Top;
        _railUpdateButton.Margin = new Thickness(0, 74, 0, 0);

        var column = new Grid();
        column.Children.Add(rail);
        column.Children.Add(_railUpdateButton);

        if (_updateBadgePopup is not null)
            column.Children.Add(_updateBadgePopup);

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#F2070B11")),
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = column
        };
    }

    /// <summary>
    /// The pending release as an icon under the launcher mark: a download glyph and a dot. The
    /// details and the actual action live in a popup, so the rail stays a column of icons.
    /// </summary>
    private Button BuildRailUpdateButton()
    {
        var iconBrush = new SolidColorBrush(LauncherTheme.AmberColor);
        var baseBrush = new SolidColorBrush(Color.Parse("#26F2A33C"));
        var hoverBrush = new SolidColorBrush(Color.Parse("#40F2A33C"));

        var surface = new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(13),
            Background = baseBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#7AF2A33C")),
            BorderThickness = new Thickness(1),
            Child = LauncherIcons.Create(IconKind.Download, 19, iconBrush)
        };

        _railUpdateIconBrush = iconBrush;

        // The dot is what makes it read as a notification rather than another navigation entry.
        var dot = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = LauncherTheme.TextBrush,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 3, 3, 0),
            IsHitTestVisible = false
        };

        var layer = new Grid { Width = 44, Height = 44 };
        layer.Children.Add(surface);
        layer.Children.Add(dot);
        _railUpdateDot = dot;
        dot.IsVisible = false;

        var button = new Button
        {
            Content = layer,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = LauncherTheme.HandCursor,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        LauncherTheme.Flatten(button);

        button.PointerEntered += (_, _) => surface.Background = hoverBrush;
        button.PointerExited += (_, _) => surface.Background = baseBrush;

        _updateBadgePopup = BuildUpdateBadgePopup(button);

        button.Click += (_, _) =>
        {
            if (_updateBadgePopup is not null)
                _updateBadgePopup.IsOpen = !_updateBadgePopup.IsOpen;
        };

        ToolTip.SetTip(button, Strings.UpdateBadgeStatusHint);
        return button;
    }

    /// <summary>
    /// What the badge opens: the release name, its changelog and one amber button that installs
    /// it. A popup instead of a page keeps the update out of the dashboard entirely.
    /// </summary>
    private Popup BuildUpdateBadgePopup(Button target)
    {
        _updateBadgeKickerDot = new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            Background = LauncherTheme.TealBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        _updateBadgeKicker = new TextBlock
        {
            Text = Strings.UpdateBadgeCurrentKicker,
            FontFamily = LauncherTheme.DisplayFont,
            FontSize = 9.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = LauncherTheme.TealBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        var kicker = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            Children =
            {
                _updateBadgeKickerDot,
                _updateBadgeKicker
            }
        };

        _updateBadgeTitle = new TextBlock
        {
            Text = Strings.UpdateBadgeCurrentTitle(LauncherVersion),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            FontFamily = LauncherTheme.DisplayFont,
            FontWeight = FontWeight.SemiBold,
            Foreground = LauncherTheme.TextBrush
        };

        _updateBadgeNotes = new TextBlock
        {
            Text = Strings.UpdateBadgeCurrentHint,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Foreground = LauncherTheme.MutedBrush
        };

        // The bar is drawn over the content, so the text keeps its full column and the bar
        // lives in the card's right gutter: without the padding the last letters of every
        // wrapped line disappeared under it once a changelog was long enough to scroll.
        var notes = new ScrollViewer
        {
            Content = _updateBadgeNotes,
            MaxHeight = 220,
            Margin = new Thickness(0, 0, -12, 0),
            Padding = new Thickness(0, 0, 12, 0),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var action = LauncherTheme.MakeButton(Strings.UpdateNow, ActionVariant.Accent);
        action.IsVisible = false;
        _updateBadgeAction = action;

        var card = new Border
        {
            Width = 340,
            Background = LauncherTheme.CardBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#40F2A33C")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(15),
            Padding = new Thickness(16, 14),
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    kicker,
                    _updateBadgeTitle,
                    notes,
                    action
                }
            }
        };

        // Bottom placement centres the card under the 44 px icon, so the offset moves it right
        // until its left edge sits just past the icon: a handful of pixels reads as one control,
        // while the wider gap it used to have left the card floating over the hero on its own.
        var popup = new Popup
        {
            PlacementTarget = target,
            Placement = PlacementMode.Bottom,
            HorizontalOffset = 203,
            VerticalOffset = 2,
            IsLightDismissEnabled = true,
            Child = card
        };

        action.Click += (_, _) =>
        {
            popup.IsOpen = false;
            _ = UpdateLauncherAsync();
        };

        return popup;
    }

    private Button BuildNavButton(Page page, IconKind icon, string label)
    {
        var iconBrush = new SolidColorBrush(LauncherTheme.MutedColor);
        var labelText = new TextBlock
        {
            Text = label,
            FontSize = 9.5,
            FontFamily = LauncherTheme.DisplayFont,
            FontWeight = FontWeight.SemiBold,
            Foreground = LauncherTheme.MutedBrush,
            // A fixed, full-width line keeps the caption centred on the icon instead of
            // drifting to one side, which is what a shrink-to-fit measure did.
            Width = 62,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var content = new Grid
        {
            Width = 62,
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            RowSpacing = 4,
            VerticalAlignment = VerticalAlignment.Center
        };

        content.Children.Add(LauncherIcons.Create(icon, 20, iconBrush));
        content.Children.Add(labelText);
        Grid.SetRow(labelText, 1);

        var accent = new Border
        {
            Width = 3,
            Height = 20,
            CornerRadius = new CornerRadius(2),
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };

        var surface = new Border
        {
            Width = 62,
            Height = 56,
            CornerRadius = new CornerRadius(13),
            Background = Brushes.Transparent,
            Child = content
        };

        var stack = new Grid { Width = 62, Height = 56 };
        stack.Children.Add(surface);
        stack.Children.Add(accent);

        var button = new Button
        {
            Content = stack,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = LauncherTheme.HandCursor,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        LauncherTheme.Flatten(button);

        button.PointerEntered += (_, _) =>
        {
            if (!surface.Background.Equals(ActiveNavBrush))
                surface.Background = NavHoverBrush;
        };

        button.PointerExited += (_, _) =>
        {
            if (!surface.Background.Equals(ActiveNavBrush))
                surface.Background = Brushes.Transparent;
        };

        button.Click += (_, _) => ShowPage(page);

        _nav.Add(new NavEntry(page, surface, accent, iconBrush, labelText));
        return button;
    }

    /// <summary>Rail button without a page, used for quitting.</summary>
    private static Button RailAction(IconKind icon, string tooltip, Action onClick)
    {
        var brush = new SolidColorBrush(LauncherTheme.MutedColor);

        var surface = new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(13),
            Background = Brushes.Transparent,
            Child = new Grid { Children = { LauncherIcons.Create(icon, 19, brush) } }
        };

        var button = new Button
        {
            Content = surface,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = LauncherTheme.HandCursor
        };

        LauncherTheme.Flatten(button);

        button.PointerEntered += (_, _) =>
        {
            surface.Background = new SolidColorBrush(Color.Parse("#26E2573F"));
            brush.Color = LauncherTheme.DangerColor;
        };

        button.PointerExited += (_, _) =>
        {
            surface.Background = Brushes.Transparent;
            brush.Color = LauncherTheme.MutedColor;
        };

        button.Click += (_, _) => onClick();
        ToolTip.SetTip(button, tooltip);
        return button;
    }

    private Control BuildPages()
    {
        var host = new Grid { Margin = new Thickness(20, 16, 20, 18) };

        foreach (var page in new[]
                 {
                     BuildHomePage(),
                     BuildGamePage(),
                     BuildServerPage(),
                     BuildModsPage(),
                     BuildSettingsPage()
                 })
        {
            page.IsVisible = _pages.Count == 0;
            page.Transitions = new Transitions
            {
                new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(170)
                }
            };

            _pages.Add(page);
            host.Children.Add(page);
        }

        return host;
    }

    private void ShowPage(Page page)
    {
        var index = (int)page;

        for (var i = 0; i < _pages.Count; i++)
            _pages[i].IsVisible = i == index;

        // A short fade keeps the switch from snapping; the first page needs none.
        if (_pageShown)
        {
            var target = _pages[index];
            target.Opacity = 0;
            Dispatcher.UIThread.Post(() => target.Opacity = 1, DispatcherPriority.Render);
        }

        _pageShown = true;

        foreach (var entry in _nav)
        {
            var active = entry.Page == page;
            entry.Surface.Background = active ? ActiveNavBrush : Brushes.Transparent;
            entry.Accent.Background = active ? LauncherTheme.AmberBrush : Brushes.Transparent;
            entry.IconBrush.Color = active ? LauncherTheme.AmberColor : LauncherTheme.MutedColor;
            entry.Label.Foreground = active ? LauncherTheme.AmberBrush : LauncherTheme.MutedBrush;
        }
    }

    private Control BuildHomePage()
    {
        _serverTile = new OverviewTile(
            Strings.TileServerTitle,
            Strings.TileServerCaption,
            IconKind.Radar,
            LauncherTheme.EmberColor,
            () => ShowPage(Page.Server));

        _clientTile = new OverviewTile(
            Strings.TileClientTitle,
            Strings.TileClientCaption,
            IconKind.Box,
            LauncherTheme.AmberColor,
            () => ShowPage(Page.Game));

        _loaderTile = new OverviewTile(
            Strings.TileLoaderTitle,
            Strings.TileLoaderCaption,
            IconKind.ShieldCheck,
            LauncherTheme.TealColor,
            () => ShowPage(Page.Game));

        _serverTile.SetState(Strings.TileServerBadge, Strings.StateUnknown, LauncherTheme.MutedColor);
        _clientTile.SetState($"v{LauncherVersion}", Strings.StateUnknown, LauncherTheme.MutedColor);
        _loaderTile.SetState(Strings.TileLoaderBadge, Strings.StateUnknown, LauncherTheme.MutedColor);

        var tiles = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 14 };
        tiles.Children.Add(_serverTile);
        tiles.Children.Add(_clientTile);
        tiles.Children.Add(_loaderTile);
        Grid.SetColumn(_clientTile, 1);
        Grid.SetColumn(_loaderTile, 2);

        var overview = SectionHeader(Strings.OverviewTitle, $"v{LauncherVersion}");
        overview.Margin = new Thickness(2, 12, 2, 8);

        var shortcuts = SectionHeader(Strings.QuickActionsTitle, null);
        shortcuts.Margin = new Thickness(2, 16, 2, 8);

        var stack = new StackPanel
        {
            Children =
            {
                BuildHero(),
                overview,
                tiles,
                shortcuts,
                BuildQuickActions()
            }
        };

        return Scroll(stack);
    }

    private Control BuildHero()
    {
        var kicker = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new Border
                {
                    Width = 22,
                    Height = 2,
                    Background = LauncherTheme.AmberBrush,
                    VerticalAlignment = VerticalAlignment.Center
                },
                new TextBlock
                {
                    Text = Strings.HeroKicker,
                    FontSize = 10,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = LauncherTheme.AmberBrush,
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };

        var wordmark = new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#59F1E6D2")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(12, 1, 12, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new TextBlock
                    {
                        Text = "STAR TRUCKER",
                        FontFamily = LauncherTheme.DisplayFont,
                        FontSize = 28,
                        FontWeight = FontWeight.Bold,
                        Foreground = LauncherTheme.TextBrush
                    },
                    new TextBlock
                    {
                        Text = "MP",
                        FontFamily = LauncherTheme.DisplayFont,
                        FontSize = 28,
                        FontWeight = FontWeight.Bold,
                        Foreground = LauncherTheme.AmberBrush,
                        Margin = new Thickness(10, 0, 0, 0)
                    }
                }
            }
        };

        var version = new TextBlock
        {
            Text = $"MULTIPLAYER · v{LauncherVersion}",
            FontFamily = LauncherTheme.MonoFont,
            FontSize = 10,
            Foreground = LauncherTheme.MutedBrush
        };

        var status = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { _heroStatusDot, _heroStatusText }
        };

        _playButton.Width = 210;
        _playButton.HorizontalAlignment = HorizontalAlignment.Left;

        var options = LauncherTheme.MakeButton(
            Strings.HeroSettings,
            ActionVariant.Ghost,
            () => ShowPage(Page.Settings),
            stretch: false,
            fontSize: 12);

        options.VerticalAlignment = VerticalAlignment.Stretch;
        options.Margin = new Thickness(10, 0, 0, 0);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 6, 0, 0),
            Children = { _playButton, options }
        };

        var copy = new StackPanel
        {
            Spacing = 9,
            MaxWidth = 560,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { kicker, wordmark, version, status, actions }
        };

        var layer = new Grid { Margin = new Thickness(28, 22) };

        layer.Children.Add(copy);

        return new Border
        {
            Height = 248,
            CornerRadius = new CornerRadius(18),
            BorderBrush = new SolidColorBrush(Color.Parse("#2EF2A33C")),
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Child = new Grid { Children = { new HeroPanel(), layer } }
        };
    }

    /// <summary>Three one-click shortcuts under the overview, so the folder actions are not buried.</summary>
    private Control BuildQuickActions()
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };

        var game = QuickAction(IconKind.Folder, Strings.OpenGameFolder, Strings.QuickGameCaption, () => OpenPath(_install?.Path));
        var config = QuickAction(
            IconKind.Settings,
            Strings.OpenConfig,
            Strings.QuickConfigCaption,
            () => OpenPath(_install is null ? null : PluginConfigWriter.GetConfigPath(_install.Path)));
        var plugins = QuickAction(IconKind.Modules, Strings.OpenPluginsFolder, Strings.QuickPluginsCaption, OpenPluginsFolder);

        config.Margin = new Thickness(12, 0, 0, 0);
        plugins.Margin = new Thickness(12, 0, 0, 0);

        row.Children.Add(game);
        row.Children.Add(config);
        row.Children.Add(plugins);
        Grid.SetColumn(config, 1);
        Grid.SetColumn(plugins, 2);

        return row;
    }

    private static Button QuickAction(IconKind icon, string title, string caption, Action onClick)
    {
        var surface = new Border
        {
                            Height = 68,
            CornerRadius = new CornerRadius(14),
            Background = LauncherTheme.PanelBrush,
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12),
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }
        };

        var frame = new Border
        {
            Width = 38,
            Height = 38,
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(Color.Parse("#1AF2A33C")),
            VerticalAlignment = VerticalAlignment.Center,
            Child = LauncherIcons.Create(icon, 19, LauncherTheme.AmberBrush)
        };

        var texts = new StackPanel
        {
            Spacing = 2,
            Margin = new Thickness(12, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 12.5,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = LauncherTheme.TextBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                new TextBlock
                {
                    Text = caption,
                    FontSize = 10.5,
                    Foreground = LauncherTheme.MutedBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };

        var chevron = LauncherIcons.Create(IconKind.ChevronDown, 12, LauncherTheme.MutedBrush);
        chevron.RenderTransform = new RotateTransform(-90);
        chevron.VerticalAlignment = VerticalAlignment.Center;

        var layout = (Grid)surface.Child!;
        layout.Children.Add(frame);
        layout.Children.Add(texts);
        layout.Children.Add(chevron);
        Grid.SetColumn(texts, 1);
        Grid.SetColumn(chevron, 2);

        var button = new Button
        {
            Content = surface,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = LauncherTheme.HandCursor,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };

        LauncherTheme.Flatten(button);

        button.PointerEntered += (_, _) =>
        {
            surface.BorderBrush = LauncherTheme.AmberBrush;
            surface.Background = LauncherTheme.PanelRaisedBrush;
        };

        button.PointerExited += (_, _) =>
        {
            surface.BorderBrush = LauncherTheme.EdgeBrush;
            surface.Background = LauncherTheme.PanelBrush;
        };

        button.Click += (_, _) => onClick();
        return button;
    }

    private Control BuildGamePage()
    {
        var left = new StackPanel
        {
            Spacing = 12,
            Children = { BuildInstallCard(), BuildShortcutsCard() }
        };

        var right = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(12, 0, 0, 0),
            Children = { BuildModCard(), BuildLoaderCard() }
        };

        return PageLayout(Strings.NavGame, Strings.PageGameNote, Columns(left, right));
    }

    private Control BuildServerPage()
    {
        var left = new StackPanel { Spacing = 12, Children = { BuildLocalServerCard() } };
        var right = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(12, 0, 0, 0),
            Children = { BuildDedicatedServerCard() }
        };

        return PageLayout(Strings.NavServer, Strings.PageServerNote, Columns(left, right));
    }

    private Control BuildModsPage()
    {
        // A single card stretched across the whole window turned the plugin actions into
        // metre-wide bars, so the card keeps a readable width and sits on the left.
        var card = BuildPluginsCard();
        card.Width = 820;
        card.MaxWidth = 820;
        card.HorizontalAlignment = HorizontalAlignment.Left;

        return PageLayout(Strings.NavMods, Strings.PageModsNote, card);
    }

    private Control BuildSettingsPage()
    {
        var left = new StackPanel { Spacing = 12, Children = { BuildLaunchCard() } };
        var right = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(12, 0, 0, 0),
            Children = { BuildLogCard() }
        };

        return PageLayout(Strings.NavSettings, Strings.PageSettingsNote, Columns(left, right));
    }

    private static Control Columns(Control left, Control right)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        grid.Children.Add(left);
        grid.Children.Add(right);
        Grid.SetColumn(right, 1);
        return grid;
    }

    private static Control SectionHeader(string title, string? note)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };

        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontFamily = LauncherTheme.DisplayFont,
            FontWeight = FontWeight.Bold,
            Foreground = LauncherTheme.TextBrush,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (!string.IsNullOrWhiteSpace(note))
        {
            var noteText = new TextBlock
            {
                Text = note,
                FontSize = 11,
                FontFamily = LauncherTheme.MonoFont,
                Foreground = LauncherTheme.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center
            };

            row.Children.Add(noteText);
            Grid.SetColumn(noteText, 1);
        }

        return row;
    }

    private static Control PageLayout(string title, string note, Control content)
    {
        // The amber bar anchors the page title the same way the dot anchors a card heading,
        // so every screen starts from the same mark instead of a floating text line.
        var accent = new Border
        {
            Width = 3,
            Height = 34,
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 1, 13, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(LauncherTheme.AmberColor, 0),
                    new GradientStop(LauncherTheme.EmberColor, 1)
                }
            }
        };

        var texts = new StackPanel
        {
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 20,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.Bold,
                    Foreground = LauncherTheme.TextBrush
                },
                new TextBlock
                {
                    Text = note,
                    FontSize = 11.5,
                    Foreground = LauncherTheme.MutedBrush
                }
            }
        };

        var heading = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            Margin = new Thickness(2, 2, 2, 16)
        };

        heading.Children.Add(accent);
        heading.Children.Add(texts);
        Grid.SetColumn(texts, 1);

        return Scroll(new StackPanel { Children = { heading, content } });
    }

    private static Control Scroll(Control content) => new ScrollViewer
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private Control BuildInstallCard()
    {
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            Children = { _detectButton, _browseButton }
        };

        // One line with an ellipsis reads better than a path wrapped mid-folder; the full
        // path stays available as a tooltip and in the status bar.
        _gamePathText.TextWrapping = TextWrapping.NoWrap;
        _gamePathText.TextTrimming = TextTrimming.CharacterEllipsis;
        _gamePathText.VerticalAlignment = VerticalAlignment.Center;
        _gamePathText.Margin = new Thickness(0, 0, 12, 0);

        var pathRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        pathRow.Children.Add(_gamePathText);
        pathRow.Children.Add(actions);
        Grid.SetColumn(actions, 1);

        return LauncherTheme.Card(
            Strings.CardGame,
            "Steam · appid 2380050",
            pathRow,
            LauncherTheme.Caption(Strings.GameCaption));
    }

    /// <summary>
    /// Hosting is a separate concern from joining: the card only starts or stops the server
    /// on this PC and never touches the client or the game folder.
    /// </summary>
    private Control BuildLocalServerCard()
    {
        return LauncherTheme.Card(
            Strings.CardLocalServer,
            Strings.LocalServerNote,
            _localServerStatusText,
            _localServerPathText,
            _serverPageButton,
            _serverToggleButton,
            _serverConfigButton,
            LauncherTheme.Caption(Strings.LocalServerCaption));
    }

    /// <summary>
    /// The server from StarTruckerMP-Server-Setup.exe lives in Program Files and runs as a
    /// Windows service, so it gets its own card instead of sharing the local server card.
    /// </summary>
    private Control BuildDedicatedServerCard()
    {
        return LauncherTheme.Card(
            Strings.CardDedicatedServer,
            Strings.DedicatedServerNote,
            _dedicatedStatusText,
            _dedicatedPathText,
            _dedicatedPageButton,
            _dedicatedToggleButton,
            _dedicatedConfigButton,
            _dedicatedCaptionText);
    }

    private Control BuildLaunchCard()
    {
        var microphoneRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        microphoneRow.Children.Add(_microphoneCombo);

        _refreshMicrophoneButton.Margin = new Thickness(8, 0, 0, 0);
        microphoneRow.Children.Add(_refreshMicrophoneButton);
        Grid.SetColumn(_refreshMicrophoneButton, 1);

        return LauncherTheme.Card(
            Strings.CardLaunch,
            null,
            _steamCheck,
            _sslCheck,
            _closeCheck,
            LauncherTheme.Field(Strings.FieldMicrophone, microphoneRow));
    }

    private Control BuildModCard()
    {
        return LauncherTheme.Card(
            Strings.CardModStatus,
            Strings.ModNote,
            _modStatusText,
            ActionButtons(_installButton, _repairButton, _uninstallButton));
    }

    /// <summary>
    /// Loader-only card: the client package is published by a separate CI job, so a missing client
    /// must never stop the player from installing the BepInEx that the game needs anyway.
    /// </summary>
    private Control BuildLoaderCard()
    {
        return LauncherTheme.Card(
            Strings.CardLoader,
            Strings.LoaderNote,
            _loaderStatusText,
            ActionButtons(_installLoaderButton, _repairLoaderButton, _uninstallLoaderButton),
            LauncherTheme.Caption(Strings.LoaderCaption));
    }

    /// <summary>
    /// Everything that is not our own client: the plugins other mods drop into
    /// BepInEx\plugins, listed so the player can see what the loader will read.
    /// </summary>
    private Control BuildPluginsCard()
    {
        var list = new ScrollViewer
        {
            Content = _pluginList,
            MaxHeight = 360,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var pluginActions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        _togglePluginButton.Margin = new Thickness(0, 0, 8, 0);
        pluginActions.Children.Add(_togglePluginButton);
        pluginActions.Children.Add(_removePluginButton);
        Grid.SetColumn(_removePluginButton, 1);

        // A full-width amber bar across an 820 px card shouted louder than the list it belongs
        // to, so adding a mod is a normal-sized action with the refresh beside it.
        _addPluginButton.HorizontalAlignment = HorizontalAlignment.Left;
        _addPluginButton.Padding = new Thickness(18, 9);
        _refreshPluginsButton.Margin = new Thickness(0);

        var addRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        addRow.Children.Add(_addPluginButton);
        addRow.Children.Add(_refreshPluginsButton);
        Grid.SetColumn(_refreshPluginsButton, 1);

        _openPluginsButton.Margin = new Thickness(0);

        return LauncherTheme.Card(
            Strings.CardPlugins,
            Strings.PluginsNote,
            _pluginsStatusText,
            list,
            addRow,
            pluginActions,
            _openPluginsButton,
            LauncherTheme.Caption(Strings.PluginsCaption));
    }

    /// <summary>
    /// Install and repair share the first row, uninstall spans the full width below them. Three
    /// equal columns made the labels too narrow, and a half-width uninstall looked off-centre.
    /// </summary>
    private static Control ActionButtons(Button install, Button repair, Button uninstall)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            RowSpacing = 8
        };

        install.Margin = new Thickness(0);
        repair.Margin = new Thickness(8, 0, 0, 0);
        uninstall.Margin = new Thickness(0);

        grid.Children.Add(install);
        grid.Children.Add(repair);
        grid.Children.Add(uninstall);

        Grid.SetColumn(install, 0);
        Grid.SetColumn(repair, 1);
        Grid.SetColumn(uninstall, 0);
        Grid.SetColumnSpan(uninstall, 2);
        Grid.SetRow(uninstall, 1);

        return grid;
    }

    private Control BuildShortcutsCard()
    {
        // Two equal buttons on one row keep the column rhythm tight; stacked full-width bars
        // left a large gap under the heading and made the card the tallest in the column.
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        row.Children.Add(_openGameFolderButton);

        _openConfigButton.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(_openConfigButton);
        Grid.SetColumn(_openConfigButton, 1);

        return LauncherTheme.Card(
            Strings.CardShortcuts,
            null,
            row,
            LauncherTheme.Caption(Strings.ShortcutsCaption));
    }

    private Control BuildLogCard()
    {
        _logBox.Height = double.NaN;
        _logBox.MinHeight = 320;

        return LauncherTheme.Card(
            Strings.CardLog,
            null,
            _logBox,
            LauncherTheme.Caption(LauncherLogger.LogPath, 10.5));
    }

    /// <summary>
    /// Startup sequence behind the loading screen: detect the install, read the mod and the
    /// servers, check GitHub, then fade the overlay out. The local server package is downloaded
    /// afterwards so a first-run download never holds the splash screen.
    /// </summary>
    private async Task BootAsync()
    {
        try
        {
            _boot?.Step(0, Strings.BootCheckingGame, 10);
            await Task.Delay(150);
            DetectGame();

            _boot?.Step(1, Strings.BootReadingMods, 32);
            await Task.Delay(150);
            RefreshLocalServerState();
            RefreshDedicatedServerState();

            _boot?.Step(2, Strings.BootCheckingUpdates, 56);

            // A missing network must not hold the splash screen: the check keeps running in
            // the background and its result still reaches the update card.
            await Task.WhenAny(
                CheckForUpdatesAsync(logUpToDate: false),
                Task.Delay(TimeSpan.FromSeconds(6)));

            _boot?.Step(3, Strings.BootServerState, 82);
            await Task.Delay(140);
            RefreshLocalServerState();
            RefreshDedicatedServerState();

            _boot?.Step(4, Strings.BootReady, 100);
        }
        catch (Exception exception)
        {
            _log.Log(exception.Message);
        }

        await Task.Delay(280);

        if (_boot is not null)
            await _boot.RevealAsync();

        // A release already on screen means there is nothing newer to poll for.
        if (_pendingUpdate is null)
            _updateTimer.Start();

        _serverTimer.Start();
        RefreshOverview();

        _ = UpdateLocalServerAsync();
    }

    /// <summary>Feeds the hero line and the three overview tiles from the live state.</summary>
    private void RefreshOverview()
    {
        var localRunning = _localServer?.State == LocalServerState.Running;
        var dedicatedRunning = _dedicatedServer?.State == DedicatedServerState.Running;
        var online = localRunning || dedicatedRunning;
        var processId = localRunning
            ? _localServer?.ProcessId ?? 0
            : dedicatedRunning ? _dedicatedServer?.ProcessId ?? 0 : 0;

        _footerPathText.Text = _install?.Path ?? Strings.GameNotFoundHint;
        ToolTip.SetTip(_gamePathText, _install?.Path ?? Strings.GameNotFoundHint);
        _footerPathText.Foreground = _install is null ? LauncherTheme.AmberBrush : LauncherTheme.MutedBrush;

        _heroStatusText.Text = online ? Strings.HeroServerOnline(processId) : Strings.HeroServerOffline;
        _heroStatusText.Foreground = online ? LauncherTheme.TealBrush : LauncherTheme.AmberBrush;
        _heroStatusDot.Background = online ? LauncherTheme.TealBrush : LauncherTheme.EmberBrush;

        _serverTile?.SetState(
            null,
            online ? Strings.StateOnline : Strings.StateOffline,
            online ? LauncherTheme.TealColor : LauncherTheme.EmberColor);

        var hasClient = _install is not null && ModInstaller.HasPlugin(_install.Path);
        var hasOverlay = _install is not null && ModInstaller.HasOverlay(_install.Path);

        _clientTile?.SetState(
            null,
            _install is null
                ? Strings.StateUnknown
                : hasClient && hasOverlay ? Strings.StateReady : hasClient ? Strings.StatePartial : Strings.StateMissing,
            _install is null
                ? LauncherTheme.MutedColor
                : hasClient && hasOverlay ? LauncherTheme.TealColor : hasClient ? LauncherTheme.AmberColor : LauncherTheme.EmberColor);

        var hasLoader = _install is not null && ModInstaller.HasBepInEx(_install.Path);

        _loaderTile?.SetState(
            null,
            _install is null ? Strings.StateUnknown : hasLoader ? Strings.StateReady : Strings.StateMissing,
            _install is null ? LauncherTheme.MutedColor : hasLoader ? LauncherTheme.TealColor : LauncherTheme.EmberColor);
    }

    private sealed record NavEntry(
        Page Page,
        Border Surface,
        Border Accent,
        SolidColorBrush IconBrush,
        TextBlock Label);
}
