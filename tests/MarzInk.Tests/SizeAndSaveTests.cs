using MarzInk.Core;

namespace MarzInk.Tests;

public class SizeAndSaveTests
{
    [Fact]
    public void Medium_is_the_old_pen_and_sizes_grow()
    {
        Assert.Equal(ScreenInk.PenWidth, ScreenInk.PenWidthAt(ScreenInk.DefaultSize));
        Assert.True(ScreenInk.PenWidthAt(0) < ScreenInk.PenWidthAt(1));
        Assert.True(ScreenInk.PenWidthAt(1) < ScreenInk.PenWidthAt(2));
        Assert.True(ScreenInk.HighlighterWidthAt(0) < ScreenInk.HighlighterWidthAt(2));
    }

    [Fact]
    public void W_cycles_through_every_size_and_back()
    {
        int size = 0;
        var seen = new List<int>();
        for (int i = 0; i < ScreenInk.SizeNames.Length; i++) { seen.Add(size); size = ScreenInk.NextSize(size); }
        Assert.Equal(0, size);
        Assert.Equal(ScreenInk.SizeNames.Length, seen.Distinct().Count());
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(99, 2)]
    public void A_damaged_size_is_put_right(int stored, int expected)
    {
        Assert.Equal(expected, ScreenInk.ClampSize(stored));
        Assert.Equal(expected, InkSettings.Sanitize(new InkSettings { InkPenSize = stored }).InkPenSize);
    }

    [Fact]
    public void Saved_pictures_are_named_by_time_and_never_overwrite()
    {
        var when = new DateTime(2026, 12, 2, 13, 5, 22);
        var taken = new HashSet<string> { Path.Combine("pics", "MarzInk 2026-12-02 13.05.22.png"), Path.Combine("pics", "MarzInk 2026-12-02 13.05.22 (2).png") };
        Assert.Equal(Path.Combine("pics", "MarzInk 2026-12-02 13.05.22.png"), ScreenInk.SavePath("pics", when, _ => false));
        Assert.Equal(Path.Combine("pics", "MarzInk 2026-12-02 13.05.22 (3).png"), ScreenInk.SavePath("pics", when, taken.Contains));
    }

    [Fact]
    public void New_settings_have_not_welcomed_yet()
    {
        var s = new InkSettings();
        Assert.False(s.Welcomed);
        Assert.Equal(ScreenInk.DefaultSize, s.InkPenSize);
        Assert.Equal("", s.SaveFolder);
    }

    [Fact]
    public void A_saved_folder_reads_as_pictures_when_it_is_there()
    {
        Assert.Equal(@"Pictures\MarzInk", ScreenInk.FriendlyFolder(@"C:\Users\me\Pictures\MarzInk", @"C:\Users\me\Pictures"));
        Assert.Equal("Pictures", ScreenInk.FriendlyFolder(@"C:\Users\me\Pictures\", @"C:\Users\me\Pictures"));
        Assert.Equal(@"D:\Shots", ScreenInk.FriendlyFolder(@"D:\Shots", @"C:\Users\me\Pictures"));
        Assert.Equal(@"C:\Users\me\PicturesOld", ScreenInk.FriendlyFolder(@"C:\Users\me\PicturesOld", @"C:\Users\me\Pictures"));
    }

    [Fact]
    public void Every_copy_is_saved_unless_turned_off()
    {
        Assert.True(new InkSettings().InkSaveEveryCopy);
        var store = new SettingsStore(Path.Combine(Path.GetTempPath(), "marzink-test-" + Guid.NewGuid().ToString("N")));
        store.Save(new InkSettings { InkSaveEveryCopy = false });
        Assert.False(store.Load().InkSaveEveryCopy);
    }
}
