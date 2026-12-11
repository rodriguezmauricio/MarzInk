using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A sticky note in Draw on screen: a square paper card (the color of the pen color it was made with) with a folded
/// corner and a soft shadow, words typed in dark ink, the shared number badge and a cross. It grows with its words,
/// moves by dragging, and a click on it types in it again.
/// </summary>
internal sealed class InkSticky : InkNote
{
    private static readonly Brush Ink = Solid(0xFF, 0x2B, 0x2A, 0x26);
    private static readonly Brush Shadow = Solid(0x33, 0, 0, 0), Soft = Solid(0x14, 0, 0, 0);

    private readonly FrameworkElement cross;
    private readonly Brush paper, flap;
    private readonly Pen edge;
    private FormattedText layout;
    private BalloonRect grabbedBody;

    public InkSticky(int color, Func<Size> screen, double pixelsPerDip) : base(screen, pixelsPerDip)
    {
        Paper = color;
        PaperColor = Stickies.Paper(color);
        var (r, g, b) = InkText.Parse(PaperColor);
        var top = InkText.Parse(InkText.Mix(PaperColor, "#FFFFFF", 0.22));
        var flapColor = InkText.Parse(InkText.Mix(PaperColor, "#000000", 0.2));
        paper = Frozen(new LinearGradientBrush(Color.FromRgb(top.R, top.G, top.B), Color.FromRgb(r, g, b), 90));
        flap = Frozen(new LinearGradientBrush(Color.FromRgb(flapColor.R, flapColor.G, flapColor.B), Color.FromRgb(r, g, b), 45));
        edge = Frozen(new Pen(Solid(0x3A, 0, 0, 0), 1));
        layout = Format("", Stickies.TextWidth(Stickies.MinSide));
        cross = Cross("Remove this note");
        Children.Add(cross);
        var (w, h) = CardSize();
        var size = screen();
        Body = Stickies.Place(new BalloonPoint(0, 0), w, h, size.Width, size.Height);
        Reposition();
        ShowChrome();
    }

    /// <summary>The paper's color index (the pen color it was made with).</summary>
    public int Paper { get; }

    /// <summary>The paper's color as "#RRGGBB".</summary>
    public string PaperColor { get; }

    public BalloonRect Body { get; private set; }

    /// <summary>A note without words is nothing.</summary>
    public override bool IsNothing => IsEmpty;

    public override bool TakesTextColor => false;

    protected override double FontSize => Stickies.FontSize;

    protected override Brush DefaultTextBrush => Ink;

    internal Point CrossCenter => new(Body.Right - 3, Body.Y + 3);

    internal Point BadgeCenter => new(Body.X + 3, Body.Y + 3);

    /// <summary>A new card, centered on the pointer while the button is still down.</summary>
    public override void PlaceAt(BalloonPoint pointer)
    {
        var (w, h) = CardSize();
        var size = screen();
        Body = Stickies.Place(pointer, w, h, size.Width, size.Height);
        Reposition();
    }

    public void MoveBody(double x, double y)
    {
        var size = screen();
        Body = Balloons.Clamp(Body with { X = x, Y = y }, size.Width, size.Height);
        Reposition();
    }

    private (double Width, double Height) CardSize() => Stickies.Size(width => Format(Text, width).Height);

    protected override void TextChanged()
    {
        var (w, h) = CardSize();
        var size = screen();
        Body = Stickies.Resize(Body, w, h, size.Width, size.Height);
        Reposition();
    }

    // ---------- Drawing ----------

    protected override void OnRender(DrawingContext dc) => Paint(dc, withText: editor == null);

    /// <summary>The note as seen: shadow, paper, folded corner, number and words.</summary>
    public override void Draw(DrawingContext dc) => Paint(dc, withText: true);

    private void Paint(DrawingContext dc, bool withText)
    {
        var (x, y, right, bottom) = (Body.X, Body.Y, Body.Right, Body.Bottom);
        double fold = Stickies.Fold;
        dc.DrawRoundedRectangle(Soft, null, new Rect(x - 3, y, Body.Width + 6, Body.Height + 8), 6, 6);
        dc.DrawRoundedRectangle(Shadow, null, new Rect(x + 1, y + 4, Body.Width - 1, Body.Height), 3, 3);

        var card = new StreamGeometry();
        using (var c = card.Open())
        {
            c.BeginFigure(new Point(x, y), isFilled: true, isClosed: true);
            c.LineTo(new Point(right, y), true, false);
            c.LineTo(new Point(right, bottom - fold), true, false);
            c.LineTo(new Point(right - fold, bottom), true, false);
            c.LineTo(new Point(x, bottom), true, false);
        }
        card.Freeze();
        dc.DrawGeometry(paper, edge, card);

        var turned = new StreamGeometry();
        using (var c = turned.Open())
        {
            c.BeginFigure(new Point(right - fold, bottom), isFilled: true, isClosed: true);
            c.LineTo(new Point(right, bottom - fold), true, false);
            c.LineTo(new Point(right - fold, bottom - fold), true, false);
        }
        turned.Freeze();
        dc.DrawGeometry(flap, edge, turned);

        DrawBadge(dc, BadgeCenter);
        if (withText && Text.Length > 0) dc.DrawText(layout, TextOrigin);
    }

    private Point TextOrigin => new(Body.X + Stickies.PadX, Body.Y + Stickies.PadTop);

    protected override void Reposition()
    {
        layout = Format(Text, Stickies.TextWidth(Body.Width));
        if (editor != null)
        {
            // A text box keeps 2 units free at each side, so this breaks the lines where the drawing does.
            editor.Width = Stickies.TextWidth(Body.Width) + 4;
            SetLeft(editor, TextOrigin.X - 2);
            SetTop(editor, TextOrigin.Y);
        }
        CenterOn(cross, CrossCenter.X, CrossCenter.Y);
        InvalidateVisual();
        RaiseMoved();
    }

    /// <summary>Invisible, it still takes the mouse.</summary>
    protected override void ShowChrome() => cross.Opacity = ChromeWanted ? 1 : 0;

    protected override void Grabbed() => grabbedBody = Body;

    protected override void DraggedBy(Vector by) => MoveBody(grabbedBody.X + by.X, grabbedBody.Y + by.Y);
}
