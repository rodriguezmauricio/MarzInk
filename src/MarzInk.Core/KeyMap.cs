namespace MarzInk.Core;

/// <summary>What a one-letter key does on Draw on screen's layer. Each can be given another letter in the settings.
/// Turning the bar has no key since 11 Dec 2026 (his pick: V turned it by accident); only the bar's right-click menu
/// turns it. A saved "Turn" letter is ignored.</summary>
public enum InkAction { Pen, Highlighter, Select, Pick, Balloon, Arrow, Note, Freeze, UseApps, LineSize, TextPlace, Color, Text, Eraser, Lock }

/// <summary>
/// The letter keys of Draw on screen: the usual ones, and the user's own. Every action keeps exactly one letter A to
/// Z, and no two actions share one: a letter taken twice, or not a letter, falls back to the usual key.
/// </summary>
public static class KeyMap
{
    public static readonly IReadOnlyDictionary<InkAction, char> Defaults = new Dictionary<InkAction, char>
    {
        [InkAction.Pen] = 'P', [InkAction.Highlighter] = 'H', [InkAction.Select] = 'S', [InkAction.Pick] = 'I',
        [InkAction.Balloon] = 'B', [InkAction.Arrow] = 'A', [InkAction.Note] = 'N', [InkAction.Freeze] = 'F',
        [InkAction.UseApps] = 'U', [InkAction.LineSize] = 'W', [InkAction.TextPlace] = 'T', [InkAction.Color] = 'C',
        [InkAction.Text] = 'X', [InkAction.Eraser] = 'E', [InkAction.Lock] = 'L',
    };

    /// <summary>
    /// The saved letters made safe: each valid, unshared letter is kept; the rest get their usual letter, or when that
    /// is taken by a kept one, the first free letter. Keys of the result are every action.
    /// </summary>
    public static Dictionary<InkAction, char> Normalize(IReadOnlyDictionary<string, string>? saved)
    {
        var result = new Dictionary<InkAction, char>();
        var wanted = new Dictionary<InkAction, char>();
        foreach (var (name, key) in saved ?? new Dictionary<string, string>())
            if (Enum.TryParse<InkAction>(name, ignoreCase: true, out var action) && Letter(key) is { } c) wanted[action] = c;
        // A letter asked for by two actions is kept by neither.
        var shared = wanted.Values.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var (action, c) in wanted)
            if (!shared.Contains(c)) result[action] = c;
        foreach (var action in Enum.GetValues<InkAction>())
        {
            if (result.ContainsKey(action)) continue;
            char usual = Defaults[action];
            result[action] = !result.ContainsValue(usual) ? usual : FreeLetter(result);
        }
        return result;
    }

    /// <summary>A letter no action has, preferring one that is nobody's usual key; there are always free ones (15 of 26 used).</summary>
    private static char FreeLetter(IReadOnlyDictionary<InkAction, char> taken)
    {
        var free = Enumerable.Range('A', 26).Select(i => (char)i).Where(c => !taken.Values.Contains(c)).ToList();
        return free.FirstOrDefault(c => !Defaults.Values.Contains(c), free[0]);
    }

    /// <summary>The letters as saved in settings.json: action name to letter.</summary>
    public static Dictionary<string, string> ToSaved(IReadOnlyDictionary<InkAction, char> map) =>
        map.ToDictionary(p => p.Key.ToString(), p => p.Value.ToString());

    /// <summary>The action on a letter, or null.</summary>
    public static InkAction? ActionOf(IReadOnlyDictionary<InkAction, char> map, char letter)
    {
        letter = char.ToUpperInvariant(letter);
        foreach (var (action, c) in map) if (c == letter) return action;
        return null;
    }

    /// <summary>
    /// The map with <paramref name="action"/> on <paramref name="letter"/>. An action that had that letter swaps to the
    /// old letter of <paramref name="action"/>, so nothing is ever left without a key.
    /// </summary>
    public static Dictionary<InkAction, char> Assign(IReadOnlyDictionary<InkAction, char> map, InkAction action, char letter)
    {
        var result = map.ToDictionary(p => p.Key, p => p.Value);
        letter = char.ToUpperInvariant(letter);
        if (letter is < 'A' or > 'Z') return result;
        if (ActionOf(result, letter) is { } other && other != action) result[other] = result[action];
        result[action] = letter;
        return result;
    }

    public static char? Letter(string? text) =>
        text is { } t && t.Trim() is { Length: 1 } s && char.ToUpperInvariant(s[0]) is >= 'A' and <= 'Z' and var c ? c : null;

    /// <summary>The name shown for an action in the settings.</summary>
    public static string Name(InkAction action) => action switch
    {
        InkAction.Pen => "Pen",
        InkAction.Highlighter => "Highlighter",
        InkAction.Select => "Copy an area",
        InkAction.Pick => "Pick a color",
        InkAction.Balloon => "Speech bubble",
        InkAction.Arrow => "Arrow",
        InkAction.Note => "Sticky note",
        InkAction.Freeze => "Freeze",
        InkAction.UseApps => "Use apps",
        InkAction.LineSize => "Line size",
        InkAction.TextPlace => "Where a frame's words go",
        InkAction.Color => "Frame and bubble color",
        InkAction.Text => "Text",
        InkAction.Eraser => "Eraser",
        _ => "Lock drawings",
    };
}
