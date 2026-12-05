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

            var freehand = new StrokeCollection(Ink.Strokes.Where(s => s is not ArrowStroke));
            using (var file = System.IO.File.Create(entry.Ink)) freehand.Save(file);

            var size = LayerSize;
            var session = new SessionData { When = entry.When, Width = size.Width, Height = size.Height };
            foreach (var a in Ink.Strokes.OfType<ArrowStroke>())
                session.Arrows.Add(new ArrowData(a.From.X, a.From.Y, a.To.X, a.To.Y, a.DrawingAttributes.Color.ToString(), a.DrawingAttributes.Width));
            foreach (var note in board.Balloons)
            {
                switch (note)
                {
                    case InkFrame f:
                        session.Notes.Add(new NoteData("Frame", f.Area.X, f.Area.Y, f.Area.Right, f.Area.Bottom, f.Text, f.TextColorHex, f.Place));
                        break;
                    case InkBalloon b:
                        session.Notes.Add(new NoteData("Balloon", b.Tip.X, b.Tip.Y, b.Body.X, b.Body.Y, b.Text, b.TextColorHex));
                        break;
                    case InkSticky n:
                        session.Notes.Add(new NoteData("Sticky", n.Body.X, n.Body.Y, 0, 0, n.Text, Paper: n.Paper));
                        break;
                }
            }
            HistoryStore.WriteSession(entry, session); // last: an entry without it is not listed, and gets cleaned
            store.Prune();
            Log.Info($"Draw on screen: kept in the history ({entry.Folder})");
        }
        catch (Exception ex)
        {
            Log.Error("Draw on screen: could not keep this copy in the history", ex);
        }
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

        var size = LayerSize;
        double sx = session.Width > 0 ? size.Width / session.Width : 1, sy = session.Height > 0 ? size.Height / session.Height : 1;
        var restored = new List<Stroke>();
        try
        {
            if (System.IO.File.Exists(entry.Ink))
            {
                using var file = System.IO.File.OpenRead(entry.Ink);
                var strokes = new StrokeCollection(file);
                if (sx != 1 || sy != 1) strokes.Transform(new Matrix(sx, 0, 0, sy, 0, 0), applyToStylusTip: false);
                restored.AddRange(strokes);
            }
        }
        catch (Exception ex) { Log.Warn($"History: ink not restored: {ex.Message}"); }
        foreach (var a in session.Arrows)
        {
            var color = ColorConverter.ConvertFromString(a.Color) is Color k ? k : Colors.Red;
            var arrowStroke = new ArrowStroke(new Point(a.X1 * sx, a.Y1 * sy), new DrawingAttributes { Color = color, Width = a.Width, Height = a.Width, FitToCurve = false });
            arrowStroke.PointTo(new BalloonPoint(a.X2 * sx, a.Y2 * sy));
            restored.Add(arrowStroke);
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
        toolbar.SetStatus($"Opened {HistoryStore.Label(entry.When, DateTime.Now)}");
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
                note = balloon;
                break;
            case "Sticky":
                var sticky = Add(new InkSticky(ScreenInk.ClampColor(n.Paper), () => LayerSize, scale), new Point(n.X1 * sx, n.Y1 * sy));
                sticky.SetText(n.Text);
                sticky.MoveBody(n.X1 * sx, n.Y1 * sy);
                note = sticky;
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
