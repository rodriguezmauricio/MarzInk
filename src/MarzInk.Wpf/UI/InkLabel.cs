using System.Windows;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A text in Draw on screen (the text tool): a click types words on a back that grows with them, a drag makes a box of
/// that size with the same see-through back. Back and edge are white (the usual) or black (the strip's
/// last button); the words take the pen's hue, made to read on that back. Either can be a title or plain text, bold, italic,
/// underlined, lined up left, center or right (the small strip by it while typing, or Ctrl+B, I, U). Its words take
/// the pen's color (Shift+1 to 5 while typing). It takes no number and moves by dragging; a click types in it again.
/// </summary>
internal sealed class InkLabel : InkNote
{
    private static readonly Brush Catch = Solid(0x01, 0, 0, 0);
    private static readonly Pen DarkRim = Frozen(new Pen(Solid(0x33, 0xD2, 0xDC, 0xEB), 1));
    private static readonly Pen LightRim = Frozen(new Pen(Solid(0x40, 0, 0, 0), 1));
    private static readonly Brush DarkBack = BackBrush(InkText.Graphite), LightBack = BackBrush(TextLabels.Paper);
    // Plain words sit on any app: an edge around the letters in the back's color keeps them readable on busy screens.
    private static readonly Pen DarkHalo = EdgePen(InkText.Graphite, 0xB0), LightHalo = EdgePen(TextLabels.Paper, 0xD8);

    private static Brush BackBrush(string hex)
    {
        var (r, g, b) = InkText.Parse(hex);
        return Solid(TextLabels.BoxAlpha, r, g, b);
    }

    private static Pen EdgePen(string hex, byte alpha)
    {
        var (r, g, b) = InkText.Parse(hex);
        return Frozen(new Pen(Solid(alpha, r, g, b), 3.2) { LineJoin = PenLineJoin.Round });
    }

    private readonly FrameworkElement cross;
    private readonly BalloonPoint anchor;
    private FormattedText layout;
    private Brush words = Brushes.White;
    private Brush inkBack = LightBack; // the box in the pen color, for TextLook.Ink
    private Pen inkHalo = LightHalo;
    private double draggedHeight;
    private bool hugs; // a click's box: as wide as the words, not a dragged width
    private BalloonRect grabbedArea;

    public InkLabel(BalloonPoint anchor, int color, Func<Size> screen, double pixelsPerDip) : base(screen, pixelsPerDip)
    {
        this.anchor = anchor;
        Area = new BalloonRect(anchor.X, anchor.Y, 0, 0);
        cross = Cross("Remove this text");
        Children.Add(cross);
        layout = Format("", 0);
        SetInk(color); // lays the words out and puts the cross in place
        ShowChrome();
    }

    /// <summary>The words' corner and, for a box, its size (for plain words: where they are, as laid out).</summary>
    public BalloonRect Area { get; private set; }

    /// <summary>A back behind the words: always for a new text (a click's back hugs the words); false only for plain words from older copies.</summary>
    public bool Boxed { get; private set; }

    public TextLook Look { get; private set; }

    /// <summary>The pen color index the words are in.</summary>
    public int Color { get; private set; }

    public override bool IsNothing => IsEmpty;
    public override bool Numbered => false;
    public override bool TakesTextColor => false;
    protected override double FontSize => TextLabels.FontSize(Look);
    protected override FontWeight Weight => Look.Bold || Look.Title ? FontWeights.SemiBold : FontWeights.Normal;
    protected override FontStyle Slant => Look.Italic ? FontStyles.Italic : FontStyles.Normal;
    protected override bool Underlined => Look.Underline;
    protected override TextAlignment Alignment => Look.Align switch
    {
        TextAlign.Center => TextAlignment.Center,
        TextAlign.Right => TextAlignment.Right,
        _ => TextAlignment.Left,
    };
    protected override Brush DefaultTextBrush => words;

    internal Point CrossCenter => new(Area.Right + 2, Area.Y - 2);

    /// <summary>The words take pen color <paramref name="color"/> (made readable on the box, as it is for balloons).</summary>
    public void SetInk(int color)
    {
        Color = ScreenInk.ClampColor(color);
        var (r, g, b) = InkText.Parse(TextLabels.Words(ScreenInk.Colors[Color], Look));
        words = Solid(0xFF, r, g, b);
        var ground = TextLabels.Ground(Look with { Ink = true }, ScreenInk.Colors[Color]);
        inkBack = BackBrush(ground);
        inkHalo = EdgePen(ground, 0xD8);
        LookChanged(); // lays the words out again in the new brush
    }

    public void SetLook(TextLook look)
    {
        bool recolor = look.Dark != Look.Dark || look.Ink != Look.Ink;
        Look = look;
        if (recolor) SetInk(Color); // the words' shade reads on the new back
        else LookChanged();
    }

    /// <summary>The press went down at the anchor and is now at <paramref name="pointer"/>: a box when dragged far enough.</summary>
    public override void PlaceAt(BalloonPoint pointer)
    {
        var size = screen();
        // His ask (7 Dec 2026): a click gets a back too, one that grows with the words; a drag sets the box's size.
        hugs = !TextLabels.IsBox(anchor, pointer);
        if (!Boxed)
        {
            Boxed = true;
            SetInk(Color); // readable on the back
        }
        if (hugs)
        {
            draggedHeight = 0;
            Area = new BalloonRect(anchor.X, anchor.Y, 0, 0);
        }
        else
        {
            var area = TextLabels.Box(anchor, pointer, size.Width, size.Height);
            draggedHeight = area.Height;
            Area = area;
        }
        TextChanged();
    }

    /// <summary>For the history: put back as it was.</summary>
    public void Restore(bool boxed, double width, double height)
    {
        Boxed = boxed;
        hugs = false;
        draggedHeight = boxed ? height : 0;
        Area = Area with { Width = boxed ? width : 0, Height = draggedHeight };
        SetInk(Color);
    }

    public void MoveTo(double x, double y)
    {
        var size = screen();
        Area = Balloons.Clamp(Area with { X = x, Y = y }, size.Width, size.Height);
        Reposition();
    }

    private double WrapWidth => Boxed && !hugs ? Area.Width - 2 * TextLabels.Pad : TextLabels.WrapWidth(Area.X, screen().Width);

    protected override void TextChanged()
    {
        if (Boxed && hugs)
        {
            // The back hugs the words: as wide as the longest line (at least a few letters), wrapping at the screen's edge.
            double w = Math.Min(Math.Max(Format(Text, 0).WidthIncludingTrailingWhitespace, FontSize * 3), WrapWidth);
            layout = Format(Text, w);
            Area = Area with { Width = w + 2 * TextLabels.Pad, Height = TextLabels.BoxHeight(0, layout.Height) };
        }
        else if (Boxed)
        {
            layout = Format(Text, WrapWidth);
            Area = Area with { Height = TextLabels.BoxHeight(draggedHeight, layout.Height) };
        }
        else
        {
            // Plain words are as wide as their longest line, so the cross and the drag area hug them, and a centered
            // or right line-up is within that width.
            double w = Math.Min(Math.Max(Format(Text, 0).WidthIncludingTrailingWhitespace, FontSize), WrapWidth);
            layout = Format(Text, w);
            Area = Area with { Width = w, Height = layout.Height };
        }
        Reposition();
    }

    // ---------- Drawing ----------

    protected override void OnRender(DrawingContext dc) => Paint(dc, withText: editor == null, editing: editor != null);

    public override void Draw(DrawingContext dc) => Paint(dc, withText: true, editing: false);

    private void Paint(DrawingContext dc, bool withText, bool editing)
    {
        var area = new Rect(Area.X, Area.Y, Math.Max(1, Area.Width), Math.Max(1, Area.Height));
        if (Boxed) dc.DrawRoundedRectangle(Look.Ink ? inkBack : Look.Dark ? DarkBack : LightBack, Look.Dark ? DarkRim : LightRim, area, 10, 10);
        else dc.DrawRectangle(Catch, null, editing ? Rect.Inflate(area, 6, 4) : area); // takes the mouse, all but invisible
        if (!withText || Text.Length == 0) return;
        var origin = TextOrigin;
        if (!Boxed) dc.DrawGeometry(null, Look.Ink ? inkHalo : Look.Dark ? DarkHalo : LightHalo, layout.BuildGeometry(origin));
        dc.DrawText(layout, origin);
    }

    private Point TextOrigin => Boxed ? new(Area.X + TextLabels.Pad, Area.Y + TextLabels.Pad) : new(Area.X, Area.Y);

    protected override void Reposition()
    {
        if (editor != null)
        {
            editor.Width = WrapWidth + 4;
            SetLeft(editor, TextOrigin.X - 2);
            SetTop(editor, TextOrigin.Y);
        }
        CenterOn(cross, CrossCenter.X, CrossCenter.Y);
        InvalidateVisual();
        RaiseMoved();
    }

    internal override BalloonRect? WordsBox => Area;

    protected override void ShowChrome() => cross.Opacity = ChromeWanted ? 1 : 0;

    protected override void Grabbed() => grabbedArea = Area;

    protected override void DraggedBy(Vector by) => MoveTo(grabbedArea.X + by.X, grabbedArea.Y + by.Y);
}
