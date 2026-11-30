using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// Faint texture behind the pages: a slow grid and one oversized ring in the corner. It keeps
/// short pages from ending in flat empty space without adding panels nobody needs.
/// </summary>
internal sealed class WorkspaceArt : Control
{
    private const double GridStep = 64;

    private static readonly Pen GridPen = new(new SolidColorBrush(Color.Parse("#0DF3E7D0")), 1);

    private static readonly Pen RingPen = new(new SolidColorBrush(Color.Parse("#12F2A33C")), 1.4);
    private static readonly Pen RingInnerPen = new(new SolidColorBrush(Color.Parse("#0AF2A33C")), 1);

    public WorkspaceArt()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    public override void Render(DrawingContext context)
    {
        var bounds = Bounds;

        if (bounds.Width < 40 || bounds.Height < 40)
            return;

        for (var x = GridStep; x < bounds.Width; x += GridStep)
            context.DrawLine(GridPen, new Point(x, 0), new Point(x, bounds.Height));

        for (var y = GridStep; y < bounds.Height; y += GridStep)
            context.DrawLine(GridPen, new Point(0, y), new Point(bounds.Width, y));

        var center = new Point(bounds.Width * 0.88, bounds.Height * 0.92);
        var radius = Math.Min(bounds.Width, bounds.Height) * 0.52;

        context.DrawEllipse(null, RingPen, center, radius, radius);
        context.DrawEllipse(null, RingInnerPen, center, radius * 0.74, radius * 0.74);
        context.DrawEllipse(null, RingInnerPen, center, radius * 1.24, radius * 1.24);
    }
}
