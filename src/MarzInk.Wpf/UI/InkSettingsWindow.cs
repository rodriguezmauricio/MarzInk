using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// The pen's settings, from the bar's gear: the shortcut that opens it, your own colors, and how the bar opens.
/// Every change applies at once and is saved; there is no OK button. Built in code, in the help card's look.
/// </summary>
internal sealed class InkSettingsWindow : Window
{
    private static InkSettingsWindow? open;
    private readonly InkWindow ink;
    private readonly IInkHost host;
    private readonly TextBlock shortcutNote;
    private readonly Button shortcutBox;
    private readonly List<(TextBox Box, Ellipse Dot)> colorRows = new();
    private bool recording;
    private InkAction? recordingKey;
    private readonly Dictionary<InkAction, Button> keyButtons = new();

    private InkSettingsWindow(InkWindow ink, IInkHost host)
    {
        this.ink = ink;
        this.host = host;
        Title = "MarzInk settings";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        FontFamily = InkFonts.Menu;
        Foreground = Theme.Cream;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        var stack = new StackPanel { Margin = new Thickness(32, 26, 32, 24), Width = 400 };
        var head = new DockPanel();
        var close = Small("Close", (_, _) => Close());
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        head.Children.Add(new TextBlock { Text = "Settings", FontFamily = InkFonts.Title, FontSize = 28, Foreground = Theme.Cream });
        stack.Children.Add(head);

        // The shortcut: click the box, press the keys.
        stack.Children.Add(Heading("Shortcut that opens MarzInk"));
        shortcutBox = new Button
        {
            Content = host.Shortcut is { Length: > 0 } k ? k : "None", HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 6, 14, 6), Background = Theme.Quiet, Foreground = Theme.Cream, BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand, IsEnabled = host.Shortcut != null, FontSize = 14,
        };
        shortcutBox.Click += (_, _) => StartRecording();
        stack.Children.Add(shortcutBox);
        shortcutNote = Note(host.Shortcut == null
            ? "This app keeps the shortcut in its own settings (tray icon, right-click)."
            : "Click it, then press the new keys with Ctrl or Alt. Esc cancels, Delete leaves no shortcut.");
        stack.Children.Add(shortcutNote);

        // Your own colors: Shift+1 to 6, the dots under the bar, frames and balloons.
        stack.Children.Add(Heading("Your colors (Shift+1 to 6)"));
        var colors = ScreenInk.ValidColors(host.Settings.InkColors);
        for (int i = 0; i < colors.Length; i++)
        {
            int index = i;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var dot = new Ellipse { Width = 18, Height = 18, Fill = BrushOf(colors[i]), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var box = new TextBox
            {
                Text = colors[i], Width = 96, FontSize = 14, Padding = new Thickness(6, 3, 6, 3), Background = Theme.Quiet,
                Foreground = Theme.Cream, CaretBrush = Theme.Cream, BorderThickness = new Thickness(0), FontFamily = new FontFamily("Consolas"),
            };
            box.TextChanged += (_, _) => ColorTyped(index);
            var dropper = new Button
            {
                Content = new InkGlyph { Icon = "Pick" }, Width = 30, Height = 28, Margin = new Thickness(8, 0, 0, 0), Background = Brushes.Transparent,
                Foreground = Theme.Cream, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, ToolTip = "Pick this color from the screen",
            };
            dropper.Click += (_, _) => PickFromScreen(box);
            row.Children.Add(new TextBlock { Text = $"{i + 1}", Width = 18, Foreground = Theme.Meta, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 });
            row.Children.Add(dot);
            row.Children.Add(box);
            row.Children.Add(dropper);
            colorRows.Add((box, dot));
            stack.Children.Add(row);
        }
        var reset = Small("Back to the usual colors", (_, _) =>
        {
            for (int i = 0; i < colorRows.Count; i++) colorRows[i].Box.Text = ScreenInk.DefaultColors[i];
        });
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        stack.Children.Add(reset);

        // The candle pen's two colors (his ask, 7 Dec 2026): up and down.
        stack.Children.Add(Heading("Candle colors"));
        TextBox CandleRow(string name, string hex, Action<string> keep)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var dot = new Rectangle { Width = 12, Height = 18, Fill = BrushOf(hex), Margin = new Thickness(3, 0, 13, 0), VerticalAlignment = VerticalAlignment.Center };
            var box = new TextBox
            {
                Text = hex, Width = 96, FontSize = 14, Padding = new Thickness(6, 3, 6, 3), Background = Theme.Quiet,
                Foreground = Theme.Cream, CaretBrush = Theme.Cream, BorderThickness = new Thickness(0), FontFamily = new FontFamily("Consolas"),
            };
            box.TextChanged += (_, _) =>
            {
                if (!ScreenInk.IsHex(box.Text)) { dot.Fill = Theme.Quiet; return; }
                dot.Fill = BrushOf(box.Text.Trim());
                keep(box.Text.Trim().ToUpperInvariant());
                Candles.UseColors(host.Settings.InkCandleUp, host.Settings.InkCandleDown);
                host.SaveSoon();
                ink.RedrawCandles();
            };
            var dropper = new Button
            {
                Content = new InkGlyph { Icon = "Pick" }, Width = 30, Height = 28, Margin = new Thickness(8, 0, 0, 0), Background = Brushes.Transparent,
                Foreground = Theme.Cream, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, ToolTip = "Pick this color from the screen",
            };
            dropper.Click += (_, _) => PickFromScreen(box);
            row.Children.Add(new TextBlock { Text = name, Width = 46, Foreground = Theme.Meta, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 });
            row.Children.Add(dot);
            row.Children.Add(box);
            row.Children.Add(dropper);
            stack.Children.Add(row);
            return box;
        }
        var upBox = CandleRow("Up", host.Settings.InkCandleUp, hex => host.Settings.InkCandleUp = hex);
        var downBox = CandleRow("Down", host.Settings.InkCandleDown, hex => host.Settings.InkCandleDown = hex);
        var resetCandles = Small("Back to green and red", (_, _) => { upBox.Text = Candles.DefaultUp; downBox.Text = Candles.DefaultDown; });
        resetCandles.HorizontalAlignment = HorizontalAlignment.Left;
        stack.Children.Add(resetCandles);

        // Moving averages over candle lines (his ask, 9 Dec 2026): on/off, length, exponential or simple, color.
        stack.Children.Add(Heading("Moving averages on candles"));
        void Changed()
        {
            host.Settings.InkCandleAverages = Averages.Sanitize(host.Settings.InkCandleAverages);
            Averages.Use(host.Settings.InkCandleAverages);
            host.SaveSoon();
            ink.RedrawCandles();
        }
        foreach (var spec in host.Settings.InkCandleAverages.ToList())
        {
            var avg = spec;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var on = new CheckBox { IsChecked = avg.On, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, ToolTip = "Show it" };
            on.Checked += (_, _) => { avg.On = true; Changed(); };
            on.Unchecked += (_, _) => { avg.On = false; Changed(); };
            var kind = Small(avg.Exponential ? "EMA" : "SMA", (_, _) => { });
            kind.Width = 52;
            kind.Margin = new Thickness(0);
            kind.ToolTip = "Exponential (EMA) or simple (SMA): click to switch";
            kind.Click += (_, _) => { avg.Exponential = !avg.Exponential; kind.Content = avg.Exponential ? "EMA" : "SMA"; Changed(); };
            var period = new TextBox
            {
                Text = $"{avg.Period}", Width = 52, FontSize = 14, Padding = new Thickness(6, 3, 6, 3), Background = Theme.Quiet,
                Foreground = Theme.Cream, CaretBrush = Theme.Cream, BorderThickness = new Thickness(0), FontFamily = new FontFamily("Consolas"),
                ToolTip = "How many candles it averages (2 to 200)",
            };
            period.LostFocus += (_, _) =>
            {
                if (int.TryParse(period.Text.Trim(), out var n)) avg.Period = Math.Clamp(n, 2, 200);
                period.Text = $"{avg.Period}";
                Changed();
            };
            var dot = new Rectangle { Width = 12, Height = 18, Fill = BrushOf(avg.Color), Margin = new Thickness(14, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var color = new TextBox
            {
                Text = avg.Color, Width = 96, FontSize = 14, Padding = new Thickness(6, 3, 6, 3), Background = Theme.Quiet,
                Foreground = Theme.Cream, CaretBrush = Theme.Cream, BorderThickness = new Thickness(0), FontFamily = new FontFamily("Consolas"),
            };
            color.TextChanged += (_, _) =>
            {
                if (!ScreenInk.IsHex(color.Text)) { dot.Fill = Theme.Quiet; return; }
                dot.Fill = BrushOf(color.Text.Trim());
                avg.Color = color.Text.Trim().ToUpperInvariant();
                Changed();
            };
            row.Children.Add(on);
            row.Children.Add(kind);
            row.Children.Add(period);
            row.Children.Add(dot);
            row.Children.Add(color);
            stack.Children.Add(row);
        }
        stack.Children.Add(Note("Over every candle line, from its first candle. Also on and off in the candle menu by the colors."));

        // His own candle patterns (saved from the pattern menu): rename or remove.
        stack.Children.Add(Heading("Your candle patterns"));
        var patternList = new StackPanel();
        stack.Children.Add(patternList);
        void ShowPatterns()
        {
            patternList.Children.Clear();
            var saved = host.Settings.InkCandlePatterns;
            if (saved.Count == 0)
            {
                patternList.Children.Add(Note("None yet. Draw a candle line, then the pattern menu by the colors: Save my last candle line as a pattern."));
                return;
            }
            foreach (var p in saved.ToList())
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
                var box = new TextBox
                {
                    Text = p.Name, Width = 200, FontSize = 14, Padding = new Thickness(6, 3, 6, 3), Background = Theme.Quiet,
                    Foreground = Theme.Cream, CaretBrush = Theme.Cream, BorderThickness = new Thickness(0),
                };
                box.LostFocus += (_, _) =>
                {
                    var name = box.Text.Trim();
                    if (name.Length == 0 || saved.Any(o => o != p && string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase))) { box.Text = p.Name; return; }
                    if (name == p.Name) return;
                    p.Name = name;
                    host.SaveSoon();
                };
                var remove = Small("Remove", (_, _) =>
                {
                    saved.Remove(p);
                    host.SaveSoon();
                    ShowPatterns();
                });
                row.Children.Add(box);
                row.Children.Add(remove);
                patternList.Children.Add(row);
            }
        }
        ShowPatterns();

        // Letter keys: click one, press a letter. A letter another tool had swaps with it.
        stack.Children.Add(Heading("Keys"));
        var grid = new UniformGrid { Columns = 2 };
        foreach (var action in Enum.GetValues<InkAction>())
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 12, 4) };
            var key = new Button
            {
                Width = 34, Height = 26, Background = Theme.Quiet, Foreground = Theme.Cream, BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand, FontSize = 13, FontFamily = new FontFamily("Consolas"), ToolTip = "Click, then press a letter",
            };
            var chosen = action;
            key.Click += (_, _) => StartKey(chosen);
            DockPanel.SetDock(key, Dock.Right);
            row.Children.Add(key);
            row.Children.Add(new TextBlock { Text = KeyMap.Name(action), FontSize = 13, Foreground = Theme.Cream, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            keyButtons[action] = key;
            grid.Children.Add(row);
        }
        stack.Children.Add(grid);
        ShowKeys();
        var resetKeys = Small("Back to the usual keys", (_, _) =>
        {
            host.Settings.InkKeys = KeyMap.ToSaved(KeyMap.Defaults);
            host.SaveSoon();
            ShowKeys();
            ink.KeysChanged();
        });
        resetKeys.HorizontalAlignment = HorizontalAlignment.Left;
        stack.Children.Add(resetKeys);
        stack.Children.Add(Note("Numbers 1 to 9 follow the tools' order on the bar (drag a tool to move it, even into the other group; More holds the rest). Ctrl+Z, Ctrl+Y, Ctrl+Shift+Z, Ctrl+C, Ctrl+Enter, Ctrl+S, Esc, Delete and Shift+Delete stay as they are."));

        // How the bar and the layer open.
        stack.Children.Add(Heading("The bar"));
        var presetRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var presetButton = Small(host.Settings.InkBarPreset ?? "Choose...", (_, _) => { });
        presetButton.MinWidth = 110;
        DockPanel.SetDock(presetButton, Dock.Right);
        presetButton.Click += (_, _) =>
        {
            var menu = ink.Toolbar.PresetPicker(presetButton);
            presetButton.ContextMenu = menu;
            menu.IsOpen = true;
        };
        presetRow.Children.Add(presetButton);
        presetRow.Children.Add(new TextBlock { Text = "Bar preset", FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        stack.Children.Add(presetRow);
        CheckBox? snapCheck = null;
        void PresetChanged()
        {
            presetButton.Content = host.Settings.InkBarPreset ?? "Choose...";
            if (snapCheck != null) snapCheck.IsChecked = host.Settings.InkHoldToSnap;
        }
        ink.Toolbar.BarChanged += PresetChanged;
        Closed += (_, _) => ink.Toolbar.BarChanged -= PresetChanged;
        stack.Children.Add(Check("Open the bar where I left it", host.Settings.InkBarRemember == true, on =>
        {
            host.Settings.InkBarRemember = on;
            host.SaveSoon();
        }));
        stack.Children.Add(Check("Bar on the left, standing up", host.Settings.InkToolbarVertical, on =>
        {
            if (ink.Toolbar.Vertical != on) ink.ToggleVertical();
        }));
        stack.Children.Add(Check("Words under the icons", host.Settings.InkBarLabels, on =>
        {
            host.Settings.InkBarLabels = on;
            host.SaveSoon();
            ink.Toolbar.ApplyLabels();
        }));
        snapCheck = Check("Hold the pen still to snap a rough line, circle or arrow clean", host.Settings.InkHoldToSnap, on =>
        {
            host.Settings.InkHoldToSnap = on;
            host.SaveSoon();
        });
        stack.Children.Add(snapCheck);
        stack.Children.Add(Check("Show recent drawings when it opens", host.Settings.InkShowRecent, on =>
        {
            host.Settings.InkShowRecent = on;
            host.SaveSoon();
        }));
        stack.Children.Add(Check("Win+Shift+S opens MarzInk instead of the Snipping Tool (hold S a second for the Snipping Tool)", host.Settings.SnipTakeover, on =>
        {
            host.Settings.SnipTakeover = on;
            host.SaveSoon();
            if (host.SnipTakeoverChanged() is { } problem) ink.Toolbar.SetStatus($"Win+Shift+S: {problem}");
        }));
        stack.Children.Add(Check("Save every copy as a PNG too", host.Settings.InkSaveEveryCopy, on =>
        {
            host.Settings.InkSaveEveryCopy = on;
            host.SaveSoon();
        }));
        stack.Children.Add(Check("Open frozen (a still of the screen)", host.Settings.InkFrozen, on =>
        {
            host.Settings.InkFrozen = on;
            host.SaveSoon();
        }));
        stack.Children.Add(Note("Drag a tool to change its number, even into the other group. Right-click the bar to swap the groups. Right-click the bar for every key."));

        var card = new Border
        {
            Margin = new Thickness(40, 24, 40, 64), CornerRadius = new CornerRadius(26), Background = new SolidColorBrush(Color.FromArgb(0xF5, 0x1C, 0x1E, 0x22)),
            BorderBrush = Theme.Rim, BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = stack, MaxHeight = Math.Max(240, SystemParameters.WorkArea.Height - 160),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
            Effect = new DropShadowEffect { BlurRadius = 80, ShadowDepth = 30, Direction = 270, Opacity = 0.65, Color = Colors.Black },
        };
        card.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is Border or StackPanel or TextBlock) DragMove(); };
        Content = card;
        PreviewKeyDown += Window_PreviewKeyDown;
        Closed += (_, _) => open = null;
    }

    /// <summary>One settings card at a time.</summary>
    public static void ShowOnce(InkWindow ink, IInkHost host)
    {
        if (open != null) { open.Activate(); return; }
        open = new InkSettingsWindow(ink, host);
        open.Show();
        open.Activate();
    }

    // ---------- Shortcut ----------

    private void StartRecording()
    {
        recording = true;
        shortcutBox.Content = "Press the keys...";
        shortcutBox.Background = Theme.ActiveFill;
        shortcutBox.Focus();
    }

    private void StopRecording(string shown)
    {
        recording = false;
        shortcutBox.Content = shown.Length > 0 ? shown : "None";
        shortcutBox.Background = Theme.Quiet;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (recordingKey != null)
        {
            e.Handled = true;
            KeyPressed(e.Key == Key.System ? e.SystemKey : e.Key); // Esc or any non-letter just stops waiting
            return;
        }
        if (!recording)
        {
            if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox) { Close(); e.Handled = true; }
            return;
        }
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape) { StopRecording(host.Shortcut ?? ""); return; }
        if (key is Key.Delete or Key.Back) { Apply(""); return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        var mods = HotkeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Ctrl;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= HotkeyModifiers.Win;
        if (!mods.HasFlag(HotkeyModifiers.Ctrl) && !mods.HasFlag(HotkeyModifiers.Alt) && !mods.HasFlag(HotkeyModifiers.Win))
        {
            shortcutNote.Text = "Use Ctrl, Alt or Win with the key, so typing never opens MarzInk.";
            return;
        }
        var text = new Hotkey(mods, KeyInterop.VirtualKeyFromKey(key)).ToString();
        if (!Hotkey.TryParse(text, out _))
        {
            shortcutNote.Text = $"{text} can't be a shortcut. Try a letter, a digit or F1 to F24.";
            return;
        }
        Apply(text);
    }

    private void Apply(string text)
    {
        var problem = host.SetShortcut(text);
        Log.Info($"Settings: shortcut {(text.Length > 0 ? text : "none")}{(problem != null ? $" ({problem})" : "")}");
        StopRecording(text);
        shortcutNote.Text = problem ?? (text.Length > 0 ? $"{text} opens MarzInk now." : "No shortcut: open MarzInk from the tray icon.");
    }

    // ---------- Letter keys ----------

    private void ShowKeys()
    {
        var map = KeyMap.Normalize(host.Settings.InkKeys);
        foreach (var (action, button) in keyButtons)
        {
            button.Content = map[action].ToString();
            button.Background = recordingKey == action ? Theme.ActiveFill : Theme.Quiet;
        }
    }

    private void StartKey(InkAction action)
    {
        recordingKey = action;
        ShowKeys();
        keyButtons[action].Content = "...";
    }

    /// <summary>A letter pressed while a key button waits: it goes to that action (swapping with whoever had it).</summary>
    private void KeyPressed(Key key)
    {
        var action = recordingKey!.Value;
        recordingKey = null;
        if (key is >= Key.A and <= Key.Z)
        {
            var map = KeyMap.Assign(KeyMap.Normalize(host.Settings.InkKeys), action, (char)('A' + (key - Key.A)));
            host.Settings.InkKeys = KeyMap.ToSaved(map);
            host.SaveSoon();
            Log.Info($"Settings: {action} on {map[action]}");
            ink.KeysChanged();
        }
        ShowKeys();
    }

    // ---------- Colors ----------

    private void ColorTyped(int index)
    {
        var (box, dot) = colorRows[index];
        if (!ScreenInk.IsHex(box.Text)) { dot.Fill = Theme.Quiet; return; }
        dot.Fill = BrushOf(box.Text.Trim());
        var colors = colorRows.Select(r => ScreenInk.IsHex(r.Box.Text) ? r.Box.Text.Trim().ToUpperInvariant() : "").ToList();
        host.Settings.InkColors = ScreenInk.ValidColors(colors).ToList();
        host.SaveSoon();
        ink.ColorsChanged();
    }

    /// <summary>The card steps aside, the pen's color picker takes the next click on the screen, and the card comes back with it.</summary>
    private void PickFromScreen(TextBox box)
    {
        Hide();
        ink.PickFor(hex =>
        {
            Show();
            Activate();
            box.Text = hex;
        }, () =>
        {
            if (!ink.IsVisible && !ink.PassThrough) { Close(); return; } // the pen closed: so does its settings card
            if (!IsVisible) { Show(); Activate(); }
        });
    }

    // ---------- Pieces ----------

    private static Brush BrushOf(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    private static TextBlock Heading(string text) =>
        new() { Text = text, FontSize = 15, Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0xEF, 0xE1)), Margin = new Thickness(0, 20, 0, 8) };

    private static TextBlock Note(string text) =>
        new() { Text = text, FontSize = 13, Foreground = Theme.Meta, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };

    private static Button Small(string text, RoutedEventHandler click)
    {
        var b = new Button
        {
            Content = text, Padding = new Thickness(10, 4, 10, 4), Background = Brushes.Transparent, Foreground = Theme.Meta,
            BorderThickness = new Thickness(0), Cursor = Cursors.Hand, FontSize = 13, Margin = new Thickness(0, 4, 0, 0),
        };
        b.Click += click;
        return b;
    }

    private static CheckBox Check(string text, bool on, Action<bool> changed)
    {
        var c = new CheckBox { Content = text, IsChecked = on, Foreground = Theme.Cream, FontSize = 14, Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand };
        c.Checked += (_, _) => changed(true);
        c.Unchecked += (_, _) => changed(false);
        return c;
    }
}
