namespace MarzInk.Core;

/// <summary>
/// The numbered tools on Draw on screen's bar, in the order the user dragged them into. The number keys follow that
/// order: the first tool is 1, the second 2, and so on.
/// </summary>
public static class ToolOrder
{
    /// <summary>The tools that have a number, as they come out of the box: the drawing tools first, then the shapes.</summary>
    public static readonly InkTool[] Default = { InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Text, InkTool.Frame, InkTool.Balloon, InkTool.Note };

    /// <summary>The out-of-the-box order before the bar was grouped (7 Dec 2026). A saved copy of it is read as the new default.</summary>
    public static readonly InkTool[] OldDefault = { InkTool.Frame, InkTool.Balloon, InkTool.Arrow, InkTool.Note, InkTool.Pen, InkTool.Highlighter, InkTool.Text };

    /// <summary>The bar's two groups of numbered tools: what draws (pen, highlighter, arrow, text) and the shapes (frame, bubble, note).</summary>
    public static bool Draws(InkTool tool) => tool is InkTool.Pen or InkTool.Highlighter or InkTool.Arrow or InkTool.Text;

    /// <summary>
    /// A saved order made safe: unknown names and repeats are dropped, and any numbered tool missing is added at the
    /// end in its default place, so there are always all of them (a tool added later goes last). Each group stays in one
    /// piece, as the bar shows them in two wells: the group of the first tool comes first, each keeps its own order. The old default
    /// order, saved before the groups, becomes the new default.
    /// </summary>
    public static InkTool[] Normalize(IEnumerable<string>? saved)
    {
        var order = new List<InkTool>();
        foreach (var name in saved ?? Array.Empty<string>())
            if (Enum.TryParse<InkTool>(name, ignoreCase: true, out var t) && Default.Contains(t) && !order.Contains(t))
                order.Add(t);
        foreach (var t in Default)
            if (!order.Contains(t)) order.Add(t);
        if (order.SequenceEqual(OldDefault)) return Default.ToArray();
        bool drawFirst = Draws(order[0]);
        return order.Where(t => Draws(t) == drawFirst).Concat(order.Where(t => Draws(t) != drawFirst)).ToArray();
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

    /// <summary>The order with the two groups swapped (the shapes before the drawing tools, or back), each in its own order.</summary>
    public static InkTool[] SwapGroups(IReadOnlyList<InkTool> order)
    {
        var first = Draws(order[0]);
        return order.Where(t => Draws(t) != first).Concat(order.Where(t => Draws(t) == first)).ToArray();
    }

    /// <summary>The one word under a tool's icon on the bar.</summary>
    public static string Label(InkTool tool) => tool switch
    {
        InkTool.Balloon => "Bubble",
        InkTool.Note => "Note",
        InkTool.Highlighter => "Marker",
        InkTool.Select => "Area",
        InkTool.Pick => "Color",
        _ => Name(tool),
    };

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
