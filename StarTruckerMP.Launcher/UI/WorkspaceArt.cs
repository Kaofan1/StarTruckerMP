using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// Faint texture behind the pages: soft diagonal hairlines and one wide arc in the corner. It
/// keeps short pages from ending in flat empty space without adding panels nobody needs.
/// </summary>
internal sealed class WorkspaceArt : Control
{
    private const double BeamStep = 46;
    private const int BeamCount = 26;

    private static readonly Pen BeamPen = new(new SolidColorBrush(Color.Parse("#0AF4EBDB")), 1);
    private static readonly Pen ArcPen = new(new SolidColorBrush(Color.Parse("#14F5A94C")), 1.4);
    private static readonly Pen ArcInnerPen = new(new SolidColorBrush(Color.Parse("#0AF5A94C")), 1);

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

        // Diagonal light lines: they read as a cockpit texture and never fight the cards.
        for (var i = 0; i < BeamCount; i++)
        {
            var x = bounds.Width * 0.45 + i * BeamStep;
            context.DrawLine(BeamPen, new Point(x, bounds.Height), new Point(x + bounds.Height * 0.5, 0));
        }

        var center = new Point(bounds.Width * 1.02, bounds.Height * 0.98);
        var radius = Math.Min(bounds.Width, bounds.Height) * 0.62;

        context.DrawEllipse(null, ArcPen, center, radius, radius);
        context.DrawEllipse(null, ArcInnerPen, center, radius * 0.7, radius * 0.7);
        context.DrawEllipse(null, ArcInnerPen, center, radius * 1.32, radius * 1.32);
    }
}
