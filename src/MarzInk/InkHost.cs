using System.Windows.Threading;
using MarzInk.Core;
using MarzInk.Shell;
using MarzInk.UI;

namespace MarzInk;

/// <summary>
/// Owns what lives for the whole run: the settings, the global shortcut, the tray icon and the open Draw on screen
/// window (at most one).
/// </summary>
public sealed class InkHost : IInkHost, IDisposable
{
    private readonly SettingsStore store;
    private readonly DispatcherTimer saveTimer;
    private readonly GlobalHotkey hotkey;
    private readonly TrayIcon? tray;
    private readonly SnipShortcut snip;
    private InkWindow? ink;

    public InkHost(SettingsStore store, Action exit)
    {
        this.store = store;
        Settings = store.Load();
        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); SaveNow(); };
        hotkey = new GlobalHotkey();
        hotkey.Pressed += ShowInk;
        ApplyHotkey();
        snip = new SnipShortcut(ShowSnip);
        snip.Sync(Settings.SnipTakeover);
        tray = new TrayIcon(this, exit);
        if (pendingNotice is { } notice)
        {
            var parts = notice.Split('\n', 2);
            tray.Notify(parts[0], parts[1]);
        }
    }

    public InkSettings Settings { get; }

    /// <summary>The first time MarzInk runs: one small card with the shortcut. Never again on its own.</summary>
    public void WelcomeOnce()
    {
        if (Settings.Welcomed) return;
        Settings.Welcomed = true;
        SaveSoon();
        new WelcomeWindow(ActiveHotkey, ShowInk).Show();
    }

    /// <summary>Where Save puts pictures: the chosen folder, or Pictures\MarzInk.</summary>
    public string SaveFolder => Settings.SaveFolder.Length > 0
        ? Settings.SaveFolder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "MarzInk");

    /// <summary>Why the shortcut isn't working (another app owns it), or null.</summary>
    public string? HotkeyProblem { get; private set; }

    /// <summary>Saves a moment later, so a burst of changes writes the file once.</summary>
    public void SaveSoon()
    {
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void SaveNow()
    {
        try { store.Save(Settings); }
        catch (Exception ex) { Log.Error("Could not save settings", ex); }
    }

    public void SetInkHotkey(string text)
    {
        Settings.InkHotkey = text;
        ApplyHotkey();
        SaveSoon();
    }

    public string? Shortcut => Settings.InkHotkey;

    public string? SetShortcut(string text)
    {
        SetInkHotkey(text);
        if (text.Length == 0) return null;
        return ActiveHotkey == text ? null : $"{text} is taken by another app; {(ActiveHotkey.Length > 0 ? ActiveHotkey : "no shortcut")} works for now.";
    }

    /// <summary>The shortcut that works right now: the chosen one, or the next free preset when another app owns it. Empty: none.</summary>
    public string ActiveHotkey { get; private set; } = "";

    /// <summary>
    /// Registers the chosen shortcut. When another app already owns it (FenceCraft's own Draw on screen, for one), the
    /// next free preset is used for this run and the tray says so, so the shortcut never silently does nothing.
    /// </summary>
    private void ApplyHotkey()
    {
        HotkeyProblem = null;
        ActiveHotkey = "";
        var candidates = Hotkey.Candidates(Settings.InkHotkey);
        if (candidates.Count == 0) { hotkey.Set(null, out _); return; }
        string? firstError = null;
        foreach (var text in candidates)
        {
            if (!Hotkey.TryParse(text, out var key)) continue;
            if (hotkey.Set(key, out var error)) { ActiveHotkey = text; break; }
            firstError ??= error;
            Log.Warn($"Shortcut {text} not registered: {error}");
        }
        if (ActiveHotkey.Length == 0)
        {
            HotkeyProblem = firstError ?? "not a valid shortcut";
            Notify("The shortcut isn't working", $"Every shortcut MarzInk offers is taken. Click this icon to draw.");
        }
        else if (ActiveHotkey != candidates[0])
            Notify($"{candidates[0]} is taken by another app", $"MarzInk opens with {ActiveHotkey} for now. Right-click this icon to change it.");
    }

    private string? pendingNotice;

    private void Notify(string title, string text)
    {
        Log.Info($"Notice: {title}. {text}");
        if (tray != null) tray.Notify(title, text);
        else pendingNotice = title + "\n" + text;
    }

    /// <summary>Opens Draw on screen on the monitor with the pointer; pressed again while open, it goes to the window.</summary>
    public void ShowInk()
    {
        if (ink is { } open) { open.ShortcutPressedAgain(); return; }
        var w = new InkWindow(this);
        ink = w;
        w.Closed += (_, _) => { if (ink == w) ink = null; };
        try { w.Open(); }
        catch (Exception ex)
        {
            Log.Error("Draw on screen failed to open", ex);
            ink = null;
            w.Close();
        }
    }

    /// <summary>Win+Shift+S is MarzInk's when this is on (Settings or the tray). Returns why it couldn't take it, or null.</summary>
    public string? SnipTakeoverChanged()
    {
        snip.Sync(Settings.SnipTakeover);
        return snip.Problem;
    }

    /// <summary>Turns Win+Shift+S on or off (the tray's switch).</summary>
    public void SetSnipTakeover(bool on)
    {
        Settings.SnipTakeover = on;
        SaveSoon();
        if (SnipTakeoverChanged() is { } problem) Notify("Win+Shift+S stays with Windows", problem);
    }

    /// <summary>Win+Shift+S: the snip bar on a still of the screen. Ignored while the pen is already open.</summary>
    public void ShowSnip()
    {
        if (ink is { IsPutAway: true } away) away.Close(); // a put-away drawing goes to Recent; the snip opens
        if (ink != null) { Log.Info("Win+Shift+S: the pen is already open"); return; }
        var w = new InkWindow(this);
        ink = w;
        w.Closed += (_, _) => { if (ink == w) ink = null; };
        try { w.OpenSnip(); }
        catch (Exception ex)
        {
            Log.Error("Snip failed to open", ex);
            ink = null;
            w.Close();
        }
    }

    /// <summary>Opens a copy from the history, editable. Whatever is open now closes first (nothing on it is lost: it was not copied).</summary>
    public void OpenRecent(HistoryEntry entry)
    {
        ink?.Close();
        var w = new InkWindow(this);
        ink = w;
        w.Closed += (_, _) => { if (ink == w) ink = null; };
        try
        {
            if (!w.OpenFrom(entry)) { ink = null; w.Close(); Log.Warn($"History: {entry.Folder} could not be opened"); }
        }
        catch (Exception ex)
        {
            Log.Error("History: open failed", ex);
            ink = null;
            w.Close();
        }
    }

    public void Dispose()
    {
        if (saveTimer.IsEnabled) { saveTimer.Stop(); SaveNow(); }
        ink?.Close();
        hotkey.Dispose();
        snip.Dispose();
        tray?.Dispose();
    }
}
