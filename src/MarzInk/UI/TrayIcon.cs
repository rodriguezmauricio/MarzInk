using System.Reflection;
using MarzInk.Core;
using WinForms = System.Windows.Forms;

namespace MarzInk.UI;

/// <summary>Notification-area icon: click to draw, right-click for the shortcut, the log and Quit.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon icon;
    private readonly System.Drawing.Icon trayImage;

    public TrayIcon(InkHost host, Action exit)
    {
        var menu = new WinForms.ContextMenuStrip { Font = new System.Drawing.Font("Segoe UI", 10f), Padding = new WinForms.Padding(4, 6, 4, 6) };

        var draw = new WinForms.ToolStripMenuItem("Draw on screen") { Font = new System.Drawing.Font("Segoe UI", 10f, System.Drawing.FontStyle.Bold) };
        draw.Click += (_, _) => host.ShowInk();
        menu.Items.Add(draw);
        var shortcut = new WinForms.ToolStripMenuItem("Shortcut");
        foreach (var preset in Hotkey.InkPresets.Append(""))
        {
            var item = new WinForms.ToolStripMenuItem(preset.Length == 0 ? "None" : preset) { Tag = preset };
            item.Click += (_, _) => host.SetInkHotkey(preset);
            shortcut.DropDownItems.Add(item);
        }
        menu.Items.Add(shortcut);
        var recent = new WinForms.ToolStripMenuItem("Recent");
        menu.Items.Add(recent);
        var vertical = new WinForms.ToolStripMenuItem("Toolbar on the left");
        vertical.Click += (_, _) => { host.Settings.InkToolbarVertical = !host.Settings.InkToolbarVertical; host.SaveSoon(); };
        menu.Items.Add(vertical);
        var snip = new WinForms.ToolStripMenuItem("Win+Shift+S opens MarzInk");
        snip.Click += (_, _) => host.SetSnipTakeover(!host.Settings.SnipTakeover);
        menu.Items.Add(snip);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Saved pictures", null, (_, _) => OpenFolder(host.SaveFolder));
        menu.Items.Add("Settings folder", null, (_, _) => OpenFolder(SettingsStore.DefaultDirectory));
        menu.Items.Add("Quit MarzInk", null, (_, _) => exit());

        menu.Opening += (_, _) =>
        {
            vertical.Checked = host.Settings.InkToolbarVertical;
            snip.Checked = host.Settings.SnipTakeover;
            FillRecent(recent, host);
            var key = host.Settings.InkHotkey;
            draw.ShortcutKeyDisplayString = host.ActiveHotkey.Length > 0 ? host.ActiveHotkey : null;
            shortcut.Text = host.HotkeyProblem != null ? $"Shortcut (not working: {host.HotkeyProblem})" : "Shortcut";
            foreach (WinForms.ToolStripMenuItem item in shortcut.DropDownItems)
                item.Checked = (string)item.Tag! == key;
        };

        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MarzInk.ico"))
            trayImage = stream != null
                ? new System.Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize)
                : System.Drawing.SystemIcons.Application;

        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
        icon = new WinForms.NotifyIcon
        {
            Icon = trayImage,
            Text = $"MarzInk {version}",
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) host.ShowInk(); };
    }

    /// <summary>The last copies, newest first, each with its picture: one click opens it again, editable.</summary>
    private void FillRecent(WinForms.ToolStripMenuItem menu, InkHost host)
    {
        foreach (WinForms.ToolStripItem old in menu.DropDownItems) old.Image?.Dispose();
        menu.DropDownItems.Clear();
        var entries = new HistoryStore().List();
        if (entries.Count == 0)
        {
            menu.DropDownItems.Add(new WinForms.ToolStripMenuItem("Nothing copied yet") { Enabled = false });
            return;
        }
        var now = DateTime.Now;
        foreach (var entry in entries.Take(HistoryStore.Keep))
        {
            string label = HistoryStore.Label(entry.When, now);
            if (entry.Draft) label += $" ({HistoryStore.DraftLabel})";
            var item = new WinForms.ToolStripMenuItem(label) { ImageScaling = WinForms.ToolStripItemImageScaling.None };
            try
            {
                if (File.Exists(entry.Thumbnail))
                    using (var full = System.Drawing.Image.FromFile(entry.Thumbnail))
                        item.Image = new System.Drawing.Bitmap(full, new System.Drawing.Size(96, Math.Max(1, full.Height * 96 / Math.Max(1, full.Width))));
            }
            catch (Exception ex) { Log.Warn($"History: no thumbnail for {entry.Folder}: {ex.Message}"); }
            var chosen = entry;
            item.Click += (_, _) => host.OpenRecent(chosen);
            menu.DropDownItems.Add(item);
        }
        menu.DropDownItems.Add(new WinForms.ToolStripSeparator());
        menu.DropDownItems.Add("Open history folder", null, (_, _) => OpenFolder(new HistoryStore().Directory));
    }

    private static void OpenFolder(string path)
    {
        try
        {
            System.IO.Directory.CreateDirectory(path);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Log.Warn($"Could not open {path}: {ex.Message}"); }
    }

    /// <summary>A Windows notification from the tray icon.</summary>
    public void Notify(string title, string text) => icon.ShowBalloonTip(6000, title, text, WinForms.ToolTipIcon.Info);

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        trayImage.Dispose();
    }
}
