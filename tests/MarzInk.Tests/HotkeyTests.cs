using MarzInk.Core;

namespace MarzInk.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+Space", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20, "Ctrl+Alt+Space")]
    [InlineData(" alt + ctrl + space ", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20, "Ctrl+Alt+Space")]
    [InlineData("Win+Shift+k", HotkeyModifiers.Win | HotkeyModifiers.Shift, 'K', "Shift+Win+K")]
    [InlineData("Control+7", HotkeyModifiers.Ctrl, '7', "Ctrl+7")]
    [InlineData("Ctrl+Alt+F9", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x78, "Ctrl+Alt+F9")]
    [InlineData("Alt+F24", HotkeyModifiers.Alt, 0x87, "Alt+F24")]
    public void Parses_and_prints_canonically(string text, HotkeyModifiers mods, int vk, string canonical)
    {
        Assert.True(Hotkey.TryParse(text, out var key));
        Assert.Equal(new Hotkey(mods, vk), key);
        Assert.Equal(canonical, key.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Space")]            // no modifier
    [InlineData("Shift+A")]          // Shift alone would eat capitals
    [InlineData("Ctrl+Ctrl+A")]      // repeated modifier
    [InlineData("Ctrl+Hyper+A")]     // unknown modifier
    [InlineData("Ctrl+Alt+Enter")]   // unsupported key
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+Alt+")]
    public void Rejects_what_cant_be_registered(string? text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void Every_preset_parses() => Assert.All(Hotkey.InkPresets, p => Assert.True(Hotkey.TryParse(p, out _)));

    [Theory]
    [InlineData(null, "Ctrl+Alt+D")]
    [InlineData("  ", "")]                       // turned off stays off
    [InlineData("shift+ctrl+n", "Ctrl+Shift+N")]
    [InlineData("nonsense", "Ctrl+Alt+D")]
    public void Settings_keep_a_valid_shortcut(string? stored, string expected)
    {
        var s = InkSettings.Sanitize(new InkSettings { InkHotkey = stored! });
        Assert.Equal(expected, s.InkHotkey);
    }

    [Fact]
    public void Settings_round_trip_through_json()
    {
        var dir = Path.Combine(Path.GetTempPath(), "marzink-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            store.Save(new InkSettings { InkHotkey = "Ctrl+Alt+P", InkFrozen = true, InkTextPlace = TextPlace.Top, InkTextTone = 2 });
            var back = store.Load();
            Assert.Equal("Ctrl+Alt+P", back.InkHotkey);
            Assert.True(back.InkFrozen);
            Assert.Equal(TextPlace.Top, back.InkTextPlace);
            Assert.Equal(2, back.InkTextTone);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Broken_settings_file_falls_back_to_defaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), "marzink-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{ not json");
            Assert.Equal(Hotkey.InkDefault, new SettingsStore(dir).Load().InkHotkey);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_taken_shortcut_falls_back_to_the_other_presets_in_order()
    {
        Assert.Equal(new[] { "Ctrl+Alt+D", "Ctrl+Alt+P", "Ctrl+Shift+F9" }, Hotkey.Candidates("ctrl+alt+d"));
        Assert.Equal(new[] { "Ctrl+Alt+K", "Ctrl+Alt+D", "Ctrl+Alt+P", "Ctrl+Shift+F9" }, Hotkey.Candidates("Ctrl+Alt+K"));
        Assert.Empty(Hotkey.Candidates(""));
    }
}
