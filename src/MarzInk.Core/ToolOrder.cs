namespace MarzInk.Core;

/// <summary>
/// The numbered tools on Draw on screen's bar, in the order the user dragged them into. The number keys follow that
/// order: the first tool is 1, the second 2, and so on.
/// </summary>
public static class ToolOrder
{
    /// <summary>The tools that have a number, as they come out of the box: the drawing tools first, then the shapes.</summary>
    public static readonly InkTool[] Default = { InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Candles, InkTool.Text, InkTool.Frame, InkTool.Balloon, InkTool.Note };

    /// <summary>The out-of-the-box order before the bar was grouped (7 Dec 2026). A saved copy of it is read as the new default.</summary>
    public static readonly InkTool[] OldDefault = { InkTool.Frame, InkTool.Balloon, InkTool.Arrow, InkTool.Note, InkTool.Pen, InkTool.Highlighter, InkTool.Text };

    /// <summary>The bar's two groups of numbered tools: what draws (pen, highlighter, arrow, candles, text, line) and the shapes (frame, bubble, circle, steps, note).</summary>
    public static bool Draws(InkTool tool) => tool is InkTool.Pen or InkTool.Highlighter or InkTool.Arrow or InkTool.PathArrow or InkTool.Candles or InkTool.Text or InkTool.Line;

    /// <summary>Every tool that can sit on the bar, as the More menu lists them: the drawing tools, then the shapes.</summary>
    public static readonly InkTool[] Catalog =
    {
        InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.PathArrow, InkTool.Candles, InkTool.Text, InkTool.Line,
        InkTool.Frame, InkTool.Balloon, InkTool.PathBubble, InkTool.Circle, InkTool.Steps, InkTool.Note,
    };

    /// <summary>The bar of a new user: a short one (his rule, 9 Dec 2026: only favorites on the bar). The rest wait in More.</summary>
    public static readonly InkTool[] NewUserBar = { InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Text, InkTool.Frame, InkTool.Balloon, InkTool.Circle };

    /// <summary>How many of <see cref="NewUserBar"/> sit in the first group (pen, highlighter, arrow, text).</summary>
    public const int NewUserFirst = 4;

    /// <summary>Tools that came after favorites: a saved bar that has never seen them gets them in More, not on the bar.</summary>
    public static readonly InkTool[] StartInMore = { InkTool.Line, InkTool.Steps, InkTool.PathArrow, InkTool.PathBubble };

    /// <summary>
    /// The bar with favorites: its tools in order, how many sit in the first group, and the tools kept in More.
    /// <paramref name="inMore"/> null is a bar saved before favorites (every numbered tool on it, see <see cref="Layout(IEnumerable{string}?)"/>).
    /// Unknown names and repeats are dropped; a tool on both lists stays on the bar; a tool on neither goes to More when it
    /// is one of <see cref="StartInMore"/>, otherwise to the end of the bar. The bar always keeps one tool; a group may be
    /// empty (its well hides).
    /// </summary>
    public static (InkTool[] Order, int First, InkTool[] More) Arrange(IEnumerable<string>? saved, IEnumerable<string>? inMore)
    {
        if (inMore == null)
        {
            var (o, f) = Layout(saved);
            return (o, f, Catalog.Where(t => !o.Contains(t)).ToArray());
        }
        var names = (saved ?? Array.Empty<string>()).ToList();
        int cut = names.IndexOf(Break);
        var order = new List<InkTool>();
        int first = 0;
        for (int i = 0; i < names.Count; i++)
        {
            if (i == cut) { first = order.Count; continue; }
            if (Enum.TryParse<InkTool>(names[i], ignoreCase: true, out var t) && Catalog.Contains(t) && !order.Contains(t)) order.Add(t);
        }
        if (cut < 0)
        {
            bool drawFirst = order.Count == 0 || Draws(order[0]);
            order = order.Where(t => Draws(t) == drawFirst).Concat(order.Where(t => Draws(t) != drawFirst)).ToList();
            first = order.TakeWhile(t => Draws(t) == drawFirst).Count();
        }
        var more = new List<InkTool>();
        foreach (var n in inMore)
            if (Enum.TryParse<InkTool>(n, ignoreCase: true, out var t) && Catalog.Contains(t) && !order.Contains(t) && !more.Contains(t)) more.Add(t);
        foreach (var t in Catalog)
        {
            if (order.Contains(t) || more.Contains(t)) continue;
            if (StartInMore.Contains(t)) more.Add(t);
            else order.Add(t);
        }
        if (order.Count == 0)
        {
            more.Remove(InkTool.Pen);
            order.Add(InkTool.Pen);
            first = 1;
        }
        return (order.ToArray(), Math.Clamp(first, 0, order.Count), Catalog.Where(more.Contains).ToArray());
    }

    /// <summary>The bar with <paramref name="tool"/> added (at the end of its kind's group) or taken off; the bar never goes empty.</summary>
    public static (InkTool[] Order, int First) Toggle(IReadOnlyList<InkTool> order, int first, InkTool tool)
    {
        var list = order.ToList();
        int at = list.IndexOf(tool);
        if (at >= 0)
        {
            if (list.Count == 1) return (list.ToArray(), first);
            list.RemoveAt(at);
            return (list.ToArray(), at < first ? first - 1 : first);
        }
        if (!Catalog.Contains(tool)) return (list.ToArray(), first);
        // A drawing tool joins the group that holds the drawing tools (the first one when neither does); a shape the other.
        bool drawGroupFirst = list.Take(first).Any(Draws) || !list.Skip(first).Any(Draws);
        bool intoFirst = Draws(tool) == drawGroupFirst;
        if (intoFirst)
        {
            list.Insert(first, tool);
            return (list.ToArray(), first + 1);
        }
        list.Add(tool);
        return (list.ToArray(), first);
    }

    /// <summary>Between the two groups in a saved order: the tools before it sit in the first well, the rest in the second.</summary>
    public const string Break = "|";

    /// <summary>
    /// A saved order made safe, with how many tools sit in the first group. Unknown names and repeats are dropped and any
    /// numbered tool missing is added at the end, so there are always all of them; each group keeps at least one tool.
    /// An order saved without a <see cref="Break"/> (before tools could move between groups) is split by kind: the
    /// group of the first tool, then the other; the old out-of-the-box order becomes the new default.
    /// </summary>
    public static (InkTool[] Order, int First) Layout(IEnumerable<string>? saved)
    {
        var names = (saved ?? Array.Empty<string>()).ToList();
        int cut = names.IndexOf(Break);
        var order = new List<InkTool>();
        int first = 0;
        for (int i = 0; i < names.Count; i++)
        {
            if (i == cut) { first = order.Count; continue; }
            if (Enum.TryParse<InkTool>(names[i], ignoreCase: true, out var t) && Default.Contains(t) && !order.Contains(t))
                order.Add(t);
        }
        if (cut < 0) first = order.Count;
        // The candle pen came after (7 Dec 2026): an order saved before it gets it right after the arrow, in the arrow's group.
        bool newCandles = !order.Contains(InkTool.Candles);
        foreach (var t in Default)
            if (t != InkTool.Candles && !order.Contains(t)) order.Add(t);
        if (cut < 0 && order.SequenceEqual(OldDefault)) return (Default.ToArray(), DefaultFirst);
        if (newCandles)
        {
            int arrow = order.IndexOf(InkTool.Arrow);
            order.Insert(arrow + 1, InkTool.Candles);
            if (cut >= 0 && arrow < first) first++;
        }
        if (cut < 0)
        {
            bool drawFirst = Draws(order[0]);
            var grouped = order.Where(t => Draws(t) == drawFirst).Concat(order.Where(t => Draws(t) != drawFirst)).ToArray();
            return (grouped, grouped.TakeWhile(t => Draws(t) == drawFirst).Count());
        }
        return (order.ToArray(), Math.Clamp(first, 1, order.Count - 1));
    }

    /// <summary>How many tools the first group holds out of the box (pen, highlighter, arrow, candles, text).</summary>
    public const int DefaultFirst = 5;

    /// <summary>The order of a saved list (see <see cref="Layout"/>), without its split.</summary>
    public static InkTool[] Normalize(IEnumerable<string>? saved) => Layout(saved).Order;

    /// <summary>The order to save, with the <see cref="Break"/> after the first <paramref name="first"/> tools.</summary>
    public static List<string> Names(IEnumerable<InkTool> order, int first)
    {
        var names = Names(order);
        names.Insert(Math.Clamp(first, 0, names.Count), Break);
        return names;
    }

    /// <summary>The two groups swapped: the second group's tools come first and take the first numbers.</summary>
    public static (InkTool[] Order, int First) SwapGroups(IReadOnlyList<InkTool> order, int first) =>
        (order.Skip(first).Concat(order.Take(first)).ToArray(), order.Count - first);

    public static List<string> Names(IEnumerable<InkTool> order) => order.Select(t => t.ToString()).ToList();

    /// <summary>The tool on number key <paramref name="number"/> (1 to 9), or null.</summary>
    public static InkTool? At(IReadOnlyList<InkTool> order, int number) =>
        number >= 1 && number <= Math.Min(order.Count, MaxNumber) ? order[number - 1] : null;

    /// <summary>The highest number key: 1 to 9 for the first nine tools on the bar.</summary>
    public const int MaxNumber = 9;

    /// <summary>The number key of <paramref name="tool"/>, or null when it has none.</summary>
    public static int? NumberOf(IReadOnlyList<InkTool> order, InkTool tool)
    {
        for (int i = 0; i < order.Count && i < MaxNumber; i++) if (order[i] == tool) return i + 1;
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

    /// <summary>The one word under a tool's icon on the bar.</summary>
    public static string Label(InkTool tool) => tool switch
    {
        InkTool.Balloon => "Bubble",
        InkTool.Note => "Note",
        InkTool.Highlighter => "Marker",
        InkTool.Select => "Area",
        InkTool.Pick => "Color",
        InkTool.Steps => "Steps",
        InkTool.PathArrow => "Path",
        InkTool.PathBubble => "Tail",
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
        InkTool.Candles => "Candles",
        InkTool.Select => "Copy an area",
        InkTool.Circle => "Circle",
        InkTool.Line => "Line",
        InkTool.Steps => "Numbered steps",
        InkTool.PathArrow => "Path arrow",
        InkTool.PathBubble => "Path bubble",
        _ => "Pick a color",
    };
}
