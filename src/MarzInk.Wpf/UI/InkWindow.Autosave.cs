using System.Diagnostics;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MarzInk.Core;

namespace MarzInk.UI;

public partial class InkWindow
{
    private readonly AutosaveClock autosaveClock = new();
    private readonly HistoryStore history;
    private DispatcherTimer? autosaveTimer;
    private HistoryEntry? draftEntry;
    private BitmapSource? savedDraftBackground;
    private Task<DraftResult>? draftWrite;
    private bool restoringHistory;

    private const int ThumbnailWidth = 240;
    private sealed record DraftSnapshot(SessionData Session, byte[] Ink, BitmapSource? Still, DrawingGroup Thumbnail,
        int ThumbnailHeight, double UiMilliseconds);
    private sealed record DraftResult(DateTime When, HistoryEntry? Entry, BitmapSource? Still, bool Saved);

    private void StartAutosave()
    {
        Ink.Strokes.StrokesChanged += TrackStrokes;
        if (Application.Current is { } app) app.SessionEnding += FlushBeforeLogoff;
        Closed += (_, _) =>
        {
            if (Application.Current is { } current) current.SessionEnding -= FlushBeforeLogoff;
            Ink.Strokes.StrokesChanged -= TrackStrokes;
            foreach (var stroke in Ink.Strokes) stroke.Invalidated -= InkChanged;
        };
        autosaveTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) =>
        {
            if (draftWrite is { IsCompleted: false }) return;
            FinishDraftWrite();
            var now = DateTime.Now;
            if (autosaveClock.Due(now)) SaveDraft(now, background: true);
        }, Dispatcher);
    }

    private void TrackStrokes(object? sender, StrokeCollectionChangedEventArgs e)
    {
        foreach (var stroke in e.Removed) stroke.Invalidated -= InkChanged;
        foreach (var stroke in e.Added) stroke.Invalidated += InkChanged;
        MarkChanged();
    }

    private void InkChanged(object? sender, EventArgs e) => MarkChanged();

    private void MarkChanged()
    {
        if (restoringHistory || done) return;
        autosaveClock.Changed(DateTime.Now);
    }

    private void FlushBeforeLogoff(object sender, SessionEndingCancelEventArgs e) => FlushAutosave();

    private void FinishDraftWrite()
    {
        if (draftWrite == null) return;
        var result = draftWrite.GetAwaiter().GetResult();
        draftWrite = null;
        if (result.Saved)
        {
            draftEntry = result.Entry;
            savedDraftBackground = result.Still;
        }
        else autosaveClock.Changed(result.When);
    }

    private void FlushAutosave()
    {
        FinishDraftWrite();
        if (autosaveClock.IsDirty || (!HasDrawing && draftEntry != null)) SaveDraft(DateTime.Now, background: false);
    }

    private void SaveDraft(DateTime now, bool background)
    {
        DraftSnapshot? snapshot = null;
        try
        {
            if (HasDrawing)
            {
                var elapsed = Stopwatch.StartNew();
                var session = Snapshot(now, out var freehand);
                session.Live = !IsFrozen;
                var ink = SerializeInk(freehand);
                var thumbnail = DraftThumbnail(out int thumbnailHeight);
                snapshot = new DraftSnapshot(session, ink, frozen, thumbnail, thumbnailHeight, elapsed.Elapsed.TotalMilliseconds);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"Draw on screen: could not read the draft to save: {ex.Message}");
            return;
        }

        var entry = draftEntry;
        var savedStill = savedDraftBackground;
        autosaveClock.Saved(now);
        if (background)
        {
            try { draftWrite = PersistDraftInBackground(now, entry, savedStill, snapshot); }
            catch (Exception ex)
            {
                autosaveClock.Changed(now);
                Log.Warn($"Draw on screen: could not start saving the draft: {ex.Message}");
            }
        }
        else
        {
            var result = PersistDraft(now, entry, savedStill, snapshot);
            if (result.Saved)
            {
                draftEntry = result.Entry;
                savedDraftBackground = result.Still;
            }
            else autosaveClock.Changed(now);
        }
    }

    private Task<DraftResult> PersistDraftInBackground(DateTime now, HistoryEntry? entry, BitmapSource? savedStill, DraftSnapshot? snapshot)
    {
        // WPF thumbnail rendering starts a dispatcher. Tear it down after each save so it cannot outlive
        // the render job on a thread-pool thread and delay pen input.
        var completed = new TaskCompletionSource<DraftResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new Thread(() =>
        {
            var result = PersistDraft(now, entry, savedStill, snapshot);
            try { Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown(); }
            catch (Exception ex) { Log.Warn($"Draw on screen: draft renderer cleanup failed: {ex.Message}"); }
            finally { completed.SetResult(result); }
        }) { IsBackground = true, Name = "MarzInk draft renderer" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completed.Task;
    }

    private DraftResult PersistDraft(DateTime now, HistoryEntry? entry, BitmapSource? savedStill, DraftSnapshot? snapshot)
    {
        try
        {
            return history.Access(() =>
            {
                if (snapshot == null)
                {
                    if (entry != null) history.RemoveDraft(entry);
                    return new DraftResult(now, null, null, true);
                }

                // The other host may have copied or pruned the entry since this window last wrote it.
                var previous = entry != null && File.Exists(entry.Session) ? HistoryStore.ReadSession(entry) : null;
                if (entry == null || previous is { Draft: false })
                {
                    entry = history.Create(now);
                    previous = null;
                }
                var still = snapshot.Still;
                bool writeStill = still != null && (previous == null || previous.When != entry.When || !ReferenceEquals(savedStill, still) ||
                    previous.Live || !File.Exists(entry.BackgroundFor(previous)));
                history.WriteDraft(entry, snapshot.Session, snapshot.Ink,
                    writeStill ? stream => WritePng(still!, stream) : null, stream => WriteDraftThumbnail(snapshot, stream));
                PruneHistory();
                string timing = $"Draw on screen: draft saved (snapshot {snapshot.UiMilliseconds:F1} ms on the pen thread)";
                if (snapshot.UiMilliseconds > 15) Log.Warn(timing);
                else Log.Debug(timing);
                return new DraftResult(now, entry with { When = now, Draft = true }, still, true);
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"Draw on screen: could not save the draft: {ex.Message}");
            return new DraftResult(now, entry, savedStill, false);
        }
    }

    private DrawingGroup DraftThumbnail(out int thumbnailHeight)
    {
        var size = LayerSize;
        double width = Math.Max(1, size.Width), height = Math.Max(1, size.Height);
        double ratio = ThumbnailWidth / width;
        thumbnailHeight = Math.Max(1, (int)Math.Ceiling(height * ratio));
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.PushTransform(new ScaleTransform(ratio, ratio));
            var bounds = new Rect(0, 0, width, height);
            if (frozen != null) dc.DrawImage(frozen, bounds);
            else dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(20, 20, 20)), null, bounds);
            Ink.Strokes.Draw(dc);
            foreach (var note in board.Balloons.Where(n => !n.IsNothing)) note.Draw(dc);
            dc.Pop();
        }
        drawing.Freeze();
        return drawing;
    }

    private static void WriteDraftThumbnail(DraftSnapshot snapshot, Stream stream)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawDrawing(snapshot.Thumbnail);
        var bitmap = new RenderTargetBitmap(ThumbnailWidth, snapshot.ThumbnailHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        WritePng(bitmap, stream);
    }

    private void PruneHistory()
    {
        try { history.Prune(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"History: could not prune old drawings: {ex.Message}");
        }
    }

    private static byte[] SerializeInk(StrokeCollection strokes)
    {
        using var buffer = new MemoryStream();
        strokes.Save(buffer);
        return buffer.ToArray();
    }
}
