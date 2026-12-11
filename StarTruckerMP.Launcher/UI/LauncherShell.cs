using System;
using System.Collections.Generic;
using System.Linq;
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
/// Window shell: custom title bar, the labelled sidebar and the five dashboard pages. The
/// behaviour (install, servers, plugins, updates) stays in MainWindow.cs; this file only
/// arranges it.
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

    private const double SidebarWidth = 214;

    /// <summary>One text line of the changelog, and how many of them the card shows before it scrolls.</summary>
    private const double NotesLineHeight = 17;
    private const double NotesLines = 12;

    private static readonly IBrush NavHoverBrush = new SolidColorBrush(Color.Parse("#12F4EBDB"));
    private static readonly IBrush ActiveNavBrush = new SolidColorBrush(Color.Parse("#1FF5A94C"));

    private static string LauncherVersion =>
        typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    private readonly List<NavEntry> _nav = new();
    private readonly List<Control> _pages = new();


    private BootOverlay? _boot;
    private bool _pageShown;

    /// <summary>
    /// Launcher update row at the bottom of the sidebar. It is always there: with a newer release
    /// it offers the download, without one it says the running build is the newest.
    /// </summary>
    private Button? _railUpdateButton;

    /// <summary>Release details that open from the row, so the sidebar stays navigation only.</summary>
    private Popup? _updateBadgePopup;
    private TextBlock? _updateBadgeKicker;
    private Border? _updateBadgeKickerDot;
    private TextBlock? _updateBadgeTitle;
    private TextBlock? _updateBadgeNotes;
    private Button? _updateBadgeAction;

    /// <summary>The dot that marks a pending release, the row subtitle and the icon tint.</summary>
    private Border? _railUpdateDot;
    private SolidColorBrush? _railUpdateIconBrush;
    private TextBlock? _railUpdateSubtitle;
    private OverviewTile? _serverTile;
    private Border? _setupBar;
    private StackPanel? _setupSteps;
    private TextBlock? _setupCount;

    /// <summary>Last drawn step state, so the three-second polling does not rebuild the strip.</summary>
    private string? _setupSignature;

    /// <summary>Latest live readout of the running server, set by the poll in MainWindow.</summary>
    internal ServerSignal? LiveServerSignal { get; set; }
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
        Width = 7,
        Height = 7,
        CornerRadius = new CornerRadius(4),
        VerticalAlignment = VerticalAlignment.Center,
        Background = LauncherTheme.EmberBrush
    };

    private readonly TextBlock _heroStatusText = new()
    {
        FontSize = 11,
        FontWeight = FontWeight.SemiBold,
        FontFamily = LauncherTheme.MonoFont,
        LetterSpacing = 1.2,
        Foreground = LauncherTheme.AmberBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    private Control BuildLayout()
    {
        var shell = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        shell.Children.Add(BuildTitleBar());

        var workspace = new Grid { ColumnDefinitions = new ColumnDefinitions($"{SidebarWidth},*") };
        workspace.Children.Add(BuildSidebar());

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
    /// drag surface, the brand, the status pill and the window buttons all belong to the look.
    /// </summary>
    private Control BuildTitleBar()
    {
        var mark = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(9),
            Background = LauncherTheme.FieldBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#4DF5A94C")),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = LogoMark.Create(20)
        };

        _versionText.Text = $"v{LauncherVersion}";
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
                    LetterSpacing = 1.4,
                    Foreground = LauncherTheme.TextBrush,
                    VerticalAlignment = VerticalAlignment.Center
                },
                new Border
                {
                    Width = 1,
                    Height = 12,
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
            Background = new SolidColorBrush(Color.Parse("#B3080D14")),
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(11, 5),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { statusDot, _statusText }
            }
        };

        _languageButton.VerticalAlignment = VerticalAlignment.Center;
        _languageButton.Margin = new Thickness(0);

        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _languageButton,
                new Border
                {
                    Width = 1,
                    Height = 16,
                    Background = LauncherTheme.EdgeBrush,
                    Margin = new Thickness(7, 0),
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
            Height = 46,
            Background = new SolidColorBrush(Color.Parse("#F206090E")),
            BorderBrush = new SolidColorBrush(Color.Parse("#1A2430")),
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
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { LauncherTheme.Kicker(Strings.FooterGame, LauncherTheme.DimBrush, 8.5), _footerPathText }
        };

        var right = new TextBlock
        {
            Text = $"StarTruckerMP v{LauncherVersion} · github.com/Kaofan1/StarTruckerMP",
            FontSize = 9.5,
            FontFamily = LauncherTheme.MonoFont,
            LetterSpacing = 0.4,
            Foreground = LauncherTheme.DimBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        // A check the player can trigger at any time: the card only appears while a release
        // is pending, so without this the only way to ask was to wait for the timer.
        var check = LauncherTheme.MakeButton(
            Strings.CheckUpdates,
            ActionVariant.Ghost,
            stretch: false,
            fontSize: 9,
            padding: new Thickness(9, 3));

        check.FontFamily = LauncherTheme.DisplayFont;
        check.FontWeight = FontWeight.SemiBold;
        check.Margin = new Thickness(0, 0, 14, 0);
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
            Height = 28,
            Background = new SolidColorBrush(Color.Parse("#F206090E")),
            BorderBrush = new SolidColorBrush(Color.Parse("#1A2430")),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 0),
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
            Width = 32,
            Height = 28,
            CornerRadius = new CornerRadius(7),
            Background = Brushes.Transparent,
            Child = new Grid { Children = { LauncherIcons.Create(icon, 12, brush) } }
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
            surface.Background = new SolidColorBrush(Color.Parse(danger ? "#3DE45B41" : "#1AF4EBDB"));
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

    /// <summary>
    /// Left sidebar: the five pages as labelled rows, the update row and the quit row. Labels
    /// make the rail readable in one look, and the column carries the two states a player needs
    /// without opening a page: whether a release is waiting and how to leave.
    /// </summary>
    private Control BuildSidebar()
    {
        var menuLabel = new Border
        {
            Margin = new Thickness(22, 18, 22, 10),
            Child = LauncherTheme.Kicker(Strings.NavMenu)
        };

        var nav = new StackPanel
        {
            Spacing = 3,
            Margin = new Thickness(10, 0),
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

        var footer = new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#1A2430")),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(10, 10, 10, 12),
            Child = new StackPanel
            {
                Spacing = 2,
                Children = { _railUpdateButton, BuildQuitRow() }
            }
        };

        var rail = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        rail.Children.Add(menuLabel);
        rail.Children.Add(nav);
        rail.Children.Add(footer);
        Grid.SetRow(nav, 1);
        Grid.SetRow(footer, 2);
        nav.VerticalAlignment = VerticalAlignment.Top;

        var column = new Grid();
        column.Children.Add(rail);

        if (_updateBadgePopup is not null)
            column.Children.Add(_updateBadgePopup);

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#F2070B11")),
            BorderBrush = new SolidColorBrush(Color.Parse("#1A2430")),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = column
        };
    }

    private Control BuildQuitRow()
    {
        var iconBrush = new SolidColorBrush(LauncherTheme.MutedColor);

        var surface = new Border
        {
            Height = 38,
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            Padding = new Thickness(10, 0),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                Children =
                {
                    new Border
                    {
                        Width = 18,
                        Height = 18,
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = LauncherIcons.Create(IconKind.Power, 16, iconBrush)
                    },
                    new TextBlock
                    {
                        Text = Strings.NavExit,
                        FontSize = 12,
                        FontFamily = LauncherTheme.DisplayFont,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = LauncherTheme.MutedBrush,
                        Margin = new Thickness(11, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };

        if (surface.Child is Grid layout && layout.Children.Count > 1)
            Grid.SetColumn(layout.Children[1], 1);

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
            surface.Background = new SolidColorBrush(Color.Parse("#24E45B41"));
            iconBrush.Color = LauncherTheme.DangerColor;
        };

        button.PointerExited += (_, _) =>
        {
            surface.Background = Brushes.Transparent;
            iconBrush.Color = LauncherTheme.MutedColor;
        };

        button.Click += (_, _) => Close();
        ToolTip.SetTip(button, Strings.NavQuit);
        return button;
    }

    /// <summary>
    /// The launcher update as one sidebar row: a download glyph, its name and the state under
    /// it. The changelog and the actual action live in a popup beside the row.
    /// </summary>
    private Button BuildRailUpdateButton()
    {
        var iconBrush = new SolidColorBrush(LauncherTheme.AmberColor);

        var iconFrame = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.Parse("#1FF5A94C")),
            VerticalAlignment = VerticalAlignment.Center,
            Child = LauncherIcons.Create(IconKind.Download, 15, iconBrush)
        };

        _railUpdateIconBrush = iconBrush;

        // The dot is what makes it read as a notification rather than another navigation entry.
        var dot = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = LauncherTheme.AmberBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#FF070B11")),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -1, -1, 0),
            IsHitTestVisible = false
        };

        _railUpdateDot = dot;
        dot.IsVisible = false;

        var iconLayer = new Grid { Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Center };
        iconLayer.Children.Add(iconFrame);
        iconLayer.Children.Add(dot);

        _railUpdateSubtitle = new TextBlock
        {
            Text = $"v{LauncherVersion}",
            FontSize = 8.5,
            FontFamily = LauncherTheme.MonoFont,
            LetterSpacing = 0.8,
            Foreground = LauncherTheme.DimBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var texts = new StackPanel
        {
            Spacing = 1,
            Margin = new Thickness(10, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = Strings.NavUpdate,
                    FontSize = 11.5,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = LauncherTheme.TextBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                _railUpdateSubtitle
            }
        };

        var chevron = LauncherIcons.Create(IconKind.ChevronDown, 10, LauncherTheme.DimBrush);
        chevron.RenderTransform = new RotateTransform(-90);
        chevron.VerticalAlignment = VerticalAlignment.Center;

        var surface = new Border
        {
            Height = 48,
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            Padding = new Thickness(9, 0),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                Children = { iconLayer, texts, chevron }
            }
        };

        if (surface.Child is Grid layout)
        {
            Grid.SetColumn(texts, 1);
            Grid.SetColumn(chevron, 2);
        }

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

        button.PointerEntered += (_, _) => surface.Background = new SolidColorBrush(Color.Parse("#12F4EBDB"));
        button.PointerExited += (_, _) => surface.Background = Brushes.Transparent;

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
    /// What the row opens: the release name, its changelog and one amber button that installs
    /// it. Placement to the right of the row means the card starts where the row ends, whatever
    /// the sidebar width is.
    /// </summary>
    private Popup BuildUpdateBadgePopup(Button target)
    {
        _updateBadgeKickerDot = new Border
        {
            Width = 5,
            Height = 5,
            CornerRadius = new CornerRadius(3),
            Background = LauncherTheme.TealBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        _updateBadgeKicker = new TextBlock
        {
            Text = Strings.UpdateBadgeCurrentKicker,
            FontFamily = LauncherTheme.MonoFont,
            FontSize = 9,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 2,
            Foreground = LauncherTheme.TealBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        var kicker = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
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
            FontSize = 16,
            FontFamily = LauncherTheme.DisplayFont,
            FontWeight = FontWeight.SemiBold,
            Foreground = LauncherTheme.TextBrush
        };

        _updateBadgeNotes = new TextBlock
        {
            Text = Strings.UpdateBadgeCurrentHint,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11.5,
            LineHeight = NotesLineHeight,
            Foreground = LauncherTheme.MutedBrush
        };

        // The bar is drawn over the content, so the text keeps its full column and the bar
        // lives in the card's right gutter: without the padding the last letters of every
        // wrapped line disappeared under it once a changelog was long enough to scroll.
        // The height is a whole number of 17 px lines, so the scroll area can only end between
        // two lines and never slices the last visible one.
        var notes = new ScrollViewer
        {
            Content = _updateBadgeNotes,
            MaxHeight = NotesLines * NotesLineHeight,
            Margin = new Thickness(0, 0, -12, 0),
            Padding = new Thickness(0, 0, 12, 1),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var action = LauncherTheme.MakeButton(Strings.UpdateNow, ActionVariant.Accent);
        action.IsVisible = false;
        _updateBadgeAction = action;

        var card = new Border
        {
            Width = 344,
            Background = LauncherTheme.CardBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#4DF5A94C")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18, 16),
            BoxShadow = BoxShadows.Parse("0 18 40 0 #8C000000"),
            Child = new StackPanel
            {
                Spacing = 13,
                Children =
                {
                    kicker,
                    _updateBadgeTitle,
                    notes,
                    _updateProgress,
                    action
                }
            }
        };

        var popup = new Popup
        {
            PlacementTarget = target,
            Placement = PlacementMode.Right,
            HorizontalOffset = 10,
            VerticalOffset = 6,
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
            FontSize = 12.5,
            FontFamily = LauncherTheme.DisplayFont,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.2,
            Foreground = LauncherTheme.MutedBrush,
            Margin = new Thickness(11, 0, 8, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var glyph = new Border
        {
            Width = 18,
            Height = 18,
            VerticalAlignment = VerticalAlignment.Center,
            Child = LauncherIcons.Create(icon, 17, iconBrush)
        };

        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            Margin = new Thickness(14, 0, 10, 0)
        };

        content.Children.Add(glyph);
        content.Children.Add(labelText);
        Grid.SetColumn(labelText, 1);

        var accent = new Border
        {
            Width = 3,
            Height = 16,
            CornerRadius = new CornerRadius(2),
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };

        var surface = new Border
        {
            Height = 40,
            CornerRadius = new CornerRadius(9),
            Background = Brushes.Transparent,
            Child = content
        };

        var stack = new Grid();
        stack.Children.Add(surface);
        stack.Children.Add(accent);

        var button = new Button
        {
            Content = stack,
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

    private Control BuildPages()
    {
        var host = new Grid { Margin = new Thickness(22, 18, 22, 20) };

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
            entry.Accent.Background = active ? LauncherTheme.AccentBarBrush : Brushes.Transparent;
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

        var tiles = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 12 };
        tiles.Children.Add(_serverTile);
        tiles.Children.Add(_clientTile);
        tiles.Children.Add(_loaderTile);
        Grid.SetColumn(_clientTile, 1);
        Grid.SetColumn(_loaderTile, 2);

        var overview = SectionHeader(Strings.OverviewTitle, $"v{LauncherVersion}");
        overview.Margin = new Thickness(0, 16, 0, 10);

        var shortcuts = SectionHeader(Strings.QuickActionsTitle, null);
        shortcuts.Margin = new Thickness(0, 18, 0, 10);

        _setupBar = BuildSetupBar();
        _setupBar.Margin = new Thickness(0, 14, 0, 0);

        var stack = new StackPanel
        {
            Children =
            {
                BuildHero(),
                _setupBar,
                overview,
                tiles,
                shortcuts,
                BuildQuickActions()
            }
        };

        return Scroll(stack);
    }

    /// <summary>
    /// The first-run strip: the steps from finding the game to joining a server. It shows only
    /// while something is missing, so a working setup keeps the dashboard quiet.
    /// </summary>
    private Border BuildSetupBar()
    {
        _setupSteps = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(16, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        _setupCount = new TextBlock
        {
            FontSize = 10,
            FontFamily = LauncherTheme.MonoFont,
            Foreground = LauncherTheme.DimBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        var title = LauncherTheme.Kicker(Strings.SetupTitle, LauncherTheme.AmberBrush, 9);
        title.VerticalAlignment = VerticalAlignment.Center;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        row.Children.Add(title);
        row.Children.Add(_setupSteps);
        row.Children.Add(_setupCount);
        Grid.SetColumn(_setupSteps, 1);
        Grid.SetColumn(_setupCount, 2);

        return new Border
        {
            IsVisible = false,
            Background = new SolidColorBrush(Color.Parse("#12171F")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3DF2A33C")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 11),
            Child = row
        };
    }

    /// <summary>Feeds the setup strip from the same state the overview tiles read.</summary>
    private void RefreshSetupSteps()
    {
        if (_setupBar is null || _setupSteps is null || _setupCount is null)
            return;

        var game = _install is not null;
        var loader = game && ModInstaller.HasBepInEx(_install!.Path);
        var client = game && ModInstaller.HasPlugin(_install!.Path) && ModInstaller.HasOverlay(_install!.Path);
        var server = _localServer?.State == LocalServerState.Running || _dedicatedServer?.State == DedicatedServerState.Running;
        var ready = game && loader && client && server;

        var signature = $"{game}/{loader}/{client}/{server}";
        if (signature == _setupSignature)
            return;

        _setupSignature = signature;
        _setupBar.IsVisible = !ready;

        var steps = new[] { game, loader, client, server, ready };
        var labels = new[]
        {
            Strings.SetupGame,
            Strings.SetupLoader,
            Strings.SetupClient,
            Strings.SetupServer,
            Strings.SetupPlay
        };

        _setupSteps.Children.Clear();

        for (var index = 0; index < labels.Length; index++)
        {
            if (index > 0)
            {
                _setupSteps.Children.Add(new TextBlock
                {
                    Text = "\u2192",
                    FontSize = 11,
                    Foreground = LauncherTheme.DimBrush,
                    Margin = new Thickness(9, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            _setupSteps.Children.Add(BuildSetupChip(index + 1, labels[index], steps[index]));
        }

        _setupCount.Text = Strings.SetupProgress(steps.Count(done => done), steps.Length);
    }

    private static Control BuildSetupChip(int number, string label, bool done)
    {
        var accent = done ? LauncherTheme.TealColor : LauncherTheme.AmberColor;

        Control mark = done
            ? LauncherIcons.Create(IconKind.Check, 10, new SolidColorBrush(accent), thickness: 2.2)
            : new TextBlock
            {
                Text = number.ToString(),
                FontSize = 9.5,
                FontFamily = LauncherTheme.MonoFont,
                Foreground = new SolidColorBrush(accent),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(9),
                    Background = new SolidColorBrush(Tint(accent, 0x24)),
                    BorderBrush = new SolidColorBrush(Tint(accent, 0x66)),
                    BorderThickness = new Thickness(1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = mark
                },
                new TextBlock
                {
                    Text = label,
                    FontSize = 11,
                    Margin = new Thickness(7, 0, 0, 0),
                    Foreground = done ? LauncherTheme.MutedBrush : LauncherTheme.TextBrush,
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };
    }

    private static Color Tint(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    private Control BuildHero()
    {
        var kicker = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            Children =
            {
                new Border
                {
                    Width = 18,
                    Height = 2,
                    CornerRadius = new CornerRadius(1),
                    Background = LauncherTheme.AccentBarBrush,
                    VerticalAlignment = VerticalAlignment.Center
                },
                LauncherTheme.Kicker(Strings.HeroKicker, LauncherTheme.AmberBrush, 9)
            }
        };

        var wordmark = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 11, 0, 0),
            Children =
            {
                new TextBlock
                {
                    Text = "STAR TRUCKER",
                    FontFamily = LauncherTheme.DisplayFont,
                    FontSize = 34,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = 0.4,
                    Foreground = LauncherTheme.TextBrush
                },
                new TextBlock
                {
                    Text = "MP",
                    FontFamily = LauncherTheme.DisplayFont,
                    FontSize = 34,
                    FontWeight = FontWeight.Bold,
                    Foreground = LauncherTheme.AmberBrush
                }
            }
        };

        var version = new TextBlock
        {
            Text = $"v{LauncherVersion} · WIN-X64 · STEAM",
            FontFamily = LauncherTheme.MonoFont,
            FontSize = 9,
            LetterSpacing = 1.6,
            Foreground = LauncherTheme.DimBrush,
            Margin = new Thickness(0, 6, 0, 0)
        };

        var status = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 14, 0, 0),
            Children = { _heroStatusDot, _heroStatusText }
        };

        _playButton.Width = 200;
        _playButton.HorizontalAlignment = HorizontalAlignment.Left;

        var options = LauncherTheme.MakeButton(
            Strings.HeroSettings,
            ActionVariant.Ghost,
            () => ShowPage(Page.Settings),
            stretch: false,
            fontSize: 12);

        options.VerticalAlignment = VerticalAlignment.Stretch;
        options.Margin = new Thickness(8, 0, 0, 0);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 18, 0, 0),
            Children = { _playButton, options }
        };

        var copy = new StackPanel
        {
            Spacing = 0,
            MaxWidth = 520,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { kicker, wordmark, version, status, actions }
        };

        var layer = new Grid { Margin = new Thickness(30, 26) };
        layer.Children.Add(copy);

        return new Border
        {
            Height = 252,
            CornerRadius = new CornerRadius(16),
            BorderBrush = new SolidColorBrush(Color.Parse("#33F5A94C")),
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
            Height = 64,
            CornerRadius = new CornerRadius(12),
            Background = LauncherTheme.PanelBrush,
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 10),
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }
        };

        var frame = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(Color.Parse("#1AF5A94C")),
            VerticalAlignment = VerticalAlignment.Center,
            Child = LauncherIcons.Create(icon, 17, LauncherTheme.AmberBrush)
        };

        var texts = new StackPanel
        {
            Spacing = 1,
            Margin = new Thickness(11, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 12,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = LauncherTheme.TextBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                new TextBlock
                {
                    Text = caption,
                    FontSize = 10,
                    Foreground = LauncherTheme.DimBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };

        var chevron = LauncherIcons.Create(IconKind.ChevronDown, 11, LauncherTheme.DimBrush);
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
        card.Width = 840;
        card.MaxWidth = 840;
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

    /// <summary>A section label with a hairline that carries the eye to the note on the right.</summary>
    private static Control SectionHeader(string title, string? note)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };

        row.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            Children =
            {
                new Border
                {
                    Width = 2,
                    Height = 11,
                    CornerRadius = new CornerRadius(1),
                    Background = LauncherTheme.AccentBarBrush,
                    VerticalAlignment = VerticalAlignment.Center
                },
                LauncherTheme.PanelTitle(title)
            }
        });

        var rule = new Border
        {
            Height = 1,
            Background = LauncherTheme.RuleBrush,
            Margin = new Thickness(12, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        row.Children.Add(rule);
        Grid.SetColumn(rule, 1);

        if (!string.IsNullOrWhiteSpace(note))
        {
            var noteText = new TextBlock
            {
                Text = note,
                FontSize = 9,
                FontFamily = LauncherTheme.MonoFont,
                LetterSpacing = 1.2,
                Foreground = LauncherTheme.DimBrush,
                VerticalAlignment = VerticalAlignment.Center
            };

            row.Children.Add(noteText);
            Grid.SetColumn(noteText, 2);
        }

        return row;
    }

    private static Control PageLayout(string title, string note, Control content)
    {
        var heading = new StackPanel
        {
            Spacing = 0,
            Margin = new Thickness(0, 2, 0, 18),
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 23,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = 0.3,
                    Foreground = LauncherTheme.TextBrush
                },
                new TextBlock
                {
                    Text = note,
                    FontSize = 11.5,
                    Foreground = LauncherTheme.MutedBrush,
                    Margin = new Thickness(0, 4, 0, 0)
                },
                new Border
                {
                    Width = 26,
                    Height = 2,
                    CornerRadius = new CornerRadius(1),
                    Background = LauncherTheme.AccentBarBrush,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 10, 0, 0)
                }
            }
        };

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
            "STEAM · 2380050",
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
            _modProgress,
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
            _loaderProgress,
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

        // A full-width amber bar across an 840 px card shouted louder than the list it belongs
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
        _logBox.CornerRadius = new CornerRadius(10);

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

        RefreshSetupSteps();

        var signal = LiveServerSignal;
        _serverTile?.SetCaption(
            online && signal is not null
                ? Strings.TileServerSignal(signal.Players, signal.Capacity, signal.UptimeSeconds)
                : Strings.TileServerCaption);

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
