using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MarzInk.Core;

namespace MarzInk.UI;

public partial class InkWindow
{
    /// <summary>Checks the pen on in-memory windows and a new test history, without capturing or showing the screen.</summary>
    internal static async Task<bool> CheckAutosave(string folder)
    {
        var testDirectory = Path.Combine(folder, $"autosave-{Guid.NewGuid():N}");
        Directory.CreateDirectory(testDirectory);
        var store = new HistoryStore(Path.Combine(testDirectory, "history"));
        var host = new AutosaveTestHost(testDirectory);
        var windows = new List<InkWindow>();
        var results = new List<string>();
        InkWindow NewWindow()
        {
            var window = new InkWindow(host, store) { screen = new System.Drawing.Rectangle(0, 0, 800, 600) };
            windows.Add(window);
            return window;
        }
        void Check(string name, bool pass)
        {
            string line = $"Autosave self-test: {(pass ? "PASS" : "FAIL")} {name}";
            results.Add(line);
            Log.Info(line);
        }

        try
        {
            var first = NewWindow();
            first.AddTestStrokes();
            var note = first.AddSticky(new Point(310, 120));
            first.EditNote(note);
            var editor = note.Children.OfType<TextBox>().Single();
            editor.Text = "Still editing";
            var clock = Stopwatch.StartNew();
            HistoryEntry? draft = null;
            while (clock.ElapsedMilliseconds < 2000)
            {
                draft = store.NewestDraft(KeepClosedFor, DateTime.Now);
                if (draft != null) break;
                await Task.Delay(25);
            }
            Check($"draft written within 2 s ({clock.ElapsedMilliseconds} ms)", draft != null);
            Check("writing a draft leaves the active text box open", first.IsTyping && note.IsEditing &&
                draft != null && HistoryStore.ReadSession(draft)?.Notes.SingleOrDefault()?.Text == editor.Text);
            editor.Text += " until close";
            first.Close();

            var reopened = NewWindow();
            var saved = store.NewestDraft(KeepClosedFor, DateTime.Now);
            reopened.Undo();
            Check("close flushes the latest text and Undo restores live ink and notes", saved != null &&
                reopened.StrokeCount == 2 && reopened.NoteList.Count == 1 && reopened.NoteList[0].Text == "Still editing until close" && !reopened.IsFrozen);
            Check("live history stores no background", saved != null && !File.Exists(saved.Background) &&
                HistoryStore.ReadSession(saved) is { Live: true } && Load(saved.Thumbnail).PixelWidth == ThumbnailWidth && first.captures == 0);

            reopened.Close();

            var fromRecent = NewWindow();
            bool openedDraft = OpenRecentDraft(fromRecent);
            Check("the Recent strip labels and opens a live draft with its strokes and note", openedDraft &&
                !fromRecent.IsFrozen && fromRecent.StrokeCount == 2 && fromRecent.NoteList is [var restoredNote] &&
                restoredNote.Text == "Still editing until close");
            if (openedDraft && fromRecent.NoteList is [var editableNote])
            {
                fromRecent.AddTestStrokes();
                fromRecent.EditNote(editableNote);
                editableNote.Children.OfType<TextBox>().Single().Text = "Edited after opening from Recent";
            }
            fromRecent.Close();

            var editedRecent = NewWindow();
            Check("edits to strokes and text from Recent persist in the same draft", OpenRecentDraft(editedRecent) &&
                store.List() is [var editedEntry] && editedEntry.Folder == saved?.Folder &&
                editedRecent.StrokeCount == 4 && editedRecent.NoteList is [var editedNote] &&
                editedNote.Text == "Edited after opening from Recent");

            var pixels = BitmapSource.Create(800, 600, 96, 96, PixelFormats.Pbgra32, null, new byte[800 * 600 * 4], 800 * 4);
            pixels.Freeze();
            editedRecent.RememberInHistory(pixels, pixels);
            Check("copy promotes the same entry and writes canonical copy files", store.List() is [var copy] && saved != null &&
                copy.Folder == saved.Folder && !copy.Draft && File.Exists(copy.Ink) && File.Exists(copy.Background));
            editedRecent.Close();

            var empty = NewWindow();
            empty.AddTestStrokes();
            empty.FlushAutosave();
            empty.ClearInk();
            empty.Close();
            Check("closing an erased drawing leaves only the previous copy", store.List() is [{ Draft: false }]);

            var frozen = NewWindow();
            frozen.ShowFrozen(pixels);
            frozen.AddTestStrokes();
            frozen.FlushAutosave();
            var before = store.NewestDraft(KeepClosedFor, DateTime.Now);
            var beforeSession = before == null ? null : HistoryStore.ReadSession(before);
            frozen.AddTestStrokes();
            frozen.FlushAutosave();
            frozen.Close();
            var after = store.NewestDraft(KeepClosedFor, DateTime.Now);
            var afterSession = after == null ? null : HistoryStore.ReadSession(after);
            var recovered = NewWindow();
            Check("a frozen drawing retains the same still on later autosaves", beforeSession is { Live: false } &&
                afterSession is { Live: false } && beforeSession.BackgroundSlot == afterSession.BackgroundSlot &&
                beforeSession.InkSlot != afterSession.InkSlot && after != null && recovered.OpenHere(after) && recovered.IsFrozen &&
                recovered.StrokeCount == 4 && frozen.captures == 0);
            recovered.Close();

            var unreadable = NewWindow();
            if (after != null && afterSession != null) File.Delete(after.InkFor(afterSession));
            Check("a missing current ink slot cannot open a partial drawing", after != null && !unreadable.OpenHere(after) && !unreadable.HasDrawing);
            unreadable.Close();
        }
        catch (Exception ex)
        {
            results.Add($"Autosave self-test: FAIL {ex}");
            Log.Error("Autosave self-test failed", ex);
        }
        finally
        {
            foreach (var window in windows.Where(window => window.autosaveTimer?.IsEnabled == true)) window.Close();
            File.WriteAllLines(Path.Combine(testDirectory, "results.txt"), results);
        }
        return results.All(line => line.StartsWith("Autosave self-test: PASS", StringComparison.Ordinal));
    }

    private static bool OpenRecentDraft(InkWindow window)
    {
        window.toolbar.ShowRecent(window.RecentCopies());
        if (window.toolbar.FindName("RecentItems") is not Panel items ||
            items.Children.OfType<Button>().FirstOrDefault() is not { Content: StackPanel card } button ||
            !card.Children.OfType<TextBlock>().Any(label => label.Text == HistoryStore.DraftLabel))
            return false;

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        return window.HasDrawing;
    }

    private sealed class AutosaveTestHost(string directory) : IInkHost
    {
        public InkSettings Settings { get; } = new();
        public string SaveFolder => directory;
        public void SaveSoon() { }
    }
}
