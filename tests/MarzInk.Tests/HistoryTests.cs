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
