using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using StarTruckerMP.Launcher.Localization;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// The startup screen: a centred card with the step chips, a progress bar, the current step
/// and a small console. It covers the whole window while the launcher detects the game and
/// checks GitHub, then fades away and leaves the dashboard behind it.
/// </summary>
internal sealed class BootOverlay : Grid
{
    private const int VisibleLines = 7;

    private readonly ProgressBar _progress = new()
    {
        Minimum = 0,
        Maximum = 100,
        Height = 6,
        MinHeight = 6,
        Value = 0,
        Background = new SolidColorBrush(Color.Parse("#FF1B2430")),
        Foreground = LauncherTheme.AmberBrush,
        ShowProgressText = false
    };

    private readonly TextBlock _statusText = new()
    {
        Text = Strings.Standby,
        FontSize = 12.5,
        Foreground = LauncherTheme.TextBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock _percentText = new()
    {
        Text = "0%",
        FontSize = 12.5,
        FontFamily = LauncherTheme.MonoFont,
        FontWeight = FontWeight.Bold,
        Foreground = LauncherTheme.AmberBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock _consoleText = new()
    {
        FontFamily = LauncherTheme.MonoFont,
        FontSize = 10.5,
        LineHeight = 15,
        Foreground = new SolidColorBrush(Color.Parse("#FF9FB2C2")),
        TextWrapping = TextWrapping.Wrap
    };

    private readonly List<BootChip> _chips = new();
    private readonly List<string> _lines = new();

    public BootOverlay(string version)
    {
        Background = new SolidColorBrush(Color.Parse("#F5050A10"));

        var chips = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                Chip(Strings.BootChipGame),
                Chip(Strings.BootChipMod),
                Chip(Strings.BootChipLoader),
                Chip(Strings.BootChipServer),
                Chip(Strings.BootChipUpdate)
            }
        };

        var logo = new Border
        {
            Width = 62,
            Height = 62,
            CornerRadius = new CornerRadius(18),
            Background = LauncherTheme.FieldBrush,
            BorderBrush = new SolidColorBrush(Color.Parse("#66F2A33C")),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = LogoMark.Create(40)
        };

        var title = new TextBlock
        {
            Text = "STARTRUCKERMP",
            FontFamily = LauncherTheme.DisplayFont,
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            Foreground = LauncherTheme.TextBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var subtitle = new TextBlock
        {
            Text = $"LAUNCHER v{version}",
            FontFamily = LauncherTheme.MonoFont,
            FontSize = 9.5,
            Foreground = LauncherTheme.MutedBrush,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var progressRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        progressRow.Children.Add(_statusText);
        progressRow.Children.Add(_percentText);
        Grid.SetColumn(_percentText, 1);

        var consoleHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        consoleHeader.Children.Add(new TextBlock
        {
            Text = Strings.BootConsole,
            FontSize = 10.5,
            FontWeight = FontWeight.SemiBold,
            FontFamily = LauncherTheme.DisplayFont,
            Foreground = LauncherTheme.MutedBrush
        });

        var consoleVersion = new TextBlock
        {
            Text = $"win-x64 · v{version}",
            FontSize = 10,
            FontFamily = LauncherTheme.MonoFont,
            Foreground = new SolidColorBrush(Color.Parse("#FF5E6C7A")),
            HorizontalAlignment = HorizontalAlignment.Right
        };

        consoleHeader.Children.Add(consoleVersion);
        Grid.SetColumn(consoleVersion, 1);

        var console = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#FF070C12")),
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 9),
            MinHeight = 94,
            Child = _consoleText
        };

        var card = new Border
        {
            Width = 620,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#FF141C26"), 0),
                    new GradientStop(Color.Parse("#FF0D131B"), 1)
                }
            },
            BorderBrush = new SolidColorBrush(Color.Parse("#FF26313F")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(30, 26),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            BoxShadow = BoxShadows.Parse("0 30 80 0 #99000000"),
            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    logo,
                    title,
                    subtitle,
                    chips,
                    _progress,
                    progressRow,
                    consoleHeader,
                    console,
                    new TextBlock
                    {
                        Text = Strings.BootFooter,
                        FontSize = 10.5,
                        Foreground = new SolidColorBrush(Color.Parse("#FF6D7B89")),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 4, 0, 0)
                    }
                }
            }
        };

        Children.Add(card);

        AddLine(Strings.BootWelcome);
    }

    /// <summary>Marks one startup step done and moves the bar.</summary>
    public void Step(int index, string status, double percent)
    {
        _statusText.Text = status;
        _percentText.Text = $"{percent:0}%";
        _progress.Value = Math.Clamp(percent, 0, 100);

        for (var i = 0; i < _chips.Count; i++)
        {
            var done = i <= index;
            var finished = percent >= 100;

            _chips[i].Dot.Background = done
                ? LauncherTheme.TealBrush
                : new SolidColorBrush(Color.Parse("#FF44505E"));

            _chips[i].Label.Foreground = done ? LauncherTheme.TextBrush : LauncherTheme.MutedBrush;

            _chips[i].Shell.BorderBrush = done || finished
                ? new SolidColorBrush(Color.Parse("#4457C7AE"))
                : LauncherTheme.EdgeBrush;
        }
    }

    /// <summary>Mirrors the launcher log into the console box, newest line last.</summary>
    public void AddLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line) || !IsVisible)
            return;

        // LauncherLogger already prefixes every entry with its own time.
        _lines.Add(line);

        while (_lines.Count > VisibleLines)
            _lines.RemoveAt(0);

        _consoleText.Text = string.Join(Environment.NewLine, _lines);
    }

    /// <summary>Fades the overlay out and leaves the dashboard visible.</summary>
    public async Task RevealAsync()
    {
        await Task.Delay(360);

        Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = OpacityProperty,
                Duration = TimeSpan.FromMilliseconds(300)
            }
        };

        Opacity = 0;
        await Task.Delay(340);

        IsVisible = false;
        Transitions = null;
    }

    private Control Chip(string label)
    {
        var dot = new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(Color.Parse("#FF44505E")),
            VerticalAlignment = VerticalAlignment.Center
        };

        var text = new TextBlock
        {
            Text = label,
            FontSize = 10.5,
            FontFamily = LauncherTheme.DisplayFont,
            Foreground = LauncherTheme.MutedBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };

        var shell = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#660B121A")),
            BorderBrush = LauncherTheme.EdgeBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 4),
            Margin = new Thickness(0, 0, 6, 0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { dot, text }
            }
        };

        _chips.Add(new BootChip(shell, dot, text));
        return shell;
    }

    private sealed class BootChip
    {
        public BootChip(Border shell, Border dot, TextBlock label)
        {
            Shell = shell;
            Dot = dot;
            Label = label;
        }

        public Border Shell { get; }

        public Border Dot { get; }

        public TextBlock Label { get; }
    }
}
