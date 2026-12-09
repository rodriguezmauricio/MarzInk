using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;
using WinForms = System.Windows.Forms;

namespace MarzInk.UI;

/// <summary>
/// Every copy goes into the history (the last ten): the screen under the ink, the finished picture, and every stroke,
/// arrow and note, so it can be opened again later, still editable.
/// </summary>
public partial class InkWindow
{
    /// <summary>Saves this copy to the history. Never in the way: a failure only goes to the log.</summary>
    private void RememberInHistory(BitmapSource shot, BitmapSource picture)
    {
        try
        {
            FinishNotes();
            var store = new HistoryStore();
            var entry = store.Create(DateTime.Now);
            WritePng(shot, entry.Background);
            WritePng(picture, entry.Picture);
            double thumbScale = Math.Min(1, 240.0 / picture.PixelWidth);
            WritePng(new TransformedBitmap(picture, new ScaleTransform(thumbScale, thumbScale)), entry.Thumbnail);

            var session = Snapshot(entry.When, out var freehand);
            using (var file = System.IO.File.Create(entry.Ink)) freehand.Save(file);
            HistoryStore.WriteSession(entry, session); // last: an entry without it is not listed, and gets cleaned
            store.Prune();
            Log.Info($"Draw on screen: kept in the history ({entry.Folder})");
        }
        catch (Exception ex)
        {
            Log.Error("Draw on screen: could not keep this copy in the history", ex);
        }
    }

    /// <summary>Every arrow and note as data, and the free-hand strokes, as they are now.</summary>
    private SessionData Snapshot(DateTime when, out StrokeCollection freehand)
    {
        freehand = new StrokeCollection(Ink.Strokes.Where(s => s is not (ArrowStroke or CandleStroke or PatternStroke or ShapeStroke or PathArrowStroke)).Select(s => s.Clone()));
        var size = LayerSize;
        var session = new SessionData { When = when, Width = size.Width, Height = size.Height };
        foreach (var a in Ink.Strokes.OfType<ArrowStroke>())
            session.Arrows.Add(new ArrowData(a.From.X, a.From.Y, a.To.X, a.To.Y, a.DrawingAttributes.Color.ToString(), a.DrawingAttributes.Width));
        foreach (var p in Ink.Strokes.OfType<PatternStroke>())
            session.Patterns.Add(new PatternData(p.Pattern.Name, CandlePatterns.Save(p.Pattern).Values, p.X, p.Top, p.Height, p.DrawingAttributes.Width, p.Kind.ToString()));
        foreach (var h in Ink.Strokes.OfType<ShapeStroke>())
            session.Shapes.Add(new ShapeData(h.Kind, h.From.X, h.From.Y, h.To.X, h.To.Y, h.DrawingAttributes.Color.ToString(), h.DrawingAttributes.Width, h.Number));
        foreach (var a in Ink.Strokes.OfType<PathArrowStroke>())
            session.PathArrows.Add(new PathData(a.Path.SelectMany(p => new[] { p.X, p.Y }).ToList(), a.DrawingAttributes.Color.ToString(), a.DrawingAttributes.Width));
        foreach (var c in Ink.Strokes.OfType<CandleStroke>())
            session.Candles.Add(new CandleData(c.StylusPoints.SelectMany(p => new[] { p.X, p.Y }).ToList(), c.DrawingAttributes.Width, c.Kind.ToString(), c.Seed));
        foreach (var note in board.Balloons)
        {
            switch (note)
            {
                case InkFrame f:
                    session.Notes.Add(new NoteData("Frame", f.Area.X, f.Area.Y, f.Area.Right, f.Area.Bottom, f.Text, f.TextColorHex, f.Place));
                    break;
                case InkBalloon b:
                    session.Notes.Add(new NoteData("Balloon", b.Tip.X, b.Tip.Y, b.Body.X, b.Body.Y, b.Text, b.TextColorHex,
                        Path: b.Path?.SelectMany(p => new[] { p.X, p.Y }).ToList()));
                    break;
                case InkSticky n:
                    session.Notes.Add(new NoteData("Sticky", n.Body.X, n.Body.Y, 0, 0, n.Text, Paper: n.Paper));
                    break;
                case InkLabel l:
                    session.Notes.Add(new NoteData("Text", l.Area.X, l.Area.Y, l.Area.Width, l.Area.Height, l.Text, Paper: l.Color, Look: l.Look.ToString(), Boxed: l.Boxed));
                    break;
            }
        }
        return session;
    }

    private static void WritePng(BitmapSource image, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = System.IO.File.Create(path);
        encoder.Save(file);
    }

    /// <summary>
    /// Opens a copy from the history on the monitor with the pointer: its screen as a still, and its ink, arrows and
    /// notes back on top, ready to edit and copy again. Things are stretched when this monitor's size differs.
    /// </summary>
    public bool OpenFrom(HistoryEntry entry)
    {
        if (HistoryStore.ReadSession(entry) is not { } session) return false;
        BitmapSource background;
        try { background = Load(entry.Background); }
        catch (Exception ex)
        {
            Log.Error($"History: could not read {entry.Background}", ex);
            return false;
        }
        GetCursorPos(out var c);
        OpenOn(WinForms.Screen.FromPoint(new System.Drawing.Point(c.X, c.Y)).Bounds, startFrozen: false, takeForeground: true, startWith: background);

        StrokeCollection? strokes = null;
        try
        {
            if (System.IO.File.Exists(entry.Ink))
            {
                using var file = System.IO.File.OpenRead(entry.Ink);
                strokes = new StrokeCollection(file);
            }
        }
        catch (Exception ex) { Log.Warn($"History: ink not restored: {ex.Message}"); }
        Restore(session, strokes);
        toolbar.SetStatus($"Opened {HistoryStore.Label(entry.When, DateTime.Now)}");
        return true;
    }

    /// <summary>
    /// Opens a copy from the history right here, on the layer that is open: its screen as a still and everything on it
    /// editable. Only on an empty layer (nothing would be lost); false when it can't.
    /// </summary>
    internal bool OpenHere(HistoryEntry entry)
    {
        if (HasDrawing) return false;
        if (HistoryStore.ReadSession(entry) is not { } session) return false;
        BitmapSource background;
        try { background = Load(entry.Background); }
        catch (Exception ex)
        {
            Log.Error($"History: could not read {entry.Background}", ex);
            return false;
        }
        if (PassThrough) SetPassThrough(false);
        ShowFrozen(background);
        StrokeCollection? strokes = null;
        try
        {
            if (System.IO.File.Exists(entry.Ink))
            {
                using var file = System.IO.File.OpenRead(entry.Ink);
                strokes = new StrokeCollection(file);
            }
        }
        catch (Exception ex) { Log.Warn($"History: ink not restored: {ex.Message}"); }
        Restore(session, strokes);
        toolbar.HideRecent();
        toolbar.Refresh();
        toolbar.SetStatus($"Opened {HistoryStore.Label(entry.When, DateTime.Now)}");
        Log.Info($"Draw on screen: opened {entry.Folder} from the recent strip or menu");
        return true;
    }

    /// <summary>The last copies, newest first, for the recent strip and menu.</summary>
    internal static IReadOnlyList<HistoryEntry> RecentCopies() => new HistoryStore().List();

    /// <summary>Puts strokes, arrows and notes back on the layer, stretched when this monitor's size differs.</summary>
    private void Restore(SessionData session, StrokeCollection? strokes)
    {
        var size = LayerSize;
        double sx = session.Width > 0 ? size.Width / session.Width : 1, sy = session.Height > 0 ? size.Height / session.Height : 1;
        var restored = new List<Stroke>();
        if (strokes != null)
        {
            if (sx != 1 || sy != 1) strokes.Transform(new Matrix(sx, 0, 0, sy, 0, 0), applyToStylusTip: false);
            restored.AddRange(strokes);
        }
        foreach (var a in session.Arrows)
        {
            var color = ColorConverter.ConvertFromString(a.Color) is Color k ? k : Colors.Red;
            var arrowStroke = new ArrowStroke(new Point(a.X1 * sx, a.Y1 * sy), new DrawingAttributes { Color = color, Width = a.Width, Height = a.Width, FitToCurve = false });
            arrowStroke.PointTo(new BalloonPoint(a.X2 * sx, a.Y2 * sy));
            restored.Add(arrowStroke);
        }
        foreach (var h in session.Shapes ?? new())
        {
            var color = ColorConverter.ConvertFromString(h.Color) is Color k ? k : Colors.Red;
            var restoredShape = new ShapeStroke(h.Kind, new Point(h.X1 * sx, h.Y1 * sy), new DrawingAttributes { Color = color, Width = h.Width, Height = h.Width, FitToCurve = false }, h.Number);
            restoredShape.SetEnds(new BalloonPoint(h.X1 * sx, h.Y1 * sy), new BalloonPoint(h.X2 * sx, h.Y2 * sy));
            restored.Add(restoredShape);
        }
        foreach (var a in session.PathArrows ?? new())
        {
            var color = ColorConverter.ConvertFromString(a.Color) is Color k ? k : Colors.Red;
            var points = Enumerable.Range(0, a.Points.Count / 2).Select(i => new BalloonPoint(a.Points[2 * i] * sx, a.Points[2 * i + 1] * sy)).ToList();
            if (points.Count >= 2) restored.Add(new PathArrowStroke(points, new DrawingAttributes { Color = color, Width = a.Width, Height = a.Width, FitToCurve = false }));
        }
        foreach (var c in session.Candles ?? new())
        {
            var points = new StylusPointCollection();
            for (int i = 0; i + 1 < c.Points.Count; i += 2) points.Add(new StylusPoint(c.Points[i] * sx, c.Points[i + 1] * sy));
            if (points.Count == 0) continue;
            restored.Add(new CandleStroke(points, new DrawingAttributes { Width = c.Width, Height = c.Width, FitToCurve = false }, Charts.Parse(c.Kind), c.Seed));
        }
        foreach (var p in session.Patterns ?? new())
        {
            if (CandlePatterns.Load(new SavedPattern { Name = p.Name, Values = p.Values }) is not { } shape) continue;
            restored.Add(new PatternStroke(shape, new Point(p.X * sx, p.Top * sy), p.Height * sy, new DrawingAttributes { Width = p.Width, Height = p.Width, FitToCurve = false }, Charts.Parse(p.Kind)));
        }
        if (restored.Count > 0)
        {
            foreach (var s in restored) Ink.Strokes.Add(s);
            board.Drew(restored);
        }
        foreach (var n in session.Notes)
        {
            try { RestoreNote(n, sx, sy); }
            catch (Exception ex) { Log.Warn($"History: a {n.Kind} was not restored: {ex.Message}"); }
        }
        Renumber();
        toolbar.Refresh();
    }

    // ---------- Closed by mistake: Ctrl+Z on a fresh layer brings the last drawing back ----------

    /// <summary>What was on the layer when it last closed without a copy (Esc, the cross), for this run of the app.</summary>
    private static (SessionData Session, StrokeCollection Strokes, BitmapSource? Still)? lastClosed;

    /// <summary>How long after closing the drawing can still come back.</summary>
    private static readonly TimeSpan KeepClosedFor = TimeSpan.FromMinutes(30);

    internal bool HasDrawing => Ink.Strokes.Count > 0 || board.Balloons.Any(n => !n.IsNothing);

    /// <summary>Closing without a copy keeps the drawing in memory, so a mistaken Esc costs nothing.</summary>
    private void KeepIfClosedByMistake()
    {
        if (done || !HasDrawing) return;
        try
        {
            FinishNotes();
            var session = Snapshot(DateTime.Now, out var strokes);
            lastClosed = (session, strokes, frozen);
            Log.Info($"Draw on screen: closed with {Ink.Strokes.Count} stroke(s) and {board.Balloons.Count} note(s), kept for Ctrl+Z");
        }
        catch (Exception ex) { Log.Warn($"Draw on screen: could not keep the closed drawing: {ex.Message}"); }
    }

    /// <summary>A drawing closed by mistake a short while ago, waiting for Ctrl+Z on an empty layer.</summary>
    private static bool CanBringBack => lastClosed is { } c && DateTime.Now - c.Session.When < KeepClosedFor;

    /// <summary>Ctrl+Z with nothing to undo on a fresh layer: the last closed drawing comes back (with its still, if it was frozen).</summary>
    private bool BringBackClosed()
    {
        if (HasDrawing || !CanBringBack) return false;
        var (session, strokes, still) = lastClosed!.Value;
        lastClosed = null;
        if (still != null && !IsFrozen) ShowFrozen(still);
        Restore(session, strokes);
        toolbar.SetStatus("Your last drawing is back");
        Log.Info("Draw on screen: brought back the drawing closed by mistake");
        return true;
    }

    private void RestoreNote(NoteData n, double sx, double sy)
    {
        InkNote note;
        switch (n.Kind)
        {
            case "Frame":
                var frame = AddFrame(new Point(n.X1 * sx, n.Y1 * sy));
                frame.PlaceAt(new BalloonPoint(n.X2 * sx, n.Y2 * sy));
                frame.Place = InkText.ValidPlace(n.Place);
                note = frame;
                break;
            case "Balloon":
                var balloon = AddBalloon(new Point(n.X1 * sx, n.Y1 * sy), new Point(n.X2 * sx, n.Y2 * sy));
                balloon.SetText(n.Text);
                balloon.MoveBody(n.X2 * sx, n.Y2 * sy);
                if (n.Path is { Count: >= 4 } saved)
                    balloon.SetPath(Enumerable.Range(0, saved.Count / 2).Select(i => new BalloonPoint(saved[2 * i] * sx, saved[2 * i + 1] * sy)).ToList());
                note = balloon;
                break;
            case "Sticky":
                var sticky = Add(new InkSticky(ScreenInk.ClampColor(n.Paper), () => LayerSize, scale), new Point(n.X1 * sx, n.Y1 * sy));
                sticky.SetText(n.Text);
                sticky.MoveBody(n.X1 * sx, n.Y1 * sy);
                note = sticky;
                break;
            case "Text":
                var label = Add(new InkLabel(new BalloonPoint(n.X1 * sx, n.Y1 * sy), ScreenInk.ClampColor(n.Paper), () => LayerSize, scale), new Point(n.X1 * sx, n.Y1 * sy));
                label.SetLook(TextLook.Parse(n.Look));
                label.Restore(n.Boxed, n.X2 * sx, n.Y2 * sy);
                note = label;
                break;
            default:
                return;
        }
        note.SetText(n.Text);
        if (n.TextColor != null) note.SetTextColor(n.TextColor);
    }

    private static BitmapSource Load(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(path);
        image.EndInit();
        image.Freeze();
        return image;
    }
}
