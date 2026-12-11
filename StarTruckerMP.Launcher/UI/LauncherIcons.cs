using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace StarTruckerMP.Launcher.UI;

/// <summary>Icons the shell draws. Each one is a 24x24 line drawing, so it stays crisp at any size.</summary>
internal enum IconKind
{
    Home,
    Truck,
    Server,
    Modules,
    Settings,
    Power,
    Play,
    Download,
    Refresh,
    ShieldCheck,
    Radar,
    Box,
    Folder,
    Globe,
    Minimize,
    Maximize,
    Restore,
    Close,
    ChevronDown,
    Check
}

/// <summary>
/// Geometry-only icon set. Drawing the icons instead of shipping PNGs keeps the installer
/// small and lets every icon follow the palette when a control changes state.
/// </summary>
internal static class LauncherIcons
{
    public static Control Create(IconKind kind, double size, IBrush brush, bool filled = false, double thickness = 1.6)
    {
        var path = new ShapePath
        {
            Data = Geometry.Parse(PathData(kind)),
            Stroke = filled ? null : brush,
            Fill = filled ? brush : null,
            StrokeThickness = thickness,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round
        };

        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Child = canvas
        };
    }

    private static string PathData(IconKind kind) => kind switch
    {
        IconKind.Home =>
            "M3.8 11 L12 4 L20.2 11 M5.8 9.4 V19.4 A0.6 0.6 0 0 0 6.4 20 H17.6 A0.6 0.6 0 0 0 18.2 19.4 V9.4 M9.8 20 V14.4 H14.2 V20",

        IconKind.Truck =>
            "M3 16.4 V8.6 H12.6 V16.4 M12.6 11.6 H16.4 L19.6 14.8 V16.4 H12.6 " +
            "M7 19 A1.9 1.9 0 1 0 7 15.2 A1.9 1.9 0 1 0 7 19 " +
            "M16.6 19 A1.9 1.9 0 1 0 16.6 15.2 A1.9 1.9 0 1 0 16.6 19",

        IconKind.Server =>
            "M4 5.4 A0.9 0.9 0 0 1 4.9 4.5 H19.1 A0.9 0.9 0 0 1 20 5.4 V9.1 A0.9 0.9 0 0 1 19.1 10 H4.9 A0.9 0.9 0 0 1 4 9.1 Z " +
            "M4 14.9 A0.9 0.9 0 0 1 4.9 14 H19.1 A0.9 0.9 0 0 1 20 14.9 V18.6 A0.9 0.9 0 0 1 19.1 19.5 H4.9 A0.9 0.9 0 0 1 4 18.6 Z " +
            "M7 7.25 H7.02 M7 16.75 H7.02",

        IconKind.Modules =>
            "M4 4.6 H9.8 V10.4 H4 Z M14.2 4.6 H20 V10.4 H14.2 Z M4 13.6 H9.8 V19.4 H4 Z M17.1 13.4 V19.6 M14 16.5 H20.2",

        IconKind.Settings =>
            "M12 8.6 A3.4 3.4 0 1 0 12 15.4 A3.4 3.4 0 1 0 12 8.6 M12 3.6 V6 M12 18 V20.4 M3.6 12 H6 M18 12 H20.4 " +
            "M6.1 6.1 L7.8 7.8 M16.2 16.2 L17.9 17.9 M17.9 6.1 L16.2 7.8 M7.8 16.2 L6.1 17.9",

        IconKind.Power =>
            "M12 3.6 V11.2 M7.4 6.4 A7.2 7.2 0 1 0 16.6 6.4",

        IconKind.Play =>
            "M8.6 5.2 L18.6 12 L8.6 18.8 Z",

        IconKind.Download =>
            "M12 4 V14.2 M8.2 10.6 L12 14.4 L15.8 10.6 M4.8 19.2 H19.2",

        IconKind.Refresh =>
            "M19.2 12 A7.2 7.2 0 1 1 16.4 6 M19.6 4.2 V8.6 H15.2",

        IconKind.ShieldCheck =>
            "M12 3.6 L19.2 6.2 V11.6 C19.2 15.9 16.1 19 12 20.4 C7.9 19 4.8 15.9 4.8 11.6 V6.2 Z " +
            "M8.8 11.9 L11.3 14.4 L15.4 9.8",

        IconKind.Radar =>
            "M12 4.2 A7.8 7.8 0 1 0 12 19.8 A7.8 7.8 0 1 0 12 4.2 " +
            "M12 8.4 A3.6 3.6 0 1 0 12 15.6 A3.6 3.6 0 1 0 12 8.4 M12 12 L17.4 6.6",

        IconKind.Box =>
            "M4 8.1 L12 4.2 L20 8.1 V16 L12 19.9 L4 16 Z M4 8.1 L12 12 L20 8.1 M12 12 V19.9",

        IconKind.Folder =>
            "M3.8 7.2 A1 1 0 0 1 4.8 6.2 H9.4 L11.2 8.4 H19.2 A1 1 0 0 1 20.2 9.4 V17.4 A1 1 0 0 1 19.2 18.4 H4.8 A1 1 0 0 1 3.8 17.4 Z",

        IconKind.Globe =>
            "M12 4 A8 8 0 1 0 12 20 A8 8 0 1 0 12 4 M4.6 9.6 H19.4 M4.6 14.4 H19.4 " +
            "M12 4 C9.4 6.4 8.2 9 8.2 12 C8.2 15 9.4 17.6 12 20 M12 4 C14.6 6.4 15.8 9 15.8 12 C15.8 15 14.6 17.6 12 20",

        IconKind.Minimize => "M5.5 12 H18.5",

        IconKind.Maximize => "M6.2 6.2 H17.8 V17.8 H6.2 Z",

        IconKind.Restore => "M8 8 H18 V18 H8 Z M8 8 V5.8 H20 V17.6 H18",

        IconKind.Close => "M6.6 6.6 L17.4 17.4 M17.4 6.6 L6.6 17.4",

        IconKind.Check => "M6.2 12.4 L10.4 16.6 L18 7.8",

        _ => "M7.2 10 L12 14.8 L16.8 10"
    };
}
