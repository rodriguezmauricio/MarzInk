using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// Draw on screen's line icons: one set, drawn in a 20 x 20 box with a 1.5 line and round ends, plus a filled part where
/// a shape reads better solid (an arrow's head, a caption's bar). No icon font: every icon is geometry, so the set looks
/// the same on every PC.
/// </summary>
internal static class InkIcons
{
    public const double Size = 20, Line = 1.5;

    private static readonly Dictionary<string, (Geometry? Outline, Geometry? Solid)> All = new()
    {
        ["Grip"] = (null, Dots((7.5, 5), (12.5, 5), (7.5, 10), (12.5, 10), (7.5, 15), (12.5, 15))),
        // A fountain-pen nib standing up: no other icon on the bar is upright, so it never reads as the arrow or the marker.
        ["Pen"] = (G("M 7,3 H 13 L 14.5,9.5 L 10,17.5 L 5.5,9.5 Z M 10,17.5 V 12.3"), Circle(10, 10.6, 1.5)),
        // A fat chisel marker over the wide band it leaves; the bar paints the band in the color in use, so it never
        // reads as the pen.
        ["Highlighter"] = (G("M 5.2,11.6 L 11.8,3.6 C 12.3,3 13.1,2.9 13.7,3.4 L 16.4,5.6 C 17,6.1 17.1,6.9 16.6,7.5 L 10,15.5 Z M 5.2,11.6 L 3.8,15.4 L 6.4,16.6 L 10,15.5"),
                              G("M 2,17.2 H 18 V 19.4 H 2 Z")),
        // The marked area with its number badge on the corner, as a frame looks on screen.
        ["Frame"] = (G("M 5,6 H 17 V 16.5 H 5 Z"), Circle(5, 6, 2.8)),
        ["Balloon"] = (G("M 5,3.5 H 15 C 16.1,3.5 17,4.4 17,5.5 V 11 C 17,12.1 16.1,13 15,13 H 9.5 L 6,16.5 V 13 H 5 C 3.9,13 3,12.1 3,11 V 5.5 C 3,4.4 3.9,3.5 5,3.5 Z"), null),
        // A curved arrow with a solid head, as an annotation arrow looks: unlike the straight tools beside it.
        ["Arrow"] = (G("M 3.5,15.5 C 5.5,9 9.5,6.6 13.4,7.4"), G("M 17,8.6 L 11.6,4.4 L 12.4,11.2 Z")),
        // Two candlesticks, one taller: the candle pen.
        ["Candles"] = (G("M 6.5,2.5 V 6 M 6.5,14.5 V 17.5 M 4.5,6 H 8.5 V 14.5 H 4.5 Z M 13.5,5 V 8.5 M 13.5,13 V 15.5 M 11.5,8.5 H 15.5 V 13 H 11.5 Z"), null),
        // An ellipse: the circle tool.
        ["Circle"] = (G("M 3,10 A 7,6 0 1 1 17,10 A 7,6 0 1 1 3,10 Z"), null),
        // A straight line between two end dots: the line tool.
        ["Line"] = (G("M 4.5,15.5 L 15.5,4.5"), Dots(1.7, (4.5, 15.5), (15.5, 4.5))),
        // A wavy line ending in a solid head: the path arrow follows the line you draw.
        ["PathArrow"] = (G("M 2.5,16.5 C 3.5,10.5 8.5,14.5 9.5,9.5 C 10.3,5.8 12.2,5 13.6,5.4"), G("M 17.5,6 L 12.4,2.6 L 12.6,9 Z")),
        // A small bubble with a long wavy tail down to the corner: the path bubble.
        ["PathBubble"] = (G("M 10,2.5 H 16 C 17,2.5 17.5,3 17.5,4 V 8 C 17.5,9 17,9.5 16,9.5 H 10 C 9,9.5 8.5,9 8.5,8 V 4 C 8.5,3 9,2.5 10,2.5 Z M 10.5,9.5 C 9,13.5 6,11.5 3,17.5"), null),
        // A round badge with a 1 in it: numbered steps.
        ["Steps"] = (G("M 3,10 A 7,7 0 1 1 17,10 A 7,7 0 1 1 3,10 Z M 8.6,7.4 L 10.4,6.4 V 13.6"), null),
        // Nine dots: More, every tool that is not on the bar.
        ["More"] = (null, Dots(1.5, (5, 5), (10, 5), (15, 5), (5, 10), (10, 10), (15, 10), (5, 15), (10, 15), (15, 15))),
        // A star: on the bar (filled) or not (outline), in the More menu.
        ["Star"] = (G("M 10,2.5 L 12.2,7.2 L 17.3,7.7 L 13.5,11.1 L 14.6,16.2 L 10,13.6 L 5.4,16.2 L 6.5,11.1 L 2.7,7.7 L 7.8,7.2 Z"), null),
        ["StarOn"] = (null, G("M 10,2.5 L 12.2,7.2 L 17.3,7.7 L 13.5,11.1 L 14.6,16.2 L 10,13.6 L 5.4,16.2 L 6.5,11.1 L 2.7,7.7 L 7.8,7.2 Z")),
        ["Note"] = (G("M 4,3.5 H 16 V 12 L 12,16.5 H 4 Z M 16,12 H 12 V 16.5 M 6.8,7 H 13.2 M 6.8,10 H 10.5"), null),
        // A dashed selection with the pointer that drags it out.
        ["Area"] = (G("M 2.5,4.5 V 2.5 H 4.5 M 7,2.5 H 9 M 11.5,2.5 H 13.5 V 4.5 M 13.5,7 V 8.5 M 2.5,7 V 9 M 2.5,11.5 V 13.5 H 4.5 M 7,13.5 H 8.5"),
                    G("M 10.5,9.5 V 18.2 L 12.6,16.2 L 14.1,19.2 L 15.7,18.4 L 14.2,15.5 H 17.2 Z")),
        // Pick a color: a drop with a glint.
        ["Pick"] = (G("M 10,2.8 C 12.6,6.2 15.2,9.2 15.2,12.2 C 15.2,15.1 12.9,17.3 10,17.3 C 7.1,17.3 4.8,15.1 4.8,12.2 C 4.8,9.2 7.4,6.2 10,2.8 Z M 7.6,12.6 C 7.7,13.9 8.6,14.8 9.8,15"), null),
        // A tilted block eraser over the line it wipes, its rubbing end solid: the eraser.
        ["Eraser"] = (G("M 2.8,12.2 L 10.8,4.2 L 15.6,9 L 7.6,17 Z M 9.5,17.5 H 17.5"), G("M 2.8,12.2 L 6,9 L 10.8,13.8 L 7.6,17 Z")),
        ["Undo"] = (G("M 7,4.5 L 3.5,8 L 7,11.5 M 3.5,8 H 12 C 14.5,8 16.5,10 16.5,12.25 C 16.5,14.5 14.5,16.5 12,16.5 H 8"), null),
        // Undo turned around.
        ["Redo"] = (G("M 13,4.5 L 16.5,8 L 13,11.5 M 16.5,8 H 8 C 5.5,8 3.5,10 3.5,12.25 C 3.5,14.5 5.5,16.5 8,16.5 H 12"), null),
        ["Clear"] = (G("M 3.5,5.5 H 16.5 M 8,5.5 V 3.5 H 12 V 5.5 M 5.2,5.5 L 6.2,16.8 H 13.8 L 14.8,5.5 M 8.6,8.6 V 13.8 M 11.4,8.6 V 13.8"), null),
        ["Copy"] = (G("M 7.5,7 H 15.5 C 16.1,7 16.5,7.4 16.5,8 V 16 C 16.5,16.6 16.1,17 15.5,17 H 7.5 C 6.9,17 6.5,16.6 6.5,16 V 8 C 6.5,7.4 6.9,7 7.5,7 Z M 3.5,13 V 4.5 C 3.5,3.9 3.9,3.5 4.5,3.5 H 13"), null),
        // Lock the drawings: a padlock. On, a press always draws a new one, even on a frame's line or an arrow.
        ["Lock"] = (G("M 6.5,9.5 V 7 C 6.5,4.8 8.1,3.2 10,3.2 C 11.9,3.2 13.5,4.8 13.5,7 V 9.5 M 4.8,9.5 H 15.2 V 17 H 4.8 Z"), Circle(10, 13.2, 1.3)),
        // Freeze the screen: a snowflake.
        ["Freeze"] = (G("M 10,2.5 V 17.5 M 3.5,6.25 L 16.5,13.75 M 3.5,13.75 L 16.5,6.25 M 8,3.8 L 10,5.6 L 12,3.8 M 8,16.2 L 10,14.4 L 12,16.2 M 3.6,9 L 6.1,8.4 L 5.4,5.9 M 16.4,11 L 13.9,11.6 L 14.6,14.1 M 3.6,11 L 6.1,11.6 L 5.4,14.1 M 16.4,9 L 13.9,8.4 L 14.6,5.9"), null),
        // Clicks go through to the app: a window with the pointer on it.
        ["Apps"] = (G("M 2.5,3.5 H 15.5 V 12.5 H 2.5 Z M 2.5,6 H 15.5"), G("M 9.5,8.5 V 18.2 L 11.6,16.2 L 13.1,19.2 L 14.7,18.4 L 13.2,15.5 H 16.2 Z")),
        // A tray with an arrow dropping into it: save to a file.
        ["Save"] = (G("M 10,3.5 V 12 M 6.5,8.8 L 10,12.3 L 13.5,8.8 M 3.5,12.5 V 15.5 C 3.5,16.1 3.9,16.5 4.5,16.5 H 15.5 C 16.1,16.5 16.5,16.1 16.5,15.5 V 12.5"), null),
        // Line sizes: one stroke, thin to thick.
        ["Size0"] = (null, G("M 4,9.25 H 16 V 10.75 H 4 Z")),
        ["Size1"] = (null, G("M 4,8.5 H 16 V 11.5 H 4 Z")),
        ["Size2"] = (null, G("M 4,7 H 16 V 13 H 4 Z")),
        ["Close"] = (G("M 5,5 L 15,15 M 15,5 L 5,15"), null),
        // The text tool: a serif-less capital T with its baseline foot.
        ["Text"] = (G("M 4.5,4.5 H 15.5 M 4.5,4.5 V 6.5 M 15.5,4.5 V 6.5 M 10,4.5 V 16 M 7.5,16 H 12.5"), null),
        // Line-up of a text's words.
        ["AlignLeft"] = (G("M 3.5,5 H 16.5 M 3.5,8.3 H 11.5 M 3.5,11.6 H 16.5 M 3.5,15 H 11.5"), null),
        ["AlignCenter"] = (G("M 3.5,5 H 16.5 M 6,8.3 H 14 M 3.5,11.6 H 16.5 M 6,15 H 14"), null),
        ["AlignRight"] = (G("M 3.5,5 H 16.5 M 8.5,8.3 H 16.5 M 3.5,11.6 H 16.5 M 8.5,15 H 16.5"), null),
        // Fold the bar down to the tool in use, and open it again.
        ["Collapse"] = (G("M 12.5,5 L 7.5,10 L 12.5,15"), null),
        ["Expand"] = (G("M 7.5,5 L 12.5,10 L 7.5,15"), null),
        // Settings: a slider panel (three lines with knobs), not a cog.
        ["Settings"] = (G("M 3.5,5.5 H 16.5 M 3.5,10 H 16.5 M 3.5,14.5 H 16.5"), Dots(2.1, (7, 5.5), (13, 10), (9, 14.5))),
        // Caption places: the frame is the outline (drawn orange, like a frame), the caption the solid bar.
        [nameof(TextPlace.Bottom)] = (G("M 4,3 H 16 V 11.5 H 4 Z"), G("M 4,13.5 H 16 V 17 H 4 Z")),
        [nameof(TextPlace.Top)] = (G("M 4,8.5 H 16 V 17 H 4 Z"), G("M 4,3 H 16 V 6.5 H 4 Z")),
        [nameof(TextPlace.Outside)] = (G("M 2.5,5 H 11 V 15 H 2.5 Z"), G("M 12.8,5 H 17.5 V 8.5 H 12.8 Z")),
        [nameof(TextPlace.Inside)] = (G("M 3,3 H 17 V 17 H 3 Z"), G("M 6,8.25 H 14 V 11.75 H 6 Z")),
        // The screen's middle: a monitor (no frame, so not orange) with the bar in it.
        [nameof(TextPlace.Center)] = (G("M 2.5,3.5 H 17.5 V 13.5 H 2.5 Z M 10,13.5 V 16.5 M 7,16.5 H 13"), G("M 6.5,7 H 13.5 V 10 H 6.5 Z")),
    };

    public static IEnumerable<string> Names => All.Keys;

    public static (Geometry? Outline, Geometry? Solid) Get(string name) => All.TryGetValue(name, out var icon) ? icon : (null, null);

    private static Geometry G(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }

    private static Geometry Circle(double x, double y, double r)
    {
        var g = new EllipseGeometry(new Point(x, y), r, r);
        g.Freeze();
        return g;
    }

    private static Geometry Dots(params (double X, double Y)[] at) => Dots(1.4, at);

    private static Geometry Dots(double radius, params (double X, double Y)[] at)
    {
        var group = new GeometryGroup();
        foreach (var (x, y) in at) group.Children.Add(new EllipseGeometry(new Point(x, y), radius, radius));
        group.Freeze();
        return group;
    }
}

/// <summary>One of <see cref="InkIcons"/>, in the color of the text around it (a button's Foreground).</summary>
public sealed class InkGlyph : FrameworkElement
{
    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(InkGlyph),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string), typeof(InkGlyph),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>The outline's own color, when it differs from the solid part (a caption place's orange frame). Null: Foreground.</summary>
    public static readonly DependencyProperty OutlineBrushProperty = DependencyProperty.Register(nameof(OutlineBrush), typeof(Brush), typeof(InkGlyph),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>The solid part's own color (the highlighter's band in the color in use). Null: Foreground.</summary>
    public static readonly DependencyProperty SolidBrushProperty = DependencyProperty.Register(nameof(SolidBrush), typeof(Brush), typeof(InkGlyph),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? SolidBrush
    {
        get => (Brush?)GetValue(SolidBrushProperty);
        set => SetValue(SolidBrushProperty, value);
    }

    public Brush? OutlineBrush
    {
        get => (Brush?)GetValue(OutlineBrushProperty);
        set => SetValue(OutlineBrushProperty, value);
    }

    public InkGlyph()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    protected override Size MeasureOverride(Size available) => new(InkIcons.Size, InkIcons.Size);

    protected override void OnRender(DrawingContext dc)
    {
        var (outline, solid) = InkIcons.Get(Icon);
        if (outline != null)
            dc.DrawGeometry(null, new Pen(OutlineBrush ?? Foreground, InkIcons.Line) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, outline);
        if (solid != null) dc.DrawGeometry(SolidBrush ?? Foreground, null, solid);
    }
}
