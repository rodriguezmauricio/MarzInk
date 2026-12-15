using MarzInk.Core;

namespace MarzInk.Tests;

public sealed class HistoryTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "marzink-history-" + Guid.NewGuid().ToString("N"));

    public HistoryTests() => Log.DirectoryOverride = Path.GetTempPath();

    public void Dispose()
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    private static SessionData Session(DateTime when) => new()
    {
        When = when, Width = 1920, Height = 1080,
        Arrows = { new ArrowData(10, 10, 200, 120, "#E5484D", 3.5) },
        Notes =
        {
            new NoteData("Frame", 100, 100, 400, 300, "Look here", "#F5EFE1", TextPlace.Top),
            new NoteData("Balloon", 50, 60, 120, 140, "Hi"),
            new NoteData("Sticky", 700, 80, 0, 0, "todo", Paper: 2),
        },
    };

    [Fact]
    public void A_session_comes_back_the_same()
    {
        var store = new HistoryStore(dir);
        var e = store.Create(new DateTime(2026, 12, 2, 14, 5, 0));
        HistoryStore.WriteSession(e, Session(e.When));
        var back = HistoryStore.ReadSession(e)!;
        Assert.Equal(1920, back.Width);
        Assert.Equal(Session(e.When).Arrows, back.Arrows);
        Assert.Equal(Session(e.When).Notes, back.Notes);
        Assert.Equal(TextPlace.Top, back.Notes[0].Place);
        Assert.False(back.Draft);
        Assert.False(back.Live);
        Assert.Equal(e.Ink, e.InkFor(back));
        Assert.Equal(e.Background, e.BackgroundFor(back));
    }

    [Fact]
    public void Free_caption_offsets_round_trip_and_old_history_has_no_offset()
    {
        var store = new HistoryStore(dir);
        var e = store.Create(DateTime.Now);
        var session = Session(e.When);
        session.Notes.Add(session.Notes[0] with { CapDX = -40.5, CapDY = 150 });
        HistoryStore.WriteSession(e, session);

        var notes = HistoryStore.ReadSession(e)!.Notes;
        Assert.Null(notes[0].CapDX);
        Assert.Null(notes[0].CapDY);
        Assert.Equal(-40.5, notes[3].CapDX);
        Assert.Equal(150d, notes[3].CapDY);
        using var saved = System.Text.Json.JsonDocument.Parse(File.ReadAllText(e.Session));
        var storedNotes = saved.RootElement.GetProperty("Notes");
        Assert.False(storedNotes[0].TryGetProperty("CapDX", out _));
        Assert.False(storedNotes[0].TryGetProperty("CapDY", out _));
        Assert.Equal(-40.5, storedNotes[3].GetProperty("CapDX").GetDouble());
    }

    [Fact]
    public void Only_the_newest_ten_stay_newest_first()
    {
        var store = new HistoryStore(dir);
        var start = new DateTime(2026, 12, 2, 9, 0, 0);
        for (int i = 0; i < 13; i++)
        {
            var e = store.Create(start.AddMinutes(i));
            HistoryStore.WriteSession(e, Session(e.When));
        }
        store.Prune();
        var list = store.List();
        Assert.Equal(HistoryStore.Keep, list.Count);
        Assert.Equal(start.AddMinutes(12), list[0].When);
        Assert.Equal(start.AddMinutes(3), list[^1].When);
        Assert.Equal(HistoryStore.Keep, Directory.GetDirectories(dir).Length);
    }

    [Fact]
    public void Half_written_entries_are_not_listed_and_get_cleaned()
    {
        var store = new HistoryStore(dir);
        store.Create(DateTime.Now); // no session file: the save was cut short
        Assert.Empty(store.List());
        store.Prune();
        Assert.Empty(Directory.GetDirectories(dir));
    }

    [Fact]
    public void Pruning_caps_drafts_and_preserves_unrelated_folders_and_files()
    {
        var store = new HistoryStore(dir);
        var start = new DateTime(2026, 12, 2, 9, 0, 0);
        Directory.CreateDirectory(Path.Combine(dir, "my-files"));
        File.WriteAllText(Path.Combine(dir, "my-files", "notes.txt"), "keep");
        for (int i = 0; i < 7; i++)
        {
            var copy = store.Create(start.AddMinutes(i));
            HistoryStore.WriteSession(copy, Session(copy.When));
        }
        for (int i = 7; i < 12; i++)
        {
            var draft = store.Create(start.AddMinutes(i));
            var session = Session(draft.When);
            session.Draft = true;
            HistoryStore.WriteSession(draft, session);
            File.WriteAllText(Path.Combine(draft.Folder, "notes.txt"), "keep");
        }

        store.Prune();

        Assert.Equal(7, store.List().Count(entry => !entry.Draft));
        Assert.Equal(3, store.List().Count(entry => entry.Draft));
        Assert.Equal(start.AddMinutes(11), store.NewestDraft(TimeSpan.FromMinutes(30), start.AddMinutes(41))!.When);
        Assert.Null(store.NewestDraft(TimeSpan.FromMinutes(30), start.AddMinutes(42)));
        Assert.Null(store.NewestDraft(TimeSpan.FromMinutes(30), start));
        Assert.Equal(6, Directory.GetFiles(dir, "notes.txt", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void Failed_replacement_never_changes_the_active_ink_or_background()
    {
        var store = new HistoryStore(dir);
        var entry = store.Create(DateTime.Now);
        var first = Session(entry.When);
        store.WriteDraft(entry, first, [0x11], stream => stream.WriteByte(0x22), stream => stream.WriteByte(0x33));
        Assert.Equal(new byte[] { 0x11 }, File.ReadAllBytes(entry.InkFor(first)));
        var second = Session(entry.When.AddSeconds(3));

        Assert.Throws<IOException>(() => store.WriteDraft(entry, second, [0x44],
            stream => { stream.WriteByte(0x55); throw new IOException("interrupted"); }, _ => { }));

        var saved = HistoryStore.ReadSession(entry)!;
        Assert.Equal(first.When, saved.When);
        Assert.Equal(first.InkSlot, saved.InkSlot);
        Assert.Equal(new byte[] { 0x11 }, File.ReadAllBytes(entry.InkFor(saved)));
        Assert.Equal(new byte[] { 0x22 }, File.ReadAllBytes(entry.BackgroundFor(saved)));
        Assert.Empty(Directory.GetFiles(entry.Folder, "*.tmp"));
    }

    [Fact]
    public void Later_frozen_drafts_reuse_the_background_and_require_it_to_exist()
    {
        var store = new HistoryStore(dir);
        var entry = store.Create(DateTime.Now);
        var first = Session(entry.When);
        store.WriteDraft(entry, first, [1], stream => stream.WriteByte(2), _ => { });
        var second = Session(entry.When.AddSeconds(2));
        store.WriteDraft(entry, second, [3], background: null, _ => { });
        Assert.Equal(first.BackgroundSlot, second.BackgroundSlot);
        Assert.NotEqual(first.InkSlot, second.InkSlot);

        File.Delete(entry.BackgroundFor(second));
        var failing = Session(entry.When.AddSeconds(3));
        Assert.Throws<IOException>(() => store.WriteDraft(entry, failing, [4], background: null, _ => { }));
        Assert.Equal(second.When, HistoryStore.ReadSession(entry)!.When);
        Assert.Equal(new byte[] { 3 }, File.ReadAllBytes(entry.InkFor(second)));
    }

    [Fact]
    public void A_copy_promotes_the_draft_in_place_after_all_canonical_files_are_ready()
    {
        var store = new HistoryStore(dir);
        var entry = store.Create(DateTime.Now);
        var draft = Session(entry.When);
        draft.Live = true;
        store.WriteDraft(entry, draft, [1], background: null, _ => { });
        var copy = Session(entry.When.AddSeconds(3));
        Assert.Throws<IOException>(() => store.WriteCopy(entry, copy, [2], _ => { }, _ => throw new IOException("interrupted"), _ => { }));
        Assert.True(Assert.Single(store.List()).Draft);
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(entry.InkFor(HistoryStore.ReadSession(entry)!)));

        store.WriteCopy(entry, copy, [2], stream => stream.WriteByte(9), _ => { }, _ => { });
        Assert.False(Assert.Single(store.List()).Draft);
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(entry.Ink));
        Assert.Equal(new byte[] { 9 }, File.ReadAllBytes(entry.Background));
        store.RemoveDraft(entry);
        Assert.Single(store.List());
    }

    [Fact]
    public void Two_copies_in_the_same_moment_get_their_own_folders()
    {
        var store = new HistoryStore(dir);
        var when = new DateTime(2026, 12, 2, 14, 5, 0);
        Assert.NotEqual(store.Create(when).Folder, store.Create(when).Folder);
    }

    [Fact]
    public void No_folder_yet_means_an_empty_list() => Assert.Empty(new HistoryStore(dir).List());

    [Theory]
    [InlineData(2026, 12, 2, 14, 5, "Today 14:05")]
    [InlineData(2026, 12, 1, 9, 12, "Yesterday 09:12")]
    public void Menu_labels_read_like_people_talk(int y, int m, int d, int h, int min, string expected) =>
        Assert.Equal(expected, HistoryStore.Label(new DateTime(y, m, d, h, min, 0), new DateTime(2026, 12, 2, 18, 0, 0)));
}
