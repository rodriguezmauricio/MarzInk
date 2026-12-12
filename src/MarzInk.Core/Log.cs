namespace MarzInk.Core;

/// <summary>Tiny append-only log at %AppData%\MarzInk\logs\marzink.log (rolled at 1 MB).</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string? path;

    public static string FilePath => path ??= Init();

    /// <summary>Tests point this at a temp folder so they never write into the user's real log.</summary>
    public static string? DirectoryOverride { get; set; }

    private static string Init()
    {
        var dir = DirectoryOverride ?? Path.Combine(SettingsStore.DefaultDirectory, "logs");
        System.IO.Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "marzink.log");
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length > 1_000_000)
                File.Move(file, Path.Combine(dir, "marzink.old.log"), overwrite: true);
        }
        catch (IOException) { }
        return file;
    }

    public static void Debug(string message) => Write("DEBUG", message);
    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", ex == null ? message : $"{message}: {ex}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate) File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
        }
        catch { /* logging must never crash the app */ }
    }
}
