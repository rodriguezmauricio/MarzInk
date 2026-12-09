using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A candle chart's own options live on the chart (his ask, 9 Dec 2026, mock A): right-click a chart, with any tool,
/// for its indicators, its type (candles, bars, line, area) and Adjust line, which shows a few dots on the line it was
/// drawn from; dragging a dot bends that stretch and the candles follow. Esc, a click away or another tool ends it.
/// Like moving an arrow, a type change or an adjustment is not an undo step of its own; Delete chart is.
/// </summary>
public partial class InkWindow
{
    private CandleStroke? adjusting;
    private List<int> adjustHandles = new();
    private readonly List<Ellipse> adjustDots = new();
    private int adjustGrab = -1;
    private Point adjustFrom;
    private List<(double X, double Y)> adjustStartPath = new();

    private const double ChartReach = 12; // a right-click this close to a chart still finds it
    private const double DotReach = 14;   // a press this close to a dot takes it

    /// <summary>The chart under <paramref name="at"/>, topmost first: a candle line or a stamped pattern.</summary>
    private Stroke? ChartAt(Point at)
    {
        foreach (var s in Ink.Strokes.Reverse())
        {
            var candles = s switch { CandleStroke c => c.Chart, PatternStroke p => p.Chart, _ => null };
            if (candles != null && Charts.Contains(Charts.Bounds(candles, ChartReach), at.X, at.Y)) return s;
        }
        return null;
    }

    private void Ink_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (Ink.IsMouseCaptured || stroke != null) return; // mid-drawing: not now
        if (ChartAt(e.GetPosition(Ink)) is not { } chart) return;
        e.Handled = true;
        ShowChartMenu(chart);
    }

    /// <summary>The chart's menu: indicators, chart type, adjust, settings, delete.</summary>
    internal void ShowChartMenu(Stroke chart)
    {
        var menu = new ContextMenu { Style = (Style)toolbar.Resources["BarMenu"], Placement = PlacementMode.MousePoint, PlacementTarget = Ink };
        void Item(string header, Action run, bool on = false, bool enabled = true)
        {
            var item = new MenuItem { Style = (Style)toolbar.Resources["BarMenuItem"], Header = header, IsChecked = on, IsEnabled = enabled };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }
        void Line() => menu.Items.Add(new Separator { Style = (Style)toolbar.Resources["BarMenuLine"] });

        // Indicators: the moving averages, on or off for every candle line (periods and colors in Indicator settings).
        foreach (var spec in manager.Settings.InkCandleAverages)
        {
            var avg = spec;
            Item(avg.Name, () =>
            {
                avg.On = !avg.On;
                manager.SaveSoon();
                Averages.Use(manager.Settings.InkCandleAverages);
                RedrawCandles();
                toolbar.SetStatus($"{avg.Name} {(avg.On ? "on" : "off")}");
            }, avg.On, chart is CandleStroke);
        }
        Line();
        var kind = chart switch { CandleStroke c => c.Kind, PatternStroke p => p.Kind, _ => ChartKind.Candles };
        foreach (var k in Charts.All)
        {
            var chosen = k;
            Item(ChartName(k), () => SetChartKind(chart, chosen), kind == k);
        }
        Line();
        Item("Adjust line (drag the dots)", () => BeginAdjust((CandleStroke)chart), adjusting == chart, chart is CandleStroke);
        Item("Indicator settings...", () => InkSettingsWindow.ShowOnce(this, manager));
        Item("Delete chart", () => DeleteChart(chart));
        menu.IsOpen = true;
    }

    private static string ChartName(ChartKind k) => k switch
    {
        ChartKind.Bars => "Bars (OHLC)",
        ChartKind.Line => "Line",
        ChartKind.Area => "Area",
        _ => "Candles",
    };

    /// <summary>This chart switches type, and new charts start as that type too.</summary>
    private void SetChartKind(Stroke chart, ChartKind kind)
    {
        if (chart is CandleStroke c) c.SetKind(kind);
        else if (chart is PatternStroke p) p.SetKind(kind);
        manager.Settings.InkChartKind = kind.ToString();
        manager.SaveSoon();
        toolbar.SetStatus($"Chart type: {ChartName(kind)} (new charts too)");
        Log.Info($"Draw on screen: chart type {kind}");
    }

    /// <summary>The chart goes; Undo brings it back.</summary>
    private void DeleteChart(Stroke chart)
    {
        if (chart == adjusting) EndAdjust();
        if (!Ink.Strokes.Contains(chart)) return;
        Ink.Strokes.Remove(chart);
        board.Erased(new[] { new List<Stroke> { chart } });
        toolbar.Refresh();
    }

    // ---------- Adjust line ----------

    private void BeginAdjust(CandleStroke chart)
    {
        EndAdjust();
        adjusting = chart;
        adjustHandles = Charts.Handles(chart.Path);
        foreach (var _ in adjustHandles)
        {
            var dot = new Ellipse
            {
                Width = 14, Height = 14, Fill = Theme.Accent, Stroke = new SolidColorBrush(Color.FromRgb(0x0A, 0x09, 0x07)), StrokeThickness = 2,
                IsHitTestVisible = false,
            };
            adjustDots.Add(dot);
            StripLayer.Children.Add(dot);
        }
        PlaceAdjustDots();
        toolbar.SetStatus("Drag a dot to bend the line. Esc or click away when done");
    }

    internal void EndAdjust()
    {
        if (adjusting == null) return;
        adjusting = null;
        adjustGrab = -1;
        foreach (var dot in adjustDots) StripLayer.Children.Remove(dot);
        adjustDots.Clear();
        adjustHandles.Clear();
    }

    /// <summary>After Undo, Clear or the eraser: the dots go with their chart.</summary>
    private void EndAdjustIfGone()
    {
        if (adjusting != null && !Ink.Strokes.Contains(adjusting)) EndAdjust();
    }

    private void PlaceAdjustDots()
    {
        if (adjusting == null) return;
        var path = adjusting.Path;
        for (int i = 0; i < adjustHandles.Count && i < adjustDots.Count; i++)
        {
            var (x, y) = path[adjustHandles[i]];
            Canvas.SetLeft(adjustDots[i], x - adjustDots[i].Width / 2);
            Canvas.SetTop(adjustDots[i], y - adjustDots[i].Height / 2);
        }
    }

    /// <summary>A press while adjusting: on a dot it takes that dot; anywhere else the adjusting ends. Always handled.</summary>
    private bool AdjustPress(Point at)
    {
        if (adjusting == null) return false;
        var path = adjusting.Path;
        int best = -1;
        double bestDistance = DotReach;
        foreach (var h in adjustHandles)
        {
            double d = Math.Sqrt((path[h].X - at.X) * (path[h].X - at.X) + (path[h].Y - at.Y) * (path[h].Y - at.Y));
            if (d <= bestDistance) { best = h; bestDistance = d; }
        }
        if (best < 0)
        {
            EndAdjust();
            return true;
        }
        adjustGrab = best;
        adjustFrom = at;
        adjustStartPath = path;
        Ink.CaptureMouse();
        return true;
    }

    private void AdjustTo(Point at)
    {
        if (adjusting == null || adjustGrab < 0) return;
        adjusting.SetPath(Charts.DragHandle(adjustStartPath, adjustHandles, adjustGrab, at.X - adjustFrom.X, at.Y - adjustFrom.Y));
        PlaceAdjustDots();
    }
}
