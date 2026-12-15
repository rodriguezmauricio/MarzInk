using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A frame in Draw on screen: an orange line (or one in the color picked for it) around the thing meant, a number, and a caption while
/// there are words (or they're being typed). Nothing is drawn over the marked area, and presses inside it go to the
/// pen layer. Only the line, the badge, the caption, the cross and the corner handles take the mouse.
/// </summary>
internal sealed class InkFrame : InkNote
{
    private static readonly Pen OrangeLine = Frozen(new Pen(Orange, Frames.LineWidth));
    private static readonly Pen LineHalo = Frozen(new Pen(Solid(0x73, 0, 0, 0), 2 * LineOffset));
    private static readonly Pen OrangeRim = Frozen(new Pen(Orange, 2));
    private Pen Line = OrangeLine, CaptionRim = OrangeRim; // in the frame's color (see SetTextColor)
    private static readonly Pen Grip = Frozen(new Pen(Brushes.Transparent, 14)); // wide enough to take hold of

    /// <summary>From the marked area to the middle of the orange line.</summary>
    private const double LineOffset = Frames.Outline - Frames.LineWidth / 2;

    private static readonly FrameCorner[] Corners = { FrameCorner.TopLeft, FrameCorner.TopRight, FrameCorner.BottomLeft, FrameCorner.BottomRight };

    private readonly BalloonPoint anchor;
    private readonly FrameworkElement cross;
    private readonly FrameworkElement[] handles;
    private FormattedText? layout;
    private Point badge;
    private BalloonRect grabbedArea;
    private BalloonRect? grabbedCaption;
    private bool grabCaption;
    private FrameCorner? resizing;
    private TextPlace place = TextPlace.Bottom;

    public InkFrame(BalloonPoint anchor, Func<Size> screen, double pixelsPerDip) : base(screen, pixelsPerDip)
    {
        this.anchor = anchor;
        var size = screen();
        Area = Frames.FromDrag(anchor, anchor, size.Width, size.Height);
        cross = Cross("Remove this frame and its caption");
        handles = Corners.Select(Handle).ToArray();
        foreach (var h in handles) Children.Add(h);
        Children.Add(cross);
        Reposition();
        ShowChrome();
    }

    /// <summary>The marked area.</summary>
    public BalloonRect Area { get; private set; }

    /// <summary>Where the caption is, or null while there are no words and none are being typed.</summary>
    public BalloonRect? Caption { get; private set; }

    public CaptionSide? Side { get; private set; }

    /// <summary>The free caption's position relative to the frame's top left.</summary>
    public Vector? CaptionOffset { get; private set; }

    /// <summary>Where the caption is asked to go. Setting it moves the caption at once.</summary>
    public TextPlace Place
    {
        get => place;
        set
        {
            if (place == value && CaptionOffset == null) return;
            place = value;
            CaptionOffset = null;
            Reposition();
        }
    }

    /// <summary>Only a drag too small to mean anything: a frame without words stays, as a plain frame.</summary>
    public override bool IsNothing => !Frames.IsBigEnough(Area);

    internal Point CrossCenter { get; private set; }

    internal Point BadgeCenter => badge;

    public override void PlaceAt(BalloonPoint pointer)
    {
        var size = screen();
        Area = Frames.FromDrag(anchor, pointer, size.Width, size.Height);
        Reposition();
    }

    public void MoveTo(double x, double y)
    {
        var size = screen();
        Area = Frames.Move(Area, x, y, size.Width, size.Height);
        Reposition();
    }

    public void ResizeCorner(FrameCorner corner, BalloonPoint to)
    {
        var size = screen();
        Area = Frames.Resize(Area, corner, to, size.Width, size.Height);
        Reposition();
    }

    public void SetCaptionOffset(double dx, double dy)
    {
        CaptionOffset = new Vector(dx, dy);
        Reposition();
    }

    protected override void TextChanged() => Reposition();

    protected override void ToneChanged()
    {
        Line = Tone == 0 ? OrangeLine : Frozen(new Pen(AccentBrush, Frames.LineWidth));
        CaptionRim = Tone == 0 ? OrangeRim : Frozen(new Pen(AccentBrush, 2));
    }

    // ---------- Drawing ----------

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(null, Grip, LineRect(Area));
        Paint(dc, withText: editor == null);
    }

    /// <summary>The frame as seen: line, caption, number and words. An empty caption box only helps typing, so a copy leaves it out.</summary>
    public override void Draw(DrawingContext dc) => Paint(dc, withText: true, copy: true);

    private void Paint(DrawingContext dc, bool withText, bool copy = false)
    {
        var line = LineRect(Area);
        dc.DrawRectangle(null, LineHalo, line);
        dc.DrawRectangle(null, Line, line);
        if (Caption is { } c && !(copy && IsEmpty))
        {
            if (Side == CaptionSide.Free && Frames.Leader(Area, c) is { } leader)
            {
                var start = new Point(leader.Start.X, leader.Start.Y);
                var end = new Point(leader.End.X, leader.End.Y);
                dc.DrawLine(LineHalo, start, end);
                dc.DrawLine(CaptionRim, start, end);
                dc.DrawEllipse(Line.Brush, null, start, 2.5, 2.5);
            }
            dc.DrawRoundedRectangle(BoxBrush, CaptionRim, new Rect(c.X, c.Y, c.Width, c.Height), 4, 4);
            if (withText && Text.Length > 0) dc.DrawText(layout!, TextOrigin(c));
        }
        if (!IsNothing) DrawBadge(dc, badge);
    }

    private static Rect LineRect(BalloonRect area) =>
        new(area.X - LineOffset, area.Y - LineOffset, area.Width + 2 * LineOffset, area.Height + 2 * LineOffset);

    private Point TextOrigin(BalloonRect caption) => new(caption.X + Frames.PadX, caption.Y + (caption.Height - layout!.Height) / 2);

    protected override void Reposition()
    {
        var size = screen();
        if (Text.Length > 0 || editor != null)
        {
            var (caption, side) = Frames.Place(Area, size.Width, size.Height,
                width => Frames.CaptionHeight(Format(Text, width - 2 * Frames.PadX).Height), place);
            if (CaptionOffset is { } offset)
            {
                caption = Frames.Free(Area, offset.X, offset.Y, caption.Width, caption.Height, size.Width, size.Height);
                side = CaptionSide.Free;
            }
            Caption = caption;
            Side = side;
            layout = Format(Text, caption.Width - 2 * Frames.PadX);
            if (editor != null)
            {
                // A text box keeps 2 units free at each side, so this breaks the lines where the drawing does.
                editor.Width = caption.Width - 2 * Frames.PadX + 4;
                SetLeft(editor, TextOrigin(caption).X - 2);
                SetTop(editor, TextOrigin(caption).Y);
            }
        }
        else
        {
            Caption = null;
            Side = null;
            layout = null;
        }
        var marks = Frames.Marks(Area, Side, size.Width, size.Height);
        badge = new Point(marks.Badge.X, marks.Badge.Y);
        CrossCenter = new Point(marks.Cross.X, marks.Cross.Y);
        CenterOn(cross, CrossCenter.X, CrossCenter.Y);
        var line = LineRect(Area);
        var at = new[] { line.TopLeft, line.TopRight, line.BottomLeft, line.BottomRight }; // the order of Corners
        for (int i = 0; i < handles.Length; i++) CenterOn(handles[i], at[i].X, at[i].Y);
        InvalidateVisual();
        RaiseMoved();
    }

    internal override BalloonRect? WordsBox => Caption;

    /// <summary>A caption above the frame keeps its strip above too, off the frame.</summary>
    internal override bool StripPrefersAbove => Side == CaptionSide.Above;

    // ---------- Cross, corner handles and dragging ----------

    /// <summary>Invisible, they still take the mouse.</summary>
    protected override void ShowChrome()
    {
        cross.Opacity = ChromeWanted ? 1 : 0;
        foreach (var h in handles) h.Opacity = cross.Opacity;
    }

    private FrameworkElement Handle(FrameCorner corner)
    {
        var square = new Rectangle
        {
            Width = 13, Height = 13, Fill = Cream, Stroke = Orange, StrokeThickness = 2, ToolTip = "Drag to resize",
            Cursor = corner is FrameCorner.TopLeft or FrameCorner.BottomRight ? Cursors.SizeNWSE : Cursors.SizeNESW,
        };
        square.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            resizing = corner;
            Grab(e, clickEdits: false);
        };
        return square;
    }

    /// <summary>A press on the caption moves it. The line and badge take the whole frame.</summary>
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        SelectDragTarget(e.GetPosition(this));
        base.OnMouseLeftButtonDown(e);
    }

    private void SelectDragTarget(Point at)
    {
        resizing = null;
        grabCaption = Caption is { } c && new Rect(c.X, c.Y, c.Width, c.Height).Contains(at);
    }

    protected override void Grabbed()
    {
        grabbedArea = Area;
        grabbedCaption = resizing == null && grabCaption ? Caption : null;
    }

    protected override void DraggedBy(Vector by)
    {
        if (grabbedCaption is { } caption)
        {
            var bounds = screen();
            var moved = Frames.Free(grabbedArea, caption.X - grabbedArea.X + by.X, caption.Y - grabbedArea.Y + by.Y,
                caption.Width, caption.Height, bounds.Width, bounds.Height);
            SetCaptionOffset(moved.X - grabbedArea.X, moved.Y - grabbedArea.Y);
            return;
        }
        if (resizing is not { } corner)
        {
            MoveTo(grabbedArea.X + by.X, grabbedArea.Y + by.Y);
            return;
        }
        var from = Frames.Corner(grabbedArea, corner);
        var size = screen();
        // From the area as it was grabbed, so a corner pushed to the smallest size follows the pointer back out.
        Area = Frames.Resize(grabbedArea, corner, new BalloonPoint(from.X + by.X, from.Y + by.Y), size.Width, size.Height);
        Reposition();
    }
}
