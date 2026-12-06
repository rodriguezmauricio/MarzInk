namespace MarzInk.Core;

/// <summary>
/// The numbered tools on Draw on screen's bar, in the order the user dragged them into. The number keys follow that
/// order: the first tool is 1, the second 2, and so on.
/// </summary>
public static class ToolOrder
{
    /// <summary>The tools that have a number, as they come out of the box.</summary>
    public static readonly InkTool[] Default = { InkTool.Frame, InkTool.Balloon, InkTool.Arrow, InkTool.Note, InkTool.Pen, InkTool.Highlighter, InkTool.Text };

    /// <summary>
    /// A saved order made safe: unknown names and repeats are dropped, and any numbered tool missing is added at the
    /// end in its default place, so there are always all of them (a tool added later goes last).
    /// </summary>
    public static InkTool[] Normalize(IEnumerable<string>? saved)
    {
        var order = new List<InkTool>();
        foreach (var name in saved ?? Array.Empty<string>())
            if (Enum.TryParse<InkTool>(name, ignoreCase: true, out var t) && Default.Contains(t) && !order.Contains(t))
                order.Add(t);
        foreach (var t in Default)
            if (!order.Contains(t)) order.Add(t);
        return order.ToArray();
    }

    public static List<string> Names(IEnumerable<InkTool> order) => order.Select(t => t.ToString()).ToList();

    /// <summary>The tool on number key <paramref name="number"/> (1 to 7), or null.</summary>
    public static InkTool? At(IReadOnlyList<InkTool> order, int number) =>
        number >= 1 && number <= order.Count ? order[number - 1] : null;

    /// <summary>The number key of <paramref name="tool"/>, or null when it has none.</summary>
    public static int? NumberOf(IReadOnlyList<InkTool> order, InkTool tool)
    {
        for (int i = 0; i < order.Count; i++) if (order[i] == tool) return i + 1;
        return null;
    }

    /// <summary>The order with the tool at <paramref name="from"/> moved to <paramref name="to"/> (both 0-based, clamped).</summary>
    public static InkTool[] Move(IReadOnlyList<InkTool> order, int from, int to)
    {
        var list = order.ToList();
        if (from < 0 || from >= list.Count) return list.ToArray();
        var t = list[from];
        list.RemoveAt(from);
        list.Insert(Math.Clamp(to, 0, list.Count), t);
        return list.ToArray();
    }

    /// <summary>The name shown for a tool, in tooltips and the menu.</summary>
    public static string Name(InkTool tool) => tool switch
    {
        InkTool.Frame => "Frame",
        InkTool.Balloon => "Speech bubble",
        InkTool.Arrow => "Arrow",
        InkTool.Note => "Sticky note",
        InkTool.Pen => "Pen",
        InkTool.Highlighter => "Highlighter",
        InkTool.Text => "Text",
        InkTool.Select => "Copy an area",
        _ => "Pick a color",
    };
}
