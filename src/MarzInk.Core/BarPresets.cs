namespace MarzInk.Core;

public enum BarExtra { Select, Pick, Freeze, UseApps, Lock, Eraser, Redo, Clear, Size, Save, Settings }

public sealed record BarPreset(string Name, InkTool[] Tools, int First, string[] Colors, BarExtra[] Extras, int? PenSize, bool? HoldToSnap);

/// <summary>Bar layouts only: color slots and keyboard bindings keep their meaning.</summary>
public static class BarPresets
{
    public const string Custom = "Custom";

    public static readonly BarPreset Essential = new("Essential",
        [InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Text], 4,
        ["red", "yellow", "blue"], [BarExtra.Eraser], null, null);
    public static readonly BarPreset Teacher = new("Teacher",
        [InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Text, InkTool.Circle, InkTool.Steps], 4,
        ["red", "blue", "black"], [BarExtra.UseApps, BarExtra.Eraser, BarExtra.Clear], ScreenInk.NextSize(ScreenInk.DefaultSize), null);
    public static readonly BarPreset Trader = new("Trader",
        [InkTool.Line, InkTool.Arrow, InkTool.Candles, InkTool.Text, InkTool.Frame], 3,
        ["green", "red", "yellow"], [BarExtra.Freeze, BarExtra.Eraser, BarExtra.Save], null, true);
    public static readonly BarPreset Designer = new("Designer",
        [InkTool.Frame, InkTool.Balloon, InkTool.Arrow, InkTool.Steps, InkTool.Note, InkTool.Text], 3,
        ["red", "yellow", "black"], [BarExtra.Select, BarExtra.Pick, BarExtra.Lock, BarExtra.Save], null, null);
    public static readonly BarPreset Venuz = new("Venuz",
        [InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Circle], 4,
        ["red", "yellow", "cream"], [], null, null);

    public static IReadOnlyList<BarPreset> All { get; } = Array.AsReadOnly(new[] { Essential, Teacher, Trader, Designer, Venuz });

    public static BarPreset? ByName(string? name) => All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    private static readonly string[] ColorNames = ["red", "yellow", "green", "blue", "cream", "black"];

    public static int ColorIndex(string name) => Array.FindIndex(ColorNames, c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Writes the bar, and only the optional drawing choices named by the preset.</summary>
    public static void Apply(BarPreset p, InkSettings s)
    {
        s.InkToolOrder = ToolOrder.Names(p.Tools, p.First);
        s.InkToolsInMore = ToolOrder.Names(ToolOrder.Catalog.Except(p.Tools));
        s.InkBarColors = p.Colors.Select(ColorIndex).ToList();
        s.InkBarExtras = p.Extras.Select(e => e.ToString()).ToList();
        s.InkBarPreset = p.Name;
        if (p.PenSize is { } size) s.InkPenSize = size;
        if (p.HoldToSnap is { } snap) s.InkHoldToSnap = snap;
    }
}
