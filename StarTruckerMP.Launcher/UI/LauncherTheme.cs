using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// Button flavours used across the launcher.
/// </summary>
internal enum ActionVariant
{
    /// <summary>Amber gradient, used for the single main action (PLAY).</summary>
    Primary,

    /// <summary>Raised panel surface for ordinary actions.</summary>
    Secondary,

    /// <summary>Borderless, low emphasis action.</summary>
    Ghost,

    /// <summary>Filled amber, used for the one action a card exists for.</summary>
    Accent
}

/// <summary>
/// Single source of truth for the launcher look: the night-route palette, the type scale and the
/// handful of building blocks (panels, headings, fields, buttons) the screens compose. Every page
/// draws from this file, so the whole launcher changes its face in one place.
/// </summary>
internal static class LauncherTheme
{
    // Night route palette: a cold near-black cabin, warm amber lamps and a quiet mint signal.
    public static readonly Color SpaceColor = Color.Parse("#05080D");
    public static readonly Color PanelColor = Color.Parse("#0B1118");
    public static readonly Color PanelRaisedColor = Color.Parse("#121C26");
    public static readonly Color FieldColor = Color.Parse("#080D14");
    public static readonly Color EdgeColor = Color.Parse("#1E2937");
    public static readonly Color CreamColor = Color.Parse("#F4EBDB");
    public static readonly Color MutedColor = Color.Parse("#8FA0B1");
    public static readonly Color DimColor = Color.Parse("#5F6E7D");
    public static readonly Color AmberColor = Color.Parse("#F5A94C");
    public static readonly Color EmberColor = Color.Parse("#DB7A31");
    public static readonly Color InkColor = Color.Parse("#181007");
    public static readonly Color TealColor = Color.Parse("#4CCBAA");
    public static readonly Color SkyColor = Color.Parse("#7CA8EA");
    public static readonly Color DangerColor = Color.Parse("#E45B41");
    public static readonly Color LogColor = Color.Parse("#C3D3E2");
    public static readonly Color HeaderColor = Color.Parse("#06090E");

    public static readonly IBrush SpaceBrush = new SolidColorBrush(SpaceColor);
    public static readonly IBrush PanelBrush = new SolidColorBrush(PanelColor);
    public static readonly IBrush PanelRaisedBrush = new SolidColorBrush(PanelRaisedColor);
    public static readonly IBrush FieldBrush = new SolidColorBrush(FieldColor);
    public static readonly IBrush EdgeBrush = new SolidColorBrush(EdgeColor);
    public static readonly IBrush TextBrush = new SolidColorBrush(CreamColor);
    public static readonly IBrush MutedBrush = new SolidColorBrush(MutedColor);
    public static readonly IBrush DimBrush = new SolidColorBrush(DimColor);
    public static readonly IBrush AmberBrush = new SolidColorBrush(AmberColor);
    public static readonly IBrush EmberBrush = new SolidColorBrush(EmberColor);
    public static readonly IBrush TealBrush = new SolidColorBrush(TealColor);
    public static readonly IBrush SkyBrush = new SolidColorBrush(SkyColor);
    public static readonly IBrush DangerBrush = new SolidColorBrush(DangerColor);
    public static readonly IBrush LogBrush = new SolidColorBrush(LogColor);
    public static readonly IBrush HeaderBrush = new SolidColorBrush(HeaderColor);

    /// <summary>Card fill: a faint top-down wash, so a panel sits on the starfield with depth
    /// instead of reading as one flat painted rectangle.</summary>
    public static readonly IBrush CardBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#FF121B25"), 0),
            new GradientStop(Color.Parse("#FF0B1118"), 1)
        }
    };

    /// <summary>Hairline under a card heading that fades out to the right.</summary>
    public static readonly IBrush RuleBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#4D3A4A5C"), 0),
            new GradientStop(Color.Parse("#262F3C4A"), 0.5),
            new GradientStop(Color.Parse("#002F3C4A"), 1)
        }
    };

    /// <summary>The amber bar that marks a heading, a page title or the active navigation row.</summary>
    public static readonly IBrush AccentBarBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#FFF5A94C"), 0),
            new GradientStop(Color.Parse("#FFDB7A31"), 1)
        }
    };

    /// <summary>Fill for an ordinary action: a quiet cabin surface with a hairline edge.</summary>
    public static readonly IBrush ButtonSurfaceBrush = new SolidColorBrush(Color.Parse("#131D27"));

    // Segoe UI Variable is the Windows 11 face; Bahnschrift keeps the cockpit feel on systems
    // that do not ship it, and Segoe UI is the last fallback.
    public static readonly FontFamily DisplayFont = new("Segoe UI Variable Display, Bahnschrift, Segoe UI");
    public static readonly FontFamily BodyFont = new("Segoe UI Variable Text, Segoe UI, Bahnschrift");
    public static readonly FontFamily MonoFont = new("Cascadia Mono, Consolas, Courier New");

    public static readonly Cursor HandCursor = new(StandardCursorType.Hand);

    /// <summary>
    /// Bare button template. The Fluent button paints its own hover and pressed fills behind
    /// whatever content it gets, which left a translucent white square around our rounded
    /// surfaces, so every launcher button is templated down to a plain content presenter.
    /// </summary>
    public static readonly ControlTheme FlatButtonTheme = new(typeof(Button))
    {
        Setters =
        {
            new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<Button>((button, _) =>
                new ContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    Background = Brushes.Transparent,
                    [!ContentPresenter.ContentProperty] = button[!Button.ContentProperty],
                    [!ContentPresenter.ContentTemplateProperty] = button[!Button.ContentTemplateProperty],
                    [!ContentPresenter.HorizontalContentAlignmentProperty] =
                        button[!Button.HorizontalContentAlignmentProperty],
                    [!ContentPresenter.VerticalContentAlignmentProperty] =
                        button[!Button.VerticalContentAlignmentProperty]
                })),
            new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
            new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
            new Setter(TemplatedControl.PaddingProperty, new Thickness(0))
        }
    };

    /// <summary>Swaps a button to the flat template, so only our own surface is ever visible.</summary>
    public static Button Flatten(Button button)
    {
        button.Theme = FlatButtonTheme;
        return button;
    }

    /// <summary>Small uppercase tag: the technical voice of the interface, always letterspaced.</summary>
    public static TextBlock Kicker(string text, IBrush? brush = null, double size = 9) => new()
    {
        Text = text,
        FontFamily = MonoFont,
        FontSize = size,
        FontWeight = FontWeight.SemiBold,
        LetterSpacing = size > 10 ? 1.4 : 2,
        Foreground = brush ?? DimBrush,
        VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>Panel heading: small, uppercase, cream, with the amber accent carried by the bar.</summary>
    public static TextBlock PanelTitle(string text) => new()
    {
        Text = text,
        FontFamily = DisplayFont,
        FontSize = 11,
        FontWeight = FontWeight.Bold,
        LetterSpacing = 1.3,
        Foreground = TextBrush,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    /// <summary>Small caption / helper text under a control.</summary>
    public static TextBlock Caption(string text, double size = 11, IBrush? brush = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = brush ?? MutedBrush,
        TextWrapping = TextWrapping.Wrap
    };

    /// <summary>A label + input row with one fixed label column so every form lines up.</summary>
    public static Grid Field(string label, Control input)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("96,*") };

        row.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = MutedBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        row.Children.Add(input);
        Grid.SetColumn(input, 1);
        return row;
    }

    /// <summary>
    /// Rounded panel: a lit top edge, an amber bar beside the heading and a hairline divider.
    /// The heading keeps the note on the right, so a card explains itself in one line.
    /// </summary>
    public static Border Card(string title, string? note, params Control[] children)
    {
        var bar = new Border
        {
            Width = 2,
            Height = 11,
            CornerRadius = new CornerRadius(1),
            Background = AccentBarBrush,
            Margin = new Thickness(0, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        var label = PanelTitle(title);

        // The note sits in the flexible column, so a long note shortens with an ellipsis
        // instead of pushing the heading past the card edge.
        var heading = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };

        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { bar, label }
        };

        heading.Children.Add(titleRow);

        if (!string.IsNullOrWhiteSpace(note))
        {
            var noteText = new TextBlock
            {
                Text = note,
                FontFamily = MonoFont,
                FontSize = 9,
                LetterSpacing = 0.4,
                Foreground = DimBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 0, 0, 0)
            };

            heading.Children.Add(noteText);
            Grid.SetColumn(noteText, 1);
        }

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(heading);
        content.Children.Add(new Border { Height = 1, Background = RuleBrush, Margin = new Thickness(0, 0, 0, 2) });

        foreach (var child in children)
            content.Children.Add(child);

        return new Border
        {
            Background = CardBrush,
            BorderBrush = EdgeBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(18, 16),
            Child = content
        };
    }

    public static TextBox StyleInput(TextBox input)
    {
        input.Background = FieldBrush;
        input.Foreground = TextBrush;
        input.BorderBrush = EdgeBrush;
        input.BorderThickness = new Thickness(1);
        input.MinHeight = 34;
        input.Padding = new Thickness(10, 7);
        input.FontSize = 12.5;
        input.FontFamily = BodyFont;
        return input;
    }

    public static ComboBox StyleCombo(ComboBox combo)
    {
        combo.Background = FieldBrush;
        combo.Foreground = TextBrush;
        combo.BorderBrush = EdgeBrush;
        combo.BorderThickness = new Thickness(1);
        combo.MinHeight = 34;
        combo.FontSize = 12.5;
        combo.FontFamily = BodyFont;
        return combo;
    }

    public static CheckBox StyleCheck(CheckBox check)
    {
        check.Foreground = MutedBrush;
        check.FontSize = 12.5;
        check.FontFamily = BodyFont;
        check.VerticalContentAlignment = VerticalAlignment.Center;
        return check;
    }

    /// <summary>
    /// Builds a button whose whole surface is one of our own borders.
    /// The Fluent theme paints its hover overlay behind the content, so an
    /// opaque inner surface keeps the palette exact while hover/pressed states
    /// stay under our control.
    /// </summary>
    public static Button MakeButton(
        string text,
        ActionVariant variant = ActionVariant.Secondary,
        Action? onClick = null,
        bool stretch = true,
        double fontSize = 12.5,
        Thickness? padding = null,
        IconKind? icon = null,
        bool chevron = false)
    {
        var (background, hover, foreground, border) = VariantBrushes(variant);

        var label = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontFamily = DisplayFont,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.3,
            Foreground = new SolidColorBrush(foreground),
            HorizontalAlignment = icon is null ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            TextAlignment = icon is null ? TextAlignment.Center : TextAlignment.Left,
            TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center
        };

        // An icon turns the button into a row: the glyph leads, the caption follows, and the
        // chevron marks it as navigation. Plain actions keep the centred label.
        Control content;
        if (icon is null)
        {
            content = label;
        }
        else
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            var glyph = new Grid
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children = { LauncherIcons.Create(icon.Value, 16, new SolidColorBrush(foreground)) }
            };

            row.Children.Add(glyph);
            row.Children.Add(label);
            Grid.SetColumn(label, 1);

            if (chevron)
            {
                var arrow = LauncherIcons.Create(IconKind.ChevronDown, 11, MutedBrush);
                arrow.RenderTransform = new RotateTransform(-90);
                arrow.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(arrow);
                Grid.SetColumn(arrow, 2);
            }

            content = row;
        }

        var surface = new Border
        {
            Background = background,
            BorderBrush = border is null ? null : new SolidColorBrush(border.Value),
            BorderThickness = new Thickness(border is null ? 0 : 1),
            CornerRadius = new CornerRadius(10),
            Padding = padding ?? new Thickness(16, 9),
            Child = content
        };

        var button = Flatten(new Button
        {
            Content = surface,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = HandCursor,
            HorizontalAlignment = stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center
        });

        button.PointerEntered += (_, _) =>
        {
            if (button.IsEnabled)
                surface.Background = hover;
        };

        button.PointerExited += (_, _) => surface.Background = background;

        button.PropertyChanged += (_, args) =>
        {
            if (args.Property == InputElement.IsEnabledProperty)
                surface.Opacity = button.IsEnabled ? 1 : 0.4;
        };

        if (onClick is not null)
            button.Click += (_, _) => onClick();

        return button;
    }

    private static (IBrush background, IBrush hover, Color foreground, Color? border) VariantBrushes(
        ActionVariant variant)
    {
        switch (variant)
        {
            case ActionVariant.Primary:
                return (
                    Gradient(Color.Parse("#FFBD6E"), Color.Parse("#E07F31")),
                    Gradient(Color.Parse("#FFCC86"), Color.Parse("#EE8F3E")),
                    InkColor,
                    null);

            case ActionVariant.Accent:
                return (
                    Gradient(Color.Parse("#F8AF54"), Color.Parse("#DE7C30")),
                    Gradient(Color.Parse("#FFC271"), Color.Parse("#EB8B3A")),
                    InkColor,
                    null);

            case ActionVariant.Ghost:
                return (
                    Brushes.Transparent,
                    new SolidColorBrush(Color.Parse("#14F4EBDB")),
                    MutedColor,
                    null);

            default:
                return (
                    ButtonSurfaceBrush,
                    new SolidColorBrush(Color.Parse("#1D2937")),
                    CreamColor,
                    Color.Parse("#26323F"));
        }
    }

    private static IBrush Gradient(Color from, Color to) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(from, 0),
            new GradientStop(to, 1)
        }
    };
}
