using System.Windows.Threading;
using MarzInk.Core;
using MarzInk.Shell;
using MarzInk.UI;

namespace MarzInk;

/// <summary>
/// Owns what lives for the whole run: the settings, the global shortcut, the tray icon and the open Draw on screen
/// window (at most one).
/// </summary>
public sealed class InkHost : IDisposable
{
    private readonly SettingsStore store;
    private readonly DispatcherTimer saveTimer;
    private readonly GlobalHotkey hotkey;
    private readonly TrayIcon tray;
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
        tray = new TrayIcon(this, exit);
    }

    public InkSettings Settings { get; }

    /// <summary>The first time MarzInk runs: one small card with the shortcut. Never again on its own.</summary>
    public void WelcomeOnce()
    {
        if (Settings.Welcomed) return;
        Settings.Welcomed = true;
        SaveSoon();
        new WelcomeWindow(HotkeyProblem == null ? Settings.InkHotkey : "", ShowInk).Show();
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

    private void ApplyHotkey()
    {
        HotkeyProblem = null;
        if (Settings.InkHotkey.Length == 0) { hotkey.Set(null, out _); return; }
        if (!Hotkey.TryParse(Settings.InkHotkey, out var key)) { HotkeyProblem = "not a valid shortcut"; hotkey.Set(null, out _); return; }
        if (!hotkey.Set(key, out var error))
        {
            HotkeyProblem = error;
            Log.Warn($"Shortcut {Settings.InkHotkey} not registered: {error}");
        }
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
        tray.Dispose();
    }
}
