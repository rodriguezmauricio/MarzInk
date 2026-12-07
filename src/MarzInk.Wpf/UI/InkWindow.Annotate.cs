using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// Draw on screen's arrow, and the two choices for the words in frames and balloons: where a frame's caption goes
/// (T) and what color the words are (C). Both choices are remembered for next time.
/// </summary>
public partial class InkWindow
{
    private TextPlace textPlace = TextPlace.Bottom;
    private int textTone;
    private ArrowStroke? arrow; // being dragged out with the button still down
    private BalloonPoint arrowStart;

    private readonly InkFormatStrip formatStrip;
    private TextLook textLook = TextLabels.Usual;

    public TextPlace TextPlace => textPlace;

    /// <summary>The text tool's look (title, bold, italic, underline, line-up), for the text being typed and the next ones.</summary>
    public void SetTextLook(TextLook look)
    {
        textLook = look;
        if (typing is InkLabel label) label.SetLook(look);
        RefreshTools();
    }
    public int TextTone => textTone;

    /// <summary>Whether choices made with T, C or the strip are remembered for next time (false in the self-test).</summary>
    internal bool RememberChoices { get; set; } = true;

    /// <summary>
    /// Where frame captions go from now on, and for the frame being typed in. <paramref name="remember"/> keeps it for
    /// the next time Draw on screen opens (false in the self-test, which must not change the user's choice).
    /// </summary>
    public void SetTextPlace(TextPlace place, bool remember = true)
    {
        textPlace = InkText.ValidPlace(place);
        if (typing is InkFrame frame) frame.Place = textPlace;
        if (remember)
        {
            manager.Settings.InkTextPlace = textPlace;
            manager.SaveSoon();
        }
        RefreshTools();
    }

    /// <summary>The words' color from now on (an index into <see cref="InkText.Tones"/>), and for what is being typed in.</summary>
    public void SetTextTone(int tone, bool remember = true)
    {
        textTone = InkText.ClampTone(tone);
        if (typing is { TakesTextColor: true } note) note.SetTextColor(InkText.Tones[textTone]);
        if (remember)
        {
            manager.Settings.InkTextTone = textTone;
            manager.SaveSoon();
        }
        RefreshTools();
    }

    /// <summary>The toolbar, and the strip of choices by the words being typed.</summary>
    private void RefreshTools()
    {
        toolbar.Refresh();
        UpdateStrip();
    }

    /// <summary>
    /// The strip of caption places (frames) and text colors shows right by the words while a frame's caption or a
    /// balloon is typed in, and goes when the typing ends.
    /// </summary>
    private void UpdateStrip()
    {
        if (typing is InkLabel { WordsBox: { } words } label)
        {
            strip.Visibility = Visibility.Collapsed;
            formatStrip.Show(label.Look, ScreenInk.Colors[label.Color]);
            formatStrip.PlaceBy(words, LayerSize);
            return;
        }
        formatStrip.Visibility = Visibility.Collapsed;
        if (typing is { TakesTextColor: true, WordsBox: { } box } note)
        {
            strip.Show(withPlaces: note is InkFrame, textPlace, textTone);
            strip.PlaceBy(box, LayerSize, note.StripPrefersAbove);
        }
        else strip.Visibility = Visibility.Collapsed;
    }

    /// <summary>For the self-test: the strip, and where it is (WPF units on the layer) while it shows.</summary>
    internal InkTextStrip Strip => strip;

    internal Rect? StripBounds => strip.Visibility == Visibility.Visible
        ? new Rect(System.Windows.Controls.Canvas.GetLeft(strip), System.Windows.Controls.Canvas.GetTop(strip), strip.DesiredSize.Width, strip.DesiredSize.Height)
        : null;

    // ---------- Arrow ----------

    private DrawingAttributes ArrowAttributes()
    {
        var c = (Color)ColorConverter.ConvertFromString(ScreenInk.Colors[color]);
        return new DrawingAttributes { Color = c, Width = ScreenInk.PenWidthAt(penSize), Height = ScreenInk.PenWidthAt(penSize), FitToCurve = false };
    }

    /// <summary>The button went down with the arrow tool: an arrow starts at <paramref name="at"/> (it shows once dragged).</summary>
    internal ArrowStroke BeginArrow(Point at)
    {
        arrowStart = new BalloonPoint(at.X, at.Y);
        arrow = new ArrowStroke(at, ArrowAttributes());
        current = new List<Stroke> { arrow };
        board.Drew(current);
        Ink.Strokes.Add(arrow);
        return arrow;
    }

    /// <summary>The pointer moved: the head follows. <paramref name="snap"/> (Shift) keeps it to the eight straight directions.</summary>
    internal void ArrowTo(Point to, bool snap = false)
    {
        if (arrow == null) return;
        var end = new BalloonPoint(to.X, to.Y);
        arrow.PointTo(snap ? Arrows.Snap(arrowStart, end) : end);
    }

    /// <summary>The button went up: the arrow stays, or leaves nothing when the drag was too short to mean it.</summary>
    internal void EndArrow()
    {
        if (arrow is not { } done) return;
        arrow = null;
        if (!done.IsNothing) return;
        Ink.Strokes.Remove(done);
        if (current != null && current.Contains(done)) board.Forget(current);
    }

    /// <summary>Esc while dragging one out: it is dropped, and the layer stays open.</summary>
    private void CancelArrow()
    {
        if (arrow is not { } done) return;
        arrow = null;
        Ink.Strokes.Remove(done);
        if (current != null) board.Forget(current);
        if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();
    }

    internal int ArrowCount => Ink.Strokes.OfType<ArrowStroke>().Count();
}
