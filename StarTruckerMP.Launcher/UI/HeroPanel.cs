using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// Backdrop of the dashboard banner: deep space, a warm glow, a hauler gate drawn from
/// rings and ticks, and a scrim on the left so the title and the PLAY button always read.
/// Everything is drawn from shapes, so the banner needs no artwork and stays sharp.
/// </summary>
internal sealed class HeroPanel : Control
{
    private const int StarCount = 120;
    private const int TickCount = 64;
    private const int Seed = 2380051;

    private static readonly Star[] Stars = BuildStars();

    private static readonly IBrush Sky = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#FF060A11"), 0),
            new GradientStop(Color.Parse("#FF0B1522"), 0.55),
            new GradientStop(Color.Parse("#FF080F18"), 1)
        }
    };

    private static readonly IBrush WarmGlow = new RadialGradientBrush
    {
        Center = new RelativePoint(0.78, 0.48, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.78, 0.48, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.55, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.95, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#4DF2A33C"), 0),
            new GradientStop(Color.Parse("#140E1620"), 0.55),
            new GradientStop(Color.Parse("#00060A11"), 1)
        }
    };

    private static readonly IBrush CoolGlow = new RadialGradientBrush
    {
        Center = new RelativePoint(0.98, 0.95, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.98, 0.95, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.45, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.7, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#2E5BC8B0"), 0),
            new GradientStop(Color.Parse("#00060A11"), 1)
        }
    };

    private static readonly IBrush Scrim = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#F2050910"), 0),
            new GradientStop(Color.Parse("#E6050910"), 0.34),
            new GradientStop(Color.Parse("#00050910"), 0.72)
        }
    };

    private static readonly IBrush Portal = new SolidColorBrush(Color.Parse("#F0070C13"));

    private static readonly IBrush PortalGlow = new RadialGradientBrush
    {
        Center = new RelativePoint(0.5, 0.42, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.5, 0.42, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.75, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#3DF2A33C"), 0),
            new GradientStop(Color.Parse("#00070C13"), 1)
        }
    };

    private static readonly Pen PortalHalo = new(new SolidColorBrush(Color.Parse("#38F3E7D0")), 1);

    private static readonly IBrush PortalDot = new SolidColorBrush(Color.Parse("#FFF3E7D0"));

    private static readonly IBrush StarBright = new SolidColorBrush(Color.Parse("#7AF3E7D0"));
    private static readonly IBrush StarMid = new SolidColorBrush(Color.Parse("#40F3E7D0"));
    private static readonly IBrush StarWarm = new SolidColorBrush(Color.Parse("#59F2A33C"));

    private static readonly Pen RingOuter = new(new SolidColorBrush(Color.Parse("#44F2A33C")), 1.2);
    private static readonly Pen RingInner = new(new SolidColorBrush(Color.Parse("#22F2A33C")), 1);
    private static readonly Pen RingEdge = new(new SolidColorBrush(Color.Parse("#66F2A33C")), 1.6);
    private static readonly Pen Crease = new(new SolidColorBrush(Color.Parse("#22F3E7D0")), 1);
    private static readonly Pen Horizon = new(new SolidColorBrush(Color.Parse("#1AF2A33C")), 1);
    private static readonly Pen Tick = new(new SolidColorBrush(Color.Parse("#4DF2A33C")), 1);

    public HeroPanel()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    public override void Render(DrawingContext context)
    {
        var bounds = Bounds;

        if (bounds.Width < 8 || bounds.Height < 8)
            return;

        var rect = new Rect(bounds.Size);
        var rounded = new RoundedRect(rect, 18);

        context.DrawRectangle(Sky, null, rounded);
        context.DrawRectangle(WarmGlow, null, rounded);
        context.DrawRectangle(CoolGlow, null, rounded);

        foreach (var star in Stars)
        {
            context.FillRectangle(
                star.Tier == 2 ? StarBright : star.Tier == 1 ? StarMid : StarWarm,
                new Rect(star.X * bounds.Width, star.Y * bounds.Height, star.Size, star.Size));
        }

        DrawGate(context, bounds.Size);
        context.DrawRectangle(Scrim, null, rounded);
    }

    /// <summary>The hauler gate: two rings, tick marks and a dark disc that reads as the portal.</summary>
    private static void DrawGate(DrawingContext context, Size bounds)
    {
        var center = new Point(bounds.Width * 0.755, bounds.Height * 0.5);
        var radius = Math.Min(bounds.Height * 0.8, bounds.Width * 0.27);

        if (radius < 20)
            return;

        context.DrawEllipse(null, RingOuter, center, radius, radius);
        context.DrawEllipse(null, RingInner, center, radius * 0.8, radius * 0.8);

        for (var i = 0; i < TickCount; i++)
        {
            var angle = i * Math.PI * 2 / TickCount;
            var inner = radius * 0.93;
            var outer = radius * (i % 8 == 0 ? 1.07 : 1.02);

            context.DrawLine(
                Tick,
                new Point(center.X + Math.Cos(angle) * inner, center.Y + Math.Sin(angle) * inner),
                new Point(center.X + Math.Cos(angle) * outer, center.Y + Math.Sin(angle) * outer));
        }

        context.DrawEllipse(Portal, RingEdge, center, radius * 0.64, radius * 0.64);
        context.DrawEllipse(PortalGlow, null, center, radius * 0.6, radius * 0.6);
        context.DrawEllipse(null, Crease, center, radius * 0.66, radius * 0.66);
        context.DrawEllipse(null, RingInner, center, radius * 0.42, radius * 0.42);
        context.DrawEllipse(null, PortalHalo, center, radius * 0.26, radius * 0.26);
        context.DrawEllipse(PortalDot, null, new Point(center.X, center.Y - radius * 0.44), 2.4, 2.4);

        context.DrawLine(
            Horizon,
            new Point(0, bounds.Height * 0.74),
            new Point(bounds.Width, bounds.Height * 0.74));
    }

    private static Star[] BuildStars()
    {
        var random = new Random(Seed);
        var stars = new Star[StarCount];

        for (var i = 0; i < stars.Length; i++)
        {
            var tier = random.Next(0, 3);
            stars[i] = new Star(
                random.NextDouble(),
                random.NextDouble() * 0.94,
                tier == 2 ? 1.9 : 0.9 + random.NextDouble() * 0.7,
                tier);
        }

        return stars;
    }

    private readonly struct Star
    {
        public Star(double x, double y, double size, int tier)
        {
            X = x;
            Y = y;
            Size = size;
            Tier = tier;
        }

        public double X { get; }

        public double Y { get; }

        public double Size { get; }

        public int Tier { get; }
    }
}
