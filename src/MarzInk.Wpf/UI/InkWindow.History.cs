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
            FinishDraftWrite();
            var now = DateTime.Now;
            var session = Snapshot(now, out var freehand);
            var ink = SerializeInk(freehand);
            double thumbScale = Math.Min(1, 240.0 / picture.PixelWidth);
            var thumbnail = new TransformedBitmap(picture, new ScaleTransform(thumbScale, thumbScale));
            var entry = history.Access(() =>
            {
                var target = draftEntry != null && File.Exists(draftEntry.Session) &&
                    HistoryStore.ReadSession(draftEntry) is { Draft: true } ? draftEntry : history.Create(now);
                history.WriteCopy(target, session, ink, stream => WritePng(shot, stream), stream => WritePng(picture, stream),
                    stream => WritePng(thumbnail, stream));
                PruneHistory();
                return target;
            });
            draftEntry = null;
            savedDraftBackground = null;
            autosaveClock.Saved(now);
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
        freehand = new StrokeCollection(Ink.Strokes.Where(s => s is not (ArrowStroke or CandleStroke or PatternStroke or ShapeStroke or PathArrowStroke or LinkStroke)).Select(s => s.Clone()));
        var size = LayerSize;
        var session = new SessionData { When = when, Width = size.Width, Height = size.Height };
        foreach (var a in Ink.Strokes.OfType<ArrowStroke>())
            session.Arrows.Add(new ArrowData(a.From.X, a.From.Y, a.To.X, a.To.Y, a.DrawingAttributes.Color.ToString(), a.DrawingAttributes.Width));
        foreach (var p in Ink.Strokes.OfType<PatternStroke>())
            session.Patterns.Add(new PatternData(p.Pattern.Name, CandlePatterns.Save(p.Pattern).Values, p.X, p.Top, p.Height, p.DrawingAttributes.Width, p.Kind.ToString()));
        var ends = new Dictionary<object, LinkEnd>();
        foreach (var h in Ink.Strokes.OfType<ShapeStroke>())
        {
            ends[h] = new LinkEnd(LinkEnd.Shape, session.Shapes.Count);
            session.Shapes.Add(new ShapeData(h.Kind, h.From.X, h.From.Y, h.To.X, h.To.Y, h.DrawingAttributes.Color.ToString(), h.DrawingAttributes.Width, h.Number));
        }
        foreach (var a in Ink.Strokes.OfType<PathArrowStroke>())
            session.PathArrows.Add(new PathData(a.Path.SelectMany(p => new[] { p.X, p.Y }).ToList(), a.DrawingAttributes.Color.ToString(), a.DrawingAttributes.Width));
        foreach (var c in Ink.Strokes.OfType<CandleStroke>())
            session.Candles.Add(new CandleData(c.StylusPoints.SelectMany(p => new[] { p.X, p.Y }).ToList(), c.DrawingAttributes.Width, c.Kind.ToString(), c.Seed));
        foreach (var note in board.Balloons.Where(n => !n.IsNothing))
            if (DataOf(note) is { } data)
            {
                ends[note] = new LinkEnd(LinkEnd.Note, session.Notes.Count);
                session.Notes.Add(data);
            }
        SaveLinks(session, Ink.Strokes.OfType<LinkStroke>(), ends);
        return session;
    }

    /// <summary>One note as data: what history keeps of it, and what an Alt-drag copy is made from.</summary>
    private static NoteData? DataOf(InkNote note) => note switch
    {
        InkFrame f => new NoteData("Frame", f.Area.X, f.Area.Y, f.Area.Right, f.Area.Bottom, f.Text, f.TextColorHex, f.Place,
            CapDX: f.CaptionOffset?.X, CapDY: f.CaptionOffset?.Y),
        InkBalloon b => new NoteData("Balloon", b.Tip.X, b.Tip.Y, b.Body.X, b.Body.Y, b.Text, b.TextColorHex,
            Path: b.Path?.SelectMany(p => new[] { p.X, p.Y }).ToList()),
        InkSticky n => new NoteData("Sticky", n.Body.X, n.Body.Y, 0, 0, n.Text, Paper: n.Paper),
        InkLabel l => new NoteData("Text", l.Area.X, l.Area.Y, l.Area.Width, l.Area.Height, l.Text, Paper: l.Color, Look: l.Look.ToString(), Boxed: l.Boxed),
        _ => null,
    };

    private static void WritePng(BitmapSource image, Stream file)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(file);
    }

    /// <summary>
    /// Opens a copy from the history on the monitor with the pointer: its screen as a still, and its ink, arrows and
    /// notes back on top, ready to edit and copy again. Things are stretched when this monitor's size differs.
    /// </summary>
    public bool OpenFrom(HistoryEntry entry)
    {
        if (ReadDrawing(entry) is not { } drawing) return false;
        GetCursorPos(out var c);
        OpenOn(WinForms.Screen.FromPoint(new System.Drawing.Point(c.X, c.Y)).Bounds, startFrozen: false, takeForeground: true,
            startWith: drawing.Background, fromHistory: true);
        RestoreDrawing(entry, drawing);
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
        FinishDraftWrite();
        if (ReadDrawing(entry) is not { } drawing) return false;
        // A clear may still be waiting to remove a draft. Keep it when it is the one explicitly reopened.
        if (draftEntry?.Folder != entry.Folder) FlushAutosave();
        if (PassThrough) SetPassThrough(false);
        ShowFrozen(drawing.Background);
        RestoreDrawing(entry, drawing);
        toolbar.HideRecent();
        toolbar.Refresh();
        toolbar.SetStatus($"Opened {HistoryStore.Label(entry.When, DateTime.Now)}");
        Log.Info($"Draw on screen: opened {entry.Folder} from recent drawings");
        return true;
    }

    private sealed record SavedDrawing(SessionData Session, StrokeCollection? Ink, BitmapSource? Background);

    private SavedDrawing? ReadDrawing(HistoryEntry entry)
    {
        try
        {
            return history.Access<SavedDrawing?>(() =>
            {
                if (HistoryStore.ReadSession(entry) is not { } session) return null;
                var background = session.Live ? null : Load(entry.BackgroundFor(session));
                StrokeCollection? strokes = null;
                var path = entry.InkFor(session);
                if (session.InkSlot.HasValue || File.Exists(path))
                {
                    using var file = File.OpenRead(path);
                    strokes = new StrokeCollection(file);
                }
                return new SavedDrawing(session, strokes, background);
            });
        }
        catch (Exception ex)
        {
            Log.Error($"History: could not read {entry.Folder}", ex);
            return null;
        }
    }

    private void RestoreDrawing(HistoryEntry entry, SavedDrawing drawing)
    {
        restoringHistory = true;
        try { Restore(drawing.Session, drawing.Ink); }
        finally { restoringHistory = false; }
        draftEntry = drawing.Session.Draft ? entry with { When = drawing.Session.When, Draft = true } : null;
        savedDraftBackground = drawing.Session.Draft ? drawing.Background : null;
        autosaveClock.Saved(DateTime.Now);
    }

    /// <summary>The last drawings, newest first, for the recent strip and menu.</summary>
    internal IReadOnlyList<HistoryEntry> RecentCopies() => history.List();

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
        var restoredShapes = new List<ShapeStroke>();
        foreach (var h in session.Shapes ?? new())
        {
            var color = ColorConverter.ConvertFromString(h.Color) is Color k ? k : Colors.Red;
            var restoredShape = new ShapeStroke(h.Kind, new Point(h.X1 * sx, h.Y1 * sy), new DrawingAttributes { Color = color, Width = h.Width, Height = h.Width, FitToCurve = false }, h.Number);
            restoredShape.SetEnds(new BalloonPoint(h.X1 * sx, h.Y1 * sy), new BalloonPoint(h.X2 * sx, h.Y2 * sy));
            restored.Add(restoredShape);
            restoredShapes.Add(restoredShape);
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
        var restoredNotes = new List<InkNote?>();
        foreach (var n in session.Notes ?? new())
        {
            InkNote? back = null;
            try { back = RestoreNote(n, sx, sy); }
            catch (Exception ex) { Log.Warn($"History: a {n.Kind} was not restored: {ex.Message}"); }
            restoredNotes.Add(back);
        }
        var links = new List<Stroke>();
        RestoreLinks(session, restoredNotes, restoredShapes, links);
        if (links.Count > 0) board.Drew(links);
        Renumber();
        toolbar.Refresh();
    }

    /// <summary>How long after closing the drawing can still come back.</summary>
    private static readonly TimeSpan KeepClosedFor = TimeSpan.FromMinutes(30);

    internal bool HasDrawing => Ink.Strokes.Count > 0 || board.Balloons.Any(n => !n.IsNothing);

    /// <summary>A drawing closed by mistake a short while ago, waiting for Ctrl+Z on an empty layer.</summary>
    private bool CanBringBack => history.NewestDraft(KeepClosedFor, DateTime.Now) != null;

    /// <summary>Ctrl+Z with nothing to undo on a fresh layer: the last closed drawing comes back (with its still, if it was frozen).</summary>
    private bool BringBackClosed()
    {
        if (HasDrawing) return false;
        FlushAutosave();
        if (history.NewestDraft(KeepClosedFor, DateTime.Now) is not { } entry || !OpenHere(entry)) return false;
        toolbar.SetStatus("Your last drawing is back");
        Log.Info("Draw on screen: brought back the drawing closed by mistake");
        return true;
    }

    private InkNote? RestoreNote(NoteData n, double sx, double sy)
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
                return null;
        }
        note.SetText(n.Text);
        if (n.TextColor != null) note.SetTextColor(n.TextColor);
        if (note is InkFrame restoredFrame && n.CapDX is { } dx && n.CapDY is { } dy)
            restoredFrame.SetCaptionOffset(dx * sx, dy * sy);
        return note;
    }

    private static BitmapSource Load(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        image.UriSource = new Uri(path);
        image.EndInit();
        image.Freeze();
        return image;
    }
}
