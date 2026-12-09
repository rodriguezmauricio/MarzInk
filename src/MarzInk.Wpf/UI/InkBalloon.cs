using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>One speech balloon in Draw on screen: a body with words and a number, and a pointer to its tip.</summary>
internal sealed class InkBalloon : InkNote
{
    private static readonly Pen OrangeRim = Frozen(new Pen(Orange, 2));
    private Pen Rim = OrangeRim; // in the balloon's color (see SetTextColor)

    private readonly FrameworkElement cross, handle;
    private FormattedText layout;
    private BalloonRect grabbedBody;
    private BalloonPoint grabbedTip;
    private bool draggingTip;

    public InkBalloon(BalloonPoint tip, Func<Size> screen, double pixelsPerDip) : base(screen, pixelsPerDip)
    {
        var size = screen();
        Tip = Balloons.Clamp(tip, size.Width, size.Height);
        layout = Format("", Balloons.MaxTextWidth);
        cross = Cross("Remove this balloon");
        handle = Handle();
        Children.Add(handle);
        Children.Add(cross);
        PlaceAt(Tip);
        ShowChrome();
    }

    public BalloonPoint Tip { get; private set; }
    public BalloonRect Body { get; private set; }

    /// <summary>The tail's line as drawn (path bubble), from the tip to the body's middle; null: a straight pointer.</summary>
    private List<BalloonPoint>? drawnPath;

    /// <summary>
    /// A path bubble's tail as it runs now, from the tip to the body's middle: the drawn line bent to follow the tip and
    /// the body wherever they were dragged. Null for a plain balloon.
    /// </summary>
    public List<BalloonPoint>? Path => drawnPath == null ? null
        : Paths.Warp(drawnPath, Tip, new BalloonPoint(Body.X + Body.Width / 2, Body.Y + Body.Height / 2));

    /// <summary>Makes the tail follow <paramref name="path"/> (from the tip to where the body goes), or straight again with null.</summary>
    public void SetPath(IReadOnlyList<BalloonPoint>? path)
    {
        drawnPath = path is { Count: >= 2 } ? path.ToList() : null;
        Reposition();
    }

    /// <summary>A balloon without words is nothing.</summary>
    public override bool IsNothing => IsEmpty;

    /// <summary>Where the cross sits: on the body's top right corner.</summary>
    internal Point CrossCenter => new(Body.Right - 3, Body.Y + 3);

    /// <summary>A new balloon's body, for the pointer now at <paramref name="release"/> (the tip is where it was pressed).</summary>
    public override void PlaceAt(BalloonPoint release)
    {
        var (w, h) = BodySize();
        var size = screen();
        Body = Balloons.Place(Tip, release, w, h, size.Width, size.Height);
        Reposition();
    }

    public void MoveBody(double x, double y)
    {
        var size = screen();
        Body = Balloons.Clamp(Body with { X = x, Y = y }, size.Width, size.Height);
        Reposition();
    }

    public void MoveTip(BalloonPoint tip)
    {
        var size = screen();
        Tip = Balloons.Clamp(tip, size.Width, size.Height);
        Reposition();
    }

    protected override void ToneChanged() => Rim = Tone == 0 ? OrangeRim : Frozen(new Pen(AccentBrush, 2));

    protected override void TextChanged()
    {
        layout = Format(Text, Balloons.MaxTextWidth);
        var (w, h) = BodySize();
        var size = screen();
        Body = Balloons.Resize(Body, w, h, Tip, size.Width, size.Height);
        Reposition();
    }

    // ---------- Drawing ----------

    protected override void OnRender(DrawingContext dc) => Paint(dc, withText: editor == null);

    /// <summary>The balloon as seen: pointer, body, number and words.</summary>
    public override void Draw(DrawingContext dc) => Paint(dc, withText: true);

    private void Paint(DrawingContext dc, bool withText)
    {
        var body = new Rect(Body.X, Body.Y, Body.Width, Body.Height);
        var pointer = Path is { } path ? PathTail(path) : Balloons.Tail(Body, Tip) is { } tail ? Triangle(tail) : null;
        dc.DrawRoundedRectangle(null, Halo, body, Balloons.CornerRadius, Balloons.CornerRadius);
        if (pointer != null) dc.DrawGeometry(null, Halo, pointer);
        dc.DrawRoundedRectangle(BoxBrush, Rim, body, Balloons.CornerRadius, Balloons.CornerRadius);
        if (pointer != null) dc.DrawGeometry(AccentBrush, null, pointer);

        DrawBadge(dc, new Point(Body.X + 3, Body.Y + 3));

        if (withText && Text.Length > 0) dc.DrawText(layout, TextOrigin);
    }

    /// <summary>A tail along the drawn line: thin at the tip, as wide as a plain pointer where it meets the body.</summary>
    private Geometry? PathTail(List<BalloonPoint> path)
    {
        var outside = Paths.UntilInside(path, Body);
        if (outside.Count < 2) return null;
        // A few units on into the body, so the tail covers the body's edge where they meet, like the plain pointer.
        var a = outside[^2];
        var b = outside[^1];
        double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy);
        if (l > 0) outside.Add(new BalloonPoint(b.X + dx / l * 4, b.Y + dy / l * 4));
        var ribbon = Paths.Ribbon(Paths.Simplify(outside, 0.8), 1.5, Balloons.TailHalfWidth);
        return ribbon.Count < 3 ? null : PathArrowStroke.Smooth(ribbon, closed: true);
    }

    private Point TextOrigin => new(Body.X + Balloons.PadX, Body.Y + (Body.Height - layout.Height) / 2);

    private static Geometry Triangle(BalloonTail tail)
    {
        static Point P(BalloonPoint p) => new(p.X, p.Y);
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(P(tail.A), isFilled: true, isClosed: true);
            c.LineTo(P(tail.Tip), true, false);
            c.LineTo(P(tail.B), true, false);
        }
        g.Freeze();
        return g;
    }

    /// <summary>
    /// As wide as the longest line as typed, up to the widest: a wrapping balloon then stays at the widest instead of
    /// changing width each time a word moves to the next line.
    /// </summary>
    private (double Width, double Height) BodySize() =>
        Balloons.BodySize(Format(Text, maxWidth: 0).WidthIncludingTrailingWhitespace, layout.Height);

    protected override void Reposition()
    {
        if (editor != null)
        {
            // A text box keeps 2 units free at each side. Never wider than the wrap width, so it breaks where the drawing does.
            editor.Width = Math.Min(Body.Width - 2 * Balloons.PadX + 6, Balloons.MaxTextWidth) + 4;
            SetLeft(editor, TextOrigin.X - 2);
            SetTop(editor, TextOrigin.Y);
        }
        CenterOn(cross, CrossCenter.X, CrossCenter.Y);
        CenterOn(handle, Tip.X, Tip.Y);
        InvalidateVisual();
        RaiseMoved();
    }

    internal override BalloonRect? WordsBox => Body;

    /// <summary>A balloon pointing down keeps its strip above, off the pointer.</summary>
    internal override bool StripPrefersAbove => Tip.Y > Body.Bottom;

    // ---------- Cross, tip handle and dragging ----------

    /// <summary>Invisible, they still take the mouse.</summary>
    protected override void ShowChrome() => cross.Opacity = handle.Opacity = ChromeWanted ? 1 : 0;

    private FrameworkElement Handle()
    {
        var dot = new Ellipse
        {
            Width = 18, Height = 18, Fill = Solid(0x59, 0xF5, 0xEF, 0xE1), Stroke = Orange, StrokeThickness = 2,
            Cursor = Cursors.Hand, ToolTip = "Drag to point somewhere else",
        };
        dot.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            draggingTip = true;
            Grab(e, clickEdits: false);
        };
        return dot;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        draggingTip = false;
        base.OnMouseLeftButtonDown(e);
    }

    protected override void Grabbed()
    {
        grabbedBody = Body;
        grabbedTip = Tip;
    }

    protected override void DraggedBy(Vector by)
    {
        if (draggingTip) MoveTip(new BalloonPoint(grabbedTip.X + by.X, grabbedTip.Y + by.Y));
        else MoveBody(grabbedBody.X + by.X, grabbedBody.Y + by.Y);
    }
}
