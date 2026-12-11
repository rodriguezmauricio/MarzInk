using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class KeyMapTests
{
    [Fact]
    public void Nothing_saved_gives_the_usual_keys()
    {
        var map = KeyMap.Normalize(null);
        Assert.Equal(Enum.GetValues<InkAction>().Length, map.Count);
        Assert.Equal('P', map[InkAction.Pen]);
        Assert.Equal(InkAction.Pick, KeyMap.ActionOf(map, 'i'));
        Assert.Null(KeyMap.ActionOf(map, 'Z'));
    }

    [Fact]
    public void Own_letters_are_kept_and_bad_ones_fall_back()
    {
        var map = KeyMap.Normalize(new Dictionary<string, string> { ["Pen"] = "d", ["Arrow"] = "11", ["Nonsense"] = "Q" });
        Assert.Equal('D', map[InkAction.Pen]);
        Assert.Equal('A', map[InkAction.Arrow]);
        Assert.Equal(map.Count, map.Values.Distinct().Count());
    }

    [Fact]
    public void A_letter_asked_twice_goes_to_neither()
    {
        var map = KeyMap.Normalize(new Dictionary<string, string> { ["Pen"] = "Q", ["Note"] = "Q" });
        Assert.Equal('P', map[InkAction.Pen]);
        Assert.Equal('N', map[InkAction.Note]);
    }

    [Fact]
    public void A_usual_letter_taken_by_another_gets_a_free_one()
    {
        var map = KeyMap.Normalize(new Dictionary<string, string> { ["Note"] = "P" });
        Assert.Equal('P', map[InkAction.Note]);
        Assert.NotEqual('P', map[InkAction.Pen]);
        Assert.Equal(map.Count, map.Values.Distinct().Count());
    }

    [Fact]
    public void Assigning_a_taken_letter_swaps_the_two()
    {
        var map = KeyMap.Assign(KeyMap.Normalize(null), InkAction.Pen, 'h');
        Assert.Equal('H', map[InkAction.Pen]);
        Assert.Equal('P', map[InkAction.Highlighter]);
        Assert.Equal(map, KeyMap.Assign(map, InkAction.Pen, '5'));
    }

    [Fact]
    public void Settings_keep_safe_keys()
    {
        var s = InkSettings.Sanitize(new InkSettings { InkKeys = new() { ["Pen"] = "zz" } });
        Assert.Equal("P", s.InkKeys["Pen"]);
        Assert.Equal(Enum.GetValues<InkAction>().Length, s.InkKeys.Count);
    }

    [Fact]
    public void Lock_is_L_and_an_old_saved_map_gets_it_too()
    {
        Assert.Equal('L', KeyMap.Normalize(null)[InkAction.Lock]);
        // A settings file from before the lock lists every other action: the lock still gets its usual L.
        var old = KeyMap.ToSaved(KeyMap.Normalize(null));
        old.Remove("Lock");
        Assert.Equal('L', KeyMap.Normalize(old)[InkAction.Lock]);
    }

    [Fact]
    public void Lock_takes_a_free_letter_when_L_is_already_someone_elses()
    {
        var map = KeyMap.Normalize(new Dictionary<string, string> { ["Pen"] = "L" });
        Assert.Equal('L', map[InkAction.Pen]);
        Assert.NotEqual('L', map[InkAction.Lock]);
        Assert.Equal(map.Count, map.Values.Distinct().Count());
    }

    [Fact]
    public void No_key_turns_the_bar_and_a_saved_turn_letter_is_dropped()
    {
        Assert.DoesNotContain('V', KeyMap.Defaults.Values);
        var map = KeyMap.Normalize(new Dictionary<string, string> { ["Turn"] = "V", ["Pen"] = "P" });
        Assert.Null(KeyMap.ActionOf(map, 'V'));
        Assert.Equal('P', map[InkAction.Pen]);
    }
}
