using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StarTruckerMP.Launcher.UI;

/// <summary>
/// A thin strip under a card status line: it fills with the download percentage while a file
/// comes down, and stays dim and full while the launcher looks a release up or unpacks it, so
/// the card never looks frozen during a long job.
/// </summary>
internal sealed class ProgressStrip : Border
{
    private readonly Border _fill;
    private readonly ColumnDefinitions _columns = new("100*,0*");

    public ProgressStrip()
    {
        Height = 4;
        CornerRadius = new CornerRadius(2);
        Margin = new Thickness(0, 8, 0, 0);
        ClipToBounds = true;
        IsVisible = false;
        Background = new SolidColorBrush(Color.Parse("#1B2430"));

        _fill = new Border
        {
            Background = LauncherTheme.AmberBrush,
            CornerRadius = new CornerRadius(2),
            Opacity = 0.3
        };

        var grid = new Grid { ColumnDefinitions = _columns };
        grid.Children.Add(_fill);

        Child = grid;
    }

    /// <summary>Shows the strip with no known percentage: the launcher is working, not downloading.</summary>
    public void Begin()
    {
        IsVisible = true;
        _fill.Opacity = 0.3;
        Fill(100);
    }

    /// <summary>Shows how much of the file has arrived.</summary>
    public void SetPercent(int percent)
    {
        IsVisible = true;
        _fill.Opacity = 1;
        Fill(Math.Clamp(percent, 0, 100));
    }

    /// <summary>Hides the strip once the job is finished or has failed.</summary>
    public void Clear()
    {
        IsVisible = false;
        Fill(0);
    }

    private void Fill(int percent)
    {
        _columns[0].Width = new GridLength(percent, GridUnitType.Star);
        _columns[1].Width = new GridLength(100 - percent, GridUnitType.Star);
    }
}
