using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
    TextPlace Place = TextPlace.Bottom, int Paper = 0, string? Look = null, bool Boxed = false, List<double>? Path = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? CapDX = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? CapDY = null);

/// <summary>One path arrow: its points (x, y, x, y...) from the start to the head, its color and line width.</summary>
public sealed record PathData(List<double> Points, string Color, double Width);

/// <summary>What a copy held: the screen size it was drawn on (WPF units) and every arrow and note. Free-hand ink goes in its own file.</summary>
public sealed class SessionData
{
    public DateTime When { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Draft { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Live { get; set; }
    // Alternate draft assets so a replacement session never refers to a partly replaced drawing.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? InkSlot { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BackgroundSlot { get; set; }
    public List<ArrowData> Arrows { get; set; } = new();
    public List<NoteData> Notes { get; set; } = new();
    public List<CandleData> Candles { get; set; } = new();
    public List<PatternData> Patterns { get; set; } = new();
    public List<ShapeData> Shapes { get; set; } = new();
    public List<PathData> PathArrows { get; set; } = new();
    public List<LinkData> Links { get; set; } = new();
}

/// <summary>One saved copy in the history folder.</summary>
public sealed record HistoryEntry(string Folder, DateTime When, bool Draft = false)
{
    public string Background => Path.Combine(Folder, "background.png");
    public string Picture => Path.Combine(Folder, "picture.png");
    public string Thumbnail => Path.Combine(Folder, "thumb.png");
    public string Ink => Path.Combine(Folder, "ink.isf");
    public string Session => Path.Combine(Folder, "session.json");
    public string InkFor(SessionData session) => session.InkSlot is 0 or 1 ? DraftInk(session.InkSlot.Value) : Ink;
    public string BackgroundFor(SessionData session) => session.BackgroundSlot is 0 or 1 ? DraftBackground(session.BackgroundSlot.Value) : Background;
    internal string DraftInk(int slot) => Path.Combine(Folder, $"ink-{slot}.isf");
    internal string DraftBackground(int slot) => Path.Combine(Folder, $"background-{slot}.png");
}

/// <summary>
/// The last <see cref="Keep"/> copies, each in its own folder named by time, so any of them can be opened again and
/// edited. Older ones are deleted as new ones come.
/// </summary>
public sealed class HistoryStore
{
    public const int Keep = 10;
    public const int KeepDrafts = 3;
    public const string DraftLabel = "Not copied";
    private const string EntryTime = "yyyyMMdd-HHmmss-fff";
    private const string TemporaryPrefix = ".marzink-";
    private static readonly string[] OwnedFiles =
        ["background.png", "picture.png", "thumb.png", "ink.isf", "session.json", "ink-0.isf", "ink-1.isf", "background-0.png", "background-1.png"];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private readonly string mutexName;

    public HistoryStore(string? directory = null)
    {
        Directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory ?? Path.Combine(SettingsStore.DefaultDirectory, "history")));
        string identity = OperatingSystem.IsWindows() ? Directory.ToUpperInvariant() : Directory;
        mutexName = "MarzInk.History." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
    }

    public string Directory { get; }

    /// <summary>Keeps file groups consistent across the Desktop pen and the standalone tray app.</summary>
    public T Access<T>(Func<T> action)
    {
        using var mutex = new Mutex(false, mutexName);
        try { mutex.WaitOne(); }
        catch (AbandonedMutexException) { } // the last completed session still points to its own assets
        try { return action(); }
        finally { mutex.ReleaseMutex(); }
    }

    /// <summary>A new, empty entry folder for a copy made at <paramref name="when"/>.</summary>
    public HistoryEntry Create(DateTime when)
    {
        var name = when.ToString(EntryTime, CultureInfo.InvariantCulture);
        var folder = Path.Combine(Directory, name);
        for (int n = 2; Path.Exists(folder); n++) folder = Path.Combine(Directory, $"{name}-{n.ToString(CultureInfo.InvariantCulture)}");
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
            if (!IsOwnedFolder(folder)) continue;
            var entry = new HistoryEntry(folder, DateTime.MinValue);
            if (!File.Exists(entry.Session)) continue;
            if (ReadSession(entry) is { } session) entries.Add(entry with { When = session.When, Draft = session.Draft });
        }
        return entries.OrderByDescending(e => e.When).ThenByDescending(e => e.Folder, StringComparer.Ordinal).ToList();
    }

    public HistoryEntry? NewestDraft(TimeSpan maxAge, DateTime now) =>
        List().FirstOrDefault(entry => entry.Draft && entry.When <= now && now - entry.When <= maxAge);

    /// <summary>Keep at most three drafts among the newest ten completed entries.</summary>
    public void Prune()
    {
        if (!System.IO.Directory.Exists(Directory)) return;
        int drafts = 0;
        var keep = List().Where(e => !e.Draft || ++drafts <= KeepDrafts).Take(Keep).Select(e => e.Folder).ToHashSet(StringComparer.Ordinal);
        foreach (var folder in System.IO.Directory.GetDirectories(Directory))
        {
            if (keep.Contains(folder) || !IsOwnedFolder(folder)) continue;
            // An unreadable completed session may be temporarily inaccessible. Keep it.
            var entry = new HistoryEntry(folder, default);
            if (File.Exists(entry.Session) && ReadSession(entry) == null) continue;
            RemoveOwnedFiles(folder);
        }
    }

    public void RemoveDraft(HistoryEntry entry)
    {
        if (IsOwnedFolder(entry.Folder) && ReadSession(entry) is { Draft: true }) RemoveOwnedFiles(entry.Folder);
    }

    private bool IsOwnedFolder(string folder)
    {
        var path = Path.GetFullPath(folder);
        if (!string.Equals(Path.GetDirectoryName(path), Directory, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return false;
        var name = Path.GetFileName(path);
        const int timeLength = 19;
        if (name.Length < timeLength || !DateTime.TryParseExact(name[..timeLength], EntryTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return false;
        if (name.Length > timeLength && (name[timeLength] != '-' || !int.TryParse(name.AsSpan(timeLength + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int suffix) || suffix < 2)) return false;
        return System.IO.Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
    }

    private static void RemoveOwnedFiles(string folder)
    {
        try
        {
            foreach (var path in System.IO.Directory.EnumerateFiles(folder))
            {
                string name = Path.GetFileName(path);
                if (OwnedFiles.Contains(name) || IsOwnedTemp(name)) File.Delete(path);
            }
            if (!System.IO.Directory.EnumerateFileSystemEntries(folder).Any()) System.IO.Directory.Delete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"History: could not clean {folder}: {ex.Message}");
        }
    }

    private static bool IsOwnedTemp(string name) =>
        name.Length == TemporaryPrefix.Length + 36 && name.StartsWith(TemporaryPrefix, StringComparison.Ordinal) &&
        name.EndsWith(".tmp", StringComparison.Ordinal) && Guid.TryParseExact(name[TemporaryPrefix.Length..^4], "N", out _);

    public static void WriteSession(HistoryEntry entry, SessionData session) =>
        WriteAtomic(entry.Session, stream => JsonSerializer.Serialize(stream, session, Json));

    /// <summary>Commit a new draft only once its editable assets are written completely.</summary>
    public void WriteDraft(HistoryEntry entry, SessionData session, byte[] ink, Action<Stream>? background, Action<Stream> thumbnail)
    {
        System.IO.Directory.CreateDirectory(entry.Folder);
        var previous = File.Exists(entry.Session) ? ReadSession(entry) : null;
        session.Draft = true;
        session.InkSlot = previous?.InkSlot == 0 ? 1 : 0;
        WriteAtomic(entry.InkFor(session), stream => stream.Write(ink));
        if (!session.Live)
        {
            if (background != null)
            {
                session.BackgroundSlot = previous?.BackgroundSlot == 0 ? 1 : 0;
                WriteAtomic(entry.BackgroundFor(session), background);
            }
            else if (previous is { Live: false } && File.Exists(entry.BackgroundFor(previous)))
                session.BackgroundSlot = previous.BackgroundSlot;
            else throw new IOException("The frozen draft has no saved background.");
        }
        WriteSession(entry, session);
        if (session.Live) CleanAssets(entry.DraftBackground(0), entry.DraftBackground(1));
        try { WriteAtomic(entry.Thumbnail, thumbnail); }
        catch (Exception ex)
        {
            Log.Warn($"History: could not update a draft thumbnail: {ex.Message}");
        }
    }

    public void WriteCopy(HistoryEntry entry, SessionData session, byte[] ink, Action<Stream> background, Action<Stream> picture, Action<Stream> thumbnail)
    {
        System.IO.Directory.CreateDirectory(entry.Folder);
        WriteAtomic(entry.Background, background);
        WriteAtomic(entry.Picture, picture);
        WriteAtomic(entry.Thumbnail, thumbnail);
        WriteAtomic(entry.Ink, stream => stream.Write(ink));
        WriteSession(entry, session);
        CleanAssets(entry.DraftInk(0), entry.DraftInk(1), entry.DraftBackground(0), entry.DraftBackground(1));
    }

    private void CleanAssets(params string[] paths)
    {
        try
        {
            if (!IsOwnedFolder(Path.GetDirectoryName(paths[0])!)) return;
            foreach (var path in paths) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"History: could not clean obsolete draft assets: {ex.Message}");
        }
    }

    private static void WriteAtomic(string path, Action<Stream> write)
    {
        var temp = Path.Combine(Path.GetDirectoryName(path)!, $"{TemporaryPrefix}{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    public static SessionData? ReadSession(HistoryEntry entry)
    {
        try
        {
            using var stream = new FileStream(entry.Session, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonSerializer.Deserialize<SessionData>(stream, Json);
        }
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
