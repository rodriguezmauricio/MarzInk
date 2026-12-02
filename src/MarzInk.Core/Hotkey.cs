namespace MarzInk.Core;

/// <summary>Same values as Win32's MOD_* flags, so they go to RegisterHotKey as they are.</summary>
[Flags]
public enum HotkeyModifiers { None = 0, Alt = 1, Ctrl = 2, Shift = 4, Win = 8 }

/// <summary>A global keyboard shortcut like "Ctrl+Alt+Space". <see cref="VirtualKey"/> is a Win32 VK_ code.</summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int VirtualKey)
{
    /// <summary>
    /// Draw on screen's shortcut ("D" for draw, reachable with the left hand alone), and the ones the tray offers for it.
    /// Any other valid one can be typed into settings.json.
    /// </summary>
    public const string InkDefault = "Ctrl+Alt+D";
    public static readonly string[] InkPresets = { "Ctrl+Alt+D", "Ctrl+Alt+P", "Ctrl+Shift+F9" };

    /// <summary>
    /// The shortcuts to try, in order, when <paramref name="wanted"/> may be taken by another app: the wanted one, then
    /// the other presets. Empty when the user turned the shortcut off.
    /// </summary>
    public static IReadOnlyList<string> Candidates(string wanted) =>
        wanted.Trim().Length == 0 ? Array.Empty<string>()
        : new[] { Normalize(wanted, InkDefault) }.Concat(InkPresets).Distinct().ToList();

    private static readonly (string Name, int Vk)[] Named = { ("Space", 0x20), ("Left", 0x25), ("Up", 0x26), ("Right", 0x27), ("Down", 0x28) };

    /// <summary>A stored shortcut in canonical form: empty stays off, null or junk becomes <paramref name="fallback"/>.</summary>
    public static string Normalize(string? text, string fallback) =>
        text == null ? fallback
        : text.Trim().Length == 0 ? ""
        : TryParse(text, out var key) ? key.ToString() : fallback;

    /// <summary>
    /// Parses "Ctrl+Alt+Space", "win+shift+K", "Ctrl+Alt+F9"... The key is a letter, a digit, Space, an arrow or F1-F24, and
    /// Ctrl, Alt or Win must be part of it (Shift alone would swallow capital letters).
    /// </summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var mods = HotkeyModifiers.None;
        foreach (var p in parts[..^1])
        {
            var m = p.ToLowerInvariant() switch
            {
                "ctrl" or "control" => HotkeyModifiers.Ctrl,
                "alt" => HotkeyModifiers.Alt,
                "shift" => HotkeyModifiers.Shift,
                "win" or "windows" => HotkeyModifiers.Win,
                _ => HotkeyModifiers.None,
            };
            if (m == HotkeyModifiers.None || mods.HasFlag(m)) return false;
            mods |= m;
        }
        if ((mods & (HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Win)) == 0) return false;
        if (KeyCode(parts[^1]) is not { } vk) return false;
        hotkey = new Hotkey(mods, vk);
        return true;
    }

    private static int? KeyCode(string key)
    {
        foreach (var (name, vk) in Named)
            if (key.Equals(name, StringComparison.OrdinalIgnoreCase)) return vk;
        if (key.Length == 1 && char.IsAsciiLetterOrDigit(key[0])) return char.ToUpperInvariant(key[0]);
        if (key.Length is 2 or 3 && (key[0] is 'F' or 'f') && int.TryParse(key[1..], out int n) && n is >= 1 and <= 24) return 0x6F + n;
        return null;
    }

    /// <summary>Canonical text: modifiers in Ctrl, Alt, Shift, Win order.</summary>
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        int vk = VirtualKey;
        parts.Add(VirtualKey switch
        {
            0x20 or (>= 0x25 and <= 0x28) => Named.First(n => n.Vk == vk).Name,
            >= 0x70 and <= 0x87 => $"F{VirtualKey - 0x6F}",
            _ => ((char)VirtualKey).ToString(),
        });
        return string.Join("+", parts);
    }
}
