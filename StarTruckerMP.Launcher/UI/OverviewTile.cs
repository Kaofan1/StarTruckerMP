using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using StarTruckerMP.Launcher.Localization;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// One card of the dashboard overview: a technical tag, a large line icon and the state in
/// big type. Clicking the tile opens the page that owns the state, so the overview doubles
/// as navigation.
/// </summary>
internal sealed class OverviewTile : Button
{
    private readonly Border _surface;
    private readonly Border _badge;
    private readonly TextBlock _badgeText;
    private readonly TextBlock _value;
    private readonly Border _iconFrame;
    private readonly SolidColorBrush _iconBrush;

    private Color _accent;

    public OverviewTile(string title, string caption, IconKind icon, Color accent, Action? onClick)
    {
        _accent = accent;
        _iconBrush = new SolidColorBrush(accent);

        _badgeText = new TextBlock
        {
            FontSize = 9,
            FontWeight = FontWeight.Bold,
            FontFamily = LauncherTheme.DisplayFont
        };

        _badge = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = _badgeText
        };

        _iconFrame = new Border
        {
            Width = 92,
            Height = 92,
            CornerRadius = new CornerRadius(24),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = LauncherIcons.Create(icon, 48, _iconBrush, thickness: 1.3)
        };

        _value = new TextBlock
        {
            Text = Strings.StateUnknown,
            FontSize = 17,
            FontFamily = LauncherTheme.MonoFont,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom
        };

        var captionText = new TextBlock
        {
            Text = caption,
            FontSize = 10.5,
            Foreground = LauncherTheme.MutedBrush,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 186
        };

        var footerLeft = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Bottom,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 13.5,
                    FontFamily = LauncherTheme.DisplayFont,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = LauncherTheme.TextBrush
                },
                captionText
            }
        };

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        footer.Children.Add(footerLeft);
        footer.Children.Add(_value);
        Grid.SetColumn(_value, 1);

        var content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            RowSpacing = 10
        };

        content.Children.Add(_badge);
        content.Children.Add(_iconFrame);
        content.Children.Add(footer);
        Grid.SetRow(_iconFrame, 1);
        Grid.SetRow(footer, 2);

        _surface = new Border
        {
            Height = 188,
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 14),
            Child = content
        };

        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        Padding = new Thickness(0);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Cursor = LauncherTheme.HandCursor;
        Content = _surface;

        LauncherTheme.Flatten(this);

        PointerEntered += (_, _) =>
        {
            if (IsEnabled)
                _surface.BorderBrush = new SolidColorBrush(_accent);
        };

        PointerExited += (_, _) => _surface.BorderBrush = new SolidColorBrush(Fade(_accent, 0x38));

        if (onClick is not null)
            Click += (_, _) => onClick();

        ApplyAccent();
    }

    /// <summary>Updates the tag, the big state word and the colour of the whole tile.</summary>
    public void SetState(string? badge, string value, Color accent)
    {
        if (!string.IsNullOrWhiteSpace(badge))
            _badgeText.Text = badge;

        _value.Text = value;
        _accent = accent;
        ApplyAccent();
    }

    private void ApplyAccent()
    {
        _iconBrush.Color = _accent;
        _value.Foreground = new SolidColorBrush(_accent);
        _badgeText.Foreground = new SolidColorBrush(_accent);
        _badge.Background = new SolidColorBrush(Fade(_accent, 0x24));
        _iconFrame.Background = new SolidColorBrush(Fade(_accent, 0x12));
        _surface.BorderBrush = new SolidColorBrush(Fade(_accent, 0x38));

        _surface.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Fade(_accent, 0x2C), 0),
                new GradientStop(Color.Parse("#F2121922"), 0.7),
                new GradientStop(Color.Parse("#F50E141C"), 1)
            }
        };
    }

    private static Color Fade(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
