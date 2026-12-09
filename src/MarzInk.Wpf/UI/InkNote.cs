using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// What a speech balloon (<see cref="InkBalloon"/>) and a frame (<see cref="InkFrame"/>) share: a number, words typed
/// in a text box, a cross, and moving by dragging. Each sits at the layer's top left and draws in screen coordinates, so
/// only what it draws catches the mouse. <see cref="Draw"/> is what a copy gets; the text box, the cross and the handles
/// are children on top, so a copy never has them.
/// </summary>
internal abstract class InkNote : Canvas
{
    protected static readonly Brush Graphite = Solid(0xFF, 0x19, 0x1B, 0x1D);
    protected static readonly Brush Cream = Solid(0xFF, 0xF5, 0xEF, 0xE1);
    protected static readonly Brush Orange = Solid(0xFF, 0xFF, 0x5B, 0x1F);
    // A dark edge outside the orange one, so it reads on light and busy screens. (A shadow effect would cost drawing time.)
    protected static readonly Pen Halo = Frozen(new Pen(Solid(0x73, 0, 0, 0), 5) { LineJoin = PenLineJoin.Round });

    private const double Slack = 4; // how far a press may wander and still be a click

    protected readonly Func<Size> screen;
    private readonly double pixelsPerDip;
    private readonly FontFamily font;
    protected TextBox? editor;
    private string text = "";
    private Brush? chosenBrush;
    private int number;
    private Point grabbedAt;
    private bool moved, mayClick;

    protected InkNote(Func<Size> screen, double pixelsPerDip)
    {
        this.screen = screen;
        this.pixelsPerDip = pixelsPerDip;
        font = InkFonts.Menu;
        Cursor = Cursors.SizeAll;
        MouseEnter += (_, _) => ShowChrome();
        MouseLeave += (_, _) => ShowChrome();
    }

    /// <summary>It was pressed: any other one being typed in is finished first.</summary>
    public event Action<InkNote>? Pressed;

    /// <summary>Clicked (not dragged): type in it.</summary>
    public event Action<InkNote>? EditRequested;

    public event Action<InkNote>? RemoveRequested;

    /// <summary>Pressed with Alt held: a copy is made and the drag moves the copy (see <see cref="DragFrom"/>).</summary>
    public event Action<InkNote, MouseButtonEventArgs>? DuplicateRequested;

    /// <summary>A copy made with Alt was let go without moving: it would only sit unseen on top of the first, so it goes.</summary>
    public event Action<InkNote>? CopyNotMoved;

    /// <summary>Alt is down (asked of Windows too, as the layer may not have the keyboard).</summary>
    private static bool AltHeld => Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) || (Shell.NativeMethods.GetAsyncKeyState(0x12) & 0x8000) != 0;

    /// <summary>It moved or changed size: what floats by its words (the strip of choices) follows.</summary>
    public event Action<InkNote>? Moved;

    protected void RaiseMoved() => Moved?.Invoke(this);

    /// <summary>Where its words are, for the strip of choices that floats by them; null when there is no such box.</summary>
    internal virtual BalloonRect? WordsBox => null;

    /// <summary>The strip goes above the words rather than under them (where the frame or the pointer is).</summary>
    internal virtual bool StripPrefersAbove => false;

    /// <summary>False for a note whose words have one color of their own (a sticky note's ink).</summary>
    public virtual bool TakesTextColor => true;

    /// <summary>The words' size.</summary>
    protected virtual double FontSize => Balloons.FontSize;

    /// <summary>The words' weight, slant, underline and line-up (only a text changes them).</summary>
    protected virtual FontWeight Weight => FontWeights.Normal;
    protected virtual FontStyle Slant => FontStyles.Normal;
    protected virtual bool Underlined => false;
    protected virtual TextAlignment Alignment => TextAlignment.Left;

    /// <summary>Whether it takes a number (balloons, frames and notes do; a text doesn't).</summary>
    public virtual bool Numbered => true;

    /// <summary>The look changed: the text box and the drawing follow.</summary>
    protected void LookChanged()
    {
        if (editor != null)
        {
            editor.FontSize = FontSize;
            editor.FontWeight = Weight;
            editor.FontStyle = Slant;
            editor.TextDecorations = Underlined ? TextDecorations.Underline : null;
            editor.TextAlignment = Alignment;
        }
        TextChanged();
    }

    /// <summary>
    /// The note's color, by its hex in <see cref="InkText.Tones"/>: cream is the usual look (orange line, graphite box,
    /// cream words); a pen color paints the line and the box in that color, and the words go dark or light to read on
    /// it. (Kept as "text color" in the history, which stores the hex.)
    /// </summary>
    public void SetTextColor(string hex)
    {
        if (!TakesTextColor) return;
        int tone = Math.Max(0, Array.IndexOf(InkText.Tones, hex));
        Tone = tone;
        TextColorHex = InkText.Tones[tone];
        chosenBrush = tone == 0 ? null : Brush(InkText.WordsOn(tone));
        AccentBrush = tone == 0 ? Orange : Brush(InkText.NoteColor(tone));
        BoxBrush = tone == 0 ? Graphite : Brush(InkText.BoxColor(tone));
        if (editor != null) editor.Foreground = editor.CaretBrush = TextBrush;
        ToneChanged();
        TextChanged();
    }

    private static Brush Brush(string hex)
    {
        var (r, g, b) = InkText.Parse(hex);
        return Solid(0xFF, r, g, b);
    }

    /// <summary>Which of <see cref="InkText.Tones"/> it is painted in (0: the usual orange and graphite).</summary>
    public int Tone { get; private set; }

    /// <summary>The line, rim, pointer and number badge.</summary>
    protected Brush AccentBrush { get; private set; } = Orange;

    /// <summary>What the words sit on.</summary>
    protected Brush BoxBrush { get; private set; } = Graphite;

    /// <summary>The color changed: pens made from it are made again.</summary>
    protected virtual void ToneChanged() { }

    /// <summary>The color asked for (a hex of <see cref="InkText.Tones"/>), for the history; null when none was.</summary>
    public string? TextColorHex { get; private set; }

    /// <summary>What the words are drawn in when none was chosen.</summary>
    protected virtual Brush DefaultTextBrush => Cream;

    /// <summary>The words' brush, for what a subclass draws itself.</summary>
    protected Brush TextBrush => chosenBrush ?? DefaultTextBrush;

    public string Text => text;
    public bool IsEmpty => string.IsNullOrWhiteSpace(text);
    public bool IsEditing => editor != null;

    /// <summary>Nothing worth keeping: it goes without leaving an Undo step.</summary>
    public abstract bool IsNothing { get; }

    /// <summary>A drag that is under way, being dragged out with the pen layer's mouse capture.</summary>
    public abstract void PlaceAt(BalloonPoint pointer);

    /// <summary>Draws it as seen, without anything that only helps editing.</summary>
    public abstract void Draw(DrawingContext dc);

    /// <summary>Whether its own mouse drag is under way.</summary>
    protected bool Dragging { get; private set; }

    public int Number
    {
        get => number;
        set
        {
            if (number == value) return;
            number = value;
            InvalidateVisual();
        }
    }

    public void SetText(string value)
    {
        value = value.ReplaceLineEndings("\n");
        if (editor != null && editor.Text.ReplaceLineEndings("\n") != value) editor.Text = value; // comes back here
        if (value == text) return;
        text = value;
        TextChanged();
    }

    /// <summary>The words changed: take the new size.</summary>
    protected abstract void TextChanged();

    /// <summary>Puts the children where everything is now, and redraws.</summary>
    protected abstract void Reposition();

    /// <summary>Shows or hides the cross and the handles.</summary>
    protected abstract void ShowChrome();

    /// <summary>They show only while the pointer is on it or it's being typed in or dragged.</summary>
    protected bool ChromeWanted => IsMouseOver || editor != null || Dragging;

    // ---------- Typing ----------

    /// <summary>Puts a text box over the words. <paramref name="takeKeyboard"/> is false in the self-test.</summary>
    public void BeginEdit(bool takeKeyboard)
    {
        if (editor == null)
        {
            var box = new TextBox
            {
                Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontFamily = font, FontSize = FontSize,
                FontWeight = Weight, FontStyle = Slant, TextDecorations = Underlined ? TextDecorations.Underline : null, TextAlignment = Alignment,
                Foreground = TextBrush, CaretBrush = TextBrush, SelectionBrush = Orange, Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), Padding = new Thickness(0), FocusVisualStyle = null,
            };
            box.TextChanged += (_, _) => SetText(box.Text);
            editor = box;
            Children.Insert(0, box); // under the cross and the handles
            Reposition();
            ShowChrome();
        }
        if (!takeKeyboard) return;
        var target = editor;
        target.CaretIndex = target.Text.Length;
        // After the mouse event that asked for this, so nothing takes the keyboard back.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (editor == target) Keyboard.Focus(target);
        });
    }

    /// <summary>Takes the text box away. The blank lines and spaces after the last word go too.</summary>
    public void EndEdit()
    {
        if (editor is not { } box) return;
        editor = null;
        Children.Remove(box);
        SetText(text.TrimEnd());
        Reposition();
        ShowChrome();
    }

    // ---------- Drawing ----------

    protected FormattedText Format(string value, double maxWidth)
    {
        // A last empty line takes no height by itself; the space gives the caret its room.
        var shown = value.Length == 0 || value.EndsWith('\n') ? value + " " : value;
        var formatted = new FormattedText(shown, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(font, Slant, Weight, FontStretches.Normal), FontSize, TextBrush, pixelsPerDip)
        {
            MaxTextWidth = maxWidth, // 0: no limit
            Trimming = TextTrimming.None, // the default cuts a long unbroken word off at one line instead of wrapping it
            TextAlignment = maxWidth > 0 ? Alignment : TextAlignment.Left,
        };
        if (Underlined) formatted.SetTextDecorations(TextDecorations.Underline);
        return formatted;
    }

    /// <summary>The orange number badge, centered on <paramref name="at"/>.</summary>
    protected void DrawBadge(DrawingContext dc, Point at)
    {
        dc.DrawEllipse(AccentBrush, Halo, at, 11, 11);
        dc.DrawEllipse(AccentBrush, null, at, 11, 11);
        var label = new FormattedText(number.ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 12, Tone == 0 ? Graphite : Brush(InkText.OnColor(InkText.NoteColor(Tone))), pixelsPerDip);
        dc.DrawText(label, new Point(at.X - label.Width / 2, at.Y - label.Height / 2));
    }

    protected FrameworkElement Cross(string tip)
    {
        var button = new Grid { Width = 20, Height = 20, Cursor = Cursors.Hand, ToolTip = tip };
        button.Children.Add(new Ellipse { Fill = Cream, Stroke = Graphite, StrokeThickness = 1.5 });
        button.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 7,7 L 13,13 M 13,7 L 7,13"), Stroke = Graphite, StrokeThickness = 1.8 });
        button.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            RemoveRequested?.Invoke(this);
        };
        return button;
    }

    protected static void CenterOn(FrameworkElement element, double x, double y)
    {
        SetLeft(element, x - element.Width / 2);
        SetTop(element, y - element.Height / 2);
    }

    // ---------- Dragging ----------

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        e.Handled = true;
        if (AltHeld && DuplicateRequested != null)
        {
            DuplicateRequested(this, e);
            return;
        }
        Grab(e, clickEdits: true);
    }

    /// <summary>A copy just made in this one's place takes over the press: the drag moves the copy (a click leaves it on top).</summary>
    internal bool DragFrom(MouseButtonEventArgs e)
    {
        Grab(e, clickEdits: false);
        isFreshCopy = true;
        return Dragging;
    }

    private bool isFreshCopy;

    /// <summary>Starts a drag. <paramref name="clickEdits"/>: letting go without moving asks to type in it (not for a handle).</summary>
    protected void Grab(MouseButtonEventArgs e, bool clickEdits)
    {
        Pressed?.Invoke(this);
        grabbedAt = e.GetPosition(this);
        mayClick = clickEdits;
        moved = false;
        Grabbed();
        Dragging = CaptureMouse();
    }

    /// <summary>Remember where everything was.</summary>
    protected abstract void Grabbed();

    /// <summary>The pointer is now <paramref name="by"/> from where the drag started.</summary>
    protected abstract void DraggedBy(Vector by);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!Dragging || e.LeftButton != MouseButtonState.Pressed) return;
        var by = e.GetPosition(this) - grabbedAt;
        if (!moved && Math.Abs(by.X) < Slack && Math.Abs(by.Y) < Slack) return;
        moved = true;
        DraggedBy(by);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!Dragging) return;
        e.Handled = true;
        bool click = !moved && mayClick, unmovedCopy = !moved && isFreshCopy;
        isFreshCopy = false;
        ReleaseMouseCapture();
        if (click) EditRequested?.Invoke(this);
        if (unmovedCopy) CopyNotMoved?.Invoke(this);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!ReferenceEquals(e.OriginalSource, this)) return; // the text box's own selecting
        Dragging = false;
        isFreshCopy = false;
        ShowChrome();
    }

    protected static Brush Solid(byte a, byte r, byte g, byte b) => Frozen(new SolidColorBrush(Color.FromArgb(a, r, g, b)));

    protected static T Frozen<T>(T value) where T : Freezable
    {
        value.Freeze();
        return value;
    }
}
