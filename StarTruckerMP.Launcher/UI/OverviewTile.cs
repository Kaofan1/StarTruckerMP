using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using StarTruckerMP.Launcher.Localization;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// One readout of the dashboard overview: a technical tag, the state in large type and what the
/// tile is watching. Clicking the tile opens the page that owns the state, so the strip doubles
/// as navigation.
/// </summary>
internal sealed class OverviewTile : Button
{
    private readonly Border _surface;
    private readonly Border _badge;
    private readonly TextBlock _badgeText;
    private readonly TextBlock _value;
    private readonly TextBlock _caption;
    private readonly Border _iconFrame;
    private readonly Border _topBar;
    private readonly SolidColorBrush _iconBrush;

    private Color _accent;

    public OverviewTile(string title, string caption, IconKind icon, Color accent, Action? onClick)
    {
        _accent = accent;
        _iconBrush = new SolidColorBrush(accent);

        _badgeText = new TextBlock
        {
            FontSize = 8.5,
            FontWeight = FontWeight.SemiBold,
            FontFamily = LauncherTheme.MonoFont,
            LetterSpacing = 1.2,
            VerticalAlignment = VerticalAlignment.Center
        };

        _badge = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Child = _badgeText
        };

        _iconFrame = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(8),
            VerticalAlignment = VerticalAlignment.Center,
            Child = LauncherIcons.Create(icon, 15, _iconBrush, thickness: 1.7)
        };

        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 10,
            FontFamily = LauncherTheme.DisplayFont,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 1.1,
            Foreground = LauncherTheme.MutedBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        _value = new TextBlock
        {
            Text = Strings.StateUnknown,
            FontSize = 23,
            FontFamily = LauncherTheme.MonoFont,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 0.6,
            VerticalAlignment = VerticalAlignment.Center
        };

        _caption = new TextBlock
        {
            Text = caption,
            FontSize = 10.5,
            Foreground = LauncherTheme.DimBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        head.Children.Add(_iconFrame);
        head.Children.Add(titleText);
        head.Children.Add(_badge);
        Grid.SetColumn(titleText, 1);
        Grid.SetColumn(_badge, 2);
        titleText.Margin = new Thickness(10, 0, 8, 0);

        var texts = new StackPanel
        {
            Spacing = 2,
            Margin = new Thickness(0, 14, 0, 0),
            Children = { _value, _caption }
        };

        // A lit strip across the top of the tile: the colour of the readout, dimmed to a lamp.
        _topBar = new Border
        {
            Height = 2,
            CornerRadius = new CornerRadius(1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(-14, -12, -14, 12),
            Background = new SolidColorBrush(Fade(accent, 0x66))
        };

        var content = new StackPanel { Children = { _topBar, head, texts } };

        _surface = new Border
        {
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12),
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
                _surface.BorderBrush = new SolidColorBrush(Fade(_accent, 0xA6));
        };

        PointerExited += (_, _) => _surface.BorderBrush = new SolidColorBrush(Fade(_accent, 0x3D));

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

    /// <summary>Replaces the small line under the state, for a live readout of the same tile.</summary>
    public void SetCaption(string caption) => _caption.Text = caption;

    private void ApplyAccent()
    {
        _iconBrush.Color = _accent;
        _value.Foreground = new SolidColorBrush(_accent);
        _badgeText.Foreground = new SolidColorBrush(_accent);
        _badge.Background = new SolidColorBrush(Fade(_accent, 0x1F));
        _iconFrame.Background = new SolidColorBrush(Fade(_accent, 0x14));
        _surface.BorderBrush = new SolidColorBrush(Fade(_accent, 0x33));
        _topBar.Background = new SolidColorBrush(Fade(_accent, 0x59));

        _surface.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Fade(_accent, 0x16), 0),
                new GradientStop(Color.Parse("#FF0F1720"), 0.55),
                new GradientStop(Color.Parse("#FF0A1017"), 1)
            }
        };
    }

    private static Color Fade(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
