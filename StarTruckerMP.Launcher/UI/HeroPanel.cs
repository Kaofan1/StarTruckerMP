using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// Backdrop of the dashboard banner: a night sky, two orbit arcs, a beacon with its glow rings
/// and a planet limb along the bottom. Everything is drawn from shapes, so the banner needs no
/// artwork and stays sharp at any window size.
/// </summary>
internal sealed class HeroPanel : Control
{
    private const int StarCount = 110;
    private const int Seed = 2380051;

    private static readonly Star[] Stars = BuildStars();

    private static readonly IBrush Sky = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0.7, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#FF05080D"), 0),
            new GradientStop(Color.Parse("#FF0B1420"), 0.5),
            new GradientStop(Color.Parse("#FF070C13"), 1)
        }
    };

    private static readonly IBrush WarmGlow = new RadialGradientBrush
    {
        Center = new RelativePoint(0.8, 0.4, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.8, 0.4, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.48, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.95, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#70F5A94C"), 0),
            new GradientStop(Color.Parse("#1A0E1620"), 0.5),
            new GradientStop(Color.Parse("#00060A11"), 1)
        }
    };

    private static readonly IBrush CoolGlow = new RadialGradientBrush
    {
        Center = new RelativePoint(0.96, 0.02, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.96, 0.02, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.6, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#2E7CA8EA"), 0),
            new GradientStop(Color.Parse("#00060A11"), 1)
        }
    };

    private static readonly IBrush Scrim = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#F205080D"), 0),
            new GradientStop(Color.Parse("#E605080D"), 0.4),
            new GradientStop(Color.Parse("#0005080D"), 0.74)
        }
    };

    /// <summary>Shade under the copy, so the wordmark reads over the orbit arcs.</summary>
    private static readonly IBrush BottomShade = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#C705080D"), 0),
            new GradientStop(Color.Parse("#0005080D"), 1)
        }
    };

    private static readonly Pen OrbitOuter = new(new SolidColorBrush(Color.Parse("#5CF5A94C")), 1.3);
    private static readonly Pen OrbitMid = new(new SolidColorBrush(Color.Parse("#33F4EBDB")), 1);
    private static readonly Pen OrbitInner = new(new SolidColorBrush(Color.Parse("#26F5A94C")), 1);
    private static readonly Pen Beam = new(new SolidColorBrush(Color.Parse("#1AF4EBDB")), 1);

    private static readonly IBrush Beacon = new SolidColorBrush(Color.Parse("#FFFFE3B8"));

    private static readonly IBrush BeaconGlow = new RadialGradientBrush
    {
        Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#A6F5A94C"), 0),
            new GradientStop(Color.Parse("#0005080D"), 1)
        }
    };

    private static readonly IBrush Planet = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#FF101A26"), 0),
            new GradientStop(Color.Parse("#FF070C12"), 1)
        }
    };

    private static readonly Pen PlanetRim = new(new SolidColorBrush(Color.Parse("#5CF5A94C")), 1.8);

    private static readonly IBrush StarBright = new SolidColorBrush(Color.Parse("#8CF4EBDB"));
    private static readonly IBrush StarMid = new SolidColorBrush(Color.Parse("#4DF4EBDB"));
    private static readonly IBrush StarWarm = new SolidColorBrush(Color.Parse("#66F5A94C"));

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
        var rounded = new RoundedRect(rect, 16);

        context.DrawRectangle(Sky, null, rounded);
        context.DrawRectangle(WarmGlow, null, rounded);
        context.DrawRectangle(CoolGlow, null, rounded);

        foreach (var star in Stars)
        {
            context.FillRectangle(
                star.Tier == 2 ? StarBright : star.Tier == 1 ? StarMid : StarWarm,
                new Rect(star.X * bounds.Width, star.Y * bounds.Height, star.Size, star.Size));
        }

        DrawBeams(context, bounds.Size);
        DrawBeacon(context, bounds.Size);
        DrawPlanet(context, bounds.Size);

        context.DrawRectangle(BottomShade, null, rounded);
        context.DrawRectangle(Scrim, null, rounded);
    }

    /// <summary>Two wide arcs and a beacon: the route the banner is about.</summary>
    private static void DrawBeacon(DrawingContext context, Size bounds)
    {
        var center = new Point(bounds.Width * 0.79, bounds.Height * 0.44);
        var radius = Math.Min(bounds.Height * 0.86, bounds.Width * 0.3);

        if (radius < 20)
            return;

        context.DrawEllipse(null, OrbitOuter, center, radius, radius * 0.72);
        context.DrawEllipse(null, OrbitMid, center, radius * 0.74, radius * 0.53);
        context.DrawEllipse(null, OrbitInner, center, radius * 0.5, radius * 0.36);

        var glow = radius * 0.34;
        context.DrawEllipse(BeaconGlow, null, center, glow, glow);
        context.DrawEllipse(Beacon, null, center, 3.1, 3.1);

        // Four ticks on the widest orbit, like a compass frame around the beacon.
        for (var i = 0; i < 4; i++)
        {
            var angle = i * Math.PI / 2 + Math.PI / 4;
            var x = Math.Cos(angle) * radius;
            var y = Math.Sin(angle) * radius * 0.72;

            context.DrawLine(
                OrbitOuter,
                new Point(center.X + x * 0.94, center.Y + y * 0.94),
                new Point(center.X + x * 1.06, center.Y + y * 1.06));
        }
    }

    /// <summary>The limb of a planet along the bottom edge, which grounds the banner.</summary>
    private static void DrawPlanet(DrawingContext context, Size bounds)
    {
        var radius = bounds.Width * 0.82;
        var center = new Point(bounds.Width * 0.62, bounds.Height + radius * 1.42);

        context.DrawEllipse(Planet, PlanetRim, center, radius, radius);
    }

    private static void DrawBeams(DrawingContext context, Size bounds)
    {
        // Long diagonal light strokes that leave the corner and fade before the copy.
        for (var i = 0; i < 5; i++)
        {
            var offset = i * 26.0;
            context.DrawLine(
                Beam,
                new Point(bounds.Width * 0.52 + offset, bounds.Height),
                new Point(bounds.Width * 0.92 + offset, 0));
        }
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
                random.NextDouble() * 0.92,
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
