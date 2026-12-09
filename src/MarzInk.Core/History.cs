using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarzInk.Core;

/// <summary>One arrow, as drawn: where it starts, where its head points, its color and line width.</summary>
public sealed record ArrowData(double X1, double Y1, double X2, double Y2, string Color, double Width);

/// <summary>
/// One circle, line or numbered step: for a circle the two corners of its box, for a line its ends, for a step its
/// centre (X1, Y1) and its number.
/// </summary>
public sealed record ShapeData(ShapeKind Kind, double X1, double Y1, double X2, double Y2, string Color, double Width, int Number = 0);

/// <summary>
/// One line drawn with the candle pen: its points (x, y, x, y...), the line width it was drawn at, its chart type
/// (<see cref="ChartKind"/> name; missing = candles) and its seed (missing = from the first point, as before).
/// </summary>
public sealed record CandleData(List<double> Points, double Width, string? Kind = null, uint? Seed = null);

/// <summary>One stamped candle pattern: its name and shape (four numbers a candle), where it sits (centre x, top y), its height and line width.</summary>
public sealed record PatternData(string Name, List<double> Values, double X, double Top, double Height, double Width, string? Kind = null);

/// <summary>
/// One balloon, frame or sticky note, enough to put it back and edit it: for a balloon the tip (X1, Y1) and the body's
/// corner (X2, Y2); for a frame the marked area's corners; for a note the card's corner; for a text its top left
/// (X1, Y1) and, when it has a box, the box's size (X2, Y2), with its <see cref="TextLook"/> and pen color (Paper).
/// </summary>
public sealed record NoteData(string Kind, double X1, double Y1, double X2, double Y2, string Text, string? TextColor = null,
    TextPlace Place = TextPlace.Bottom, int Paper = 0, string? Look = null, bool Boxed = false, List<double>? Path = null);

/// <summary>One path arrow: its points (x, y, x, y...) from the start to the head, its color and line width.</summary>
public sealed record PathData(List<double> Points, string Color, double Width);

/// <summary>What a copy held: the screen size it was drawn on (WPF units) and every arrow and note. Free-hand ink goes in its own file.</summary>
public sealed class SessionData
{
    public DateTime When { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public List<ArrowData> Arrows { get; set; } = new();
    public List<NoteData> Notes { get; set; } = new();
    public List<CandleData> Candles { get; set; } = new();
    public List<PatternData> Patterns { get; set; } = new();
    public List<ShapeData> Shapes { get; set; } = new();
    public List<PathData> PathArrows { get; set; } = new();
}

/// <summary>One saved copy in the history folder.</summary>
public sealed record HistoryEntry(string Folder, DateTime When)
{
    public string Background => Path.Combine(Folder, "background.png");
    public string Picture => Path.Combine(Folder, "picture.png");
    public string Thumbnail => Path.Combine(Folder, "thumb.png");
    public string Ink => Path.Combine(Folder, "ink.isf");
    public string Session => Path.Combine(Folder, "session.json");
}

/// <summary>
/// The last <see cref="Keep"/> copies, each in its own folder named by time, so any of them can be opened again and
/// edited. Older ones are deleted as new ones come.
/// </summary>
public sealed class HistoryStore
{
    public const int Keep = 10;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public HistoryStore(string? directory = null) =>
        Directory = directory ?? Path.Combine(SettingsStore.DefaultDirectory, "history");

    public string Directory { get; }

    /// <summary>A new, empty entry folder for a copy made at <paramref name="when"/>.</summary>
    public HistoryEntry Create(DateTime when)
    {
        var name = when.ToString("yyyyMMdd-HHmmss-fff");
        var folder = Path.Combine(Directory, name);
        for (int n = 2; System.IO.Directory.Exists(folder); n++) folder = Path.Combine(Directory, $"{name}-{n}");
        System.IO.Directory.CreateDirectory(folder);
        return new HistoryEntry(folder, when);
    }

    /// <summary>Complete entries (with a session file), newest first.</summary>
    public IReadOnlyList<HistoryEntry> List()
    {
        if (!System.IO.Directory.Exists(Directory)) return Array.Empty<HistoryEntry>();
        var entries = new List<HistoryEntry>();
        foreach (var folder in System.IO.Directory.GetDirectories(Directory))
        {
            var entry = new HistoryEntry(folder, DateTime.MinValue);
            if (!File.Exists(entry.Session)) continue;
            entries.Add(entry with { When = ReadSession(entry)?.When ?? File.GetLastWriteTime(entry.Session) });
        }
        return entries.OrderByDescending(e => e.When).ThenByDescending(e => e.Folder, StringComparer.Ordinal).ToList();
    }

    /// <summary>Deletes all but the newest <see cref="Keep"/> entries, and any folder left half-written.</summary>
    public void Prune()
    {
        if (!System.IO.Directory.Exists(Directory)) return;
        var keep = List().Take(Keep).Select(e => e.Folder).ToHashSet(StringComparer.Ordinal);
        foreach (var folder in System.IO.Directory.GetDirectories(Directory))
        {
            if (keep.Contains(folder)) continue;
            try { System.IO.Directory.Delete(folder, recursive: true); }
            catch (IOException ex) { Log.Warn($"History: could not delete {folder}: {ex.Message}"); }
            catch (UnauthorizedAccessException ex) { Log.Warn($"History: could not delete {folder}: {ex.Message}"); }
        }
    }

    public static void WriteSession(HistoryEntry entry, SessionData session) =>
        File.WriteAllText(entry.Session, JsonSerializer.Serialize(session, Json));

    public static SessionData? ReadSession(HistoryEntry entry)
    {
        try { return JsonSerializer.Deserialize<SessionData>(File.ReadAllText(entry.Session), Json); }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warn($"History: unreadable {entry.Session}: {ex.Message}");
            return null;
        }
    }

    /// <summary>"Today 14:05", "Yesterday 09:12" or "Mon 2 Dec 18:40", for the menu.</summary>
    public static string Label(DateTime when, DateTime now) =>
        when.Date == now.Date ? $"Today {when:HH:mm}"
        : when.Date == now.Date.AddDays(-1) ? $"Yesterday {when:HH:mm}"
        : $"{when:ddd d MMM HH:mm}";
}
