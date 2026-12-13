using System.Windows;
using System.Windows.Input;

namespace MarzInk.UI;

/// <summary>What isn't obvious from the icons: how frames, bubbles and notes are typed in, moved and copied.</summary>
public partial class HelpWindow : Window
{
    private static HelpWindow? open;

    public HelpWindow()
    {
        InitializeComponent();
        Tips.ItemsSource = new (string, string)[]
        {
            ("Frame, bubble", "Drag to draw one, then type. Click it later to change the words."),
            ("Move, resize", "Drag the shape. Drag a frame's corner to resize it."),
            ("Remove one", "Hover it and click its ×."),
            ("Text", "Click and type: a back in the pen color grows with the words. Drag first to set the box size. The strip by it: title, B, I, U, line-up."),
            ("Arrow", "Drag from the tail to the point. Hold Shift to keep it straight."),
            ("Candles", "Drag a line: it turns into candlesticks that follow it (green up, red down). Made-up candles to explain an idea, not prices. Line size sets how wide they are. The menu by the colors: stamp a pattern (Hammer, Doji, Engulfing...) with a click, drag down to make it taller, or save your last candle line as a pattern of your own."),
            ("Edit an arrow", "Arrow tool on, press an arrow: drag its line to move it or an end to point it elsewhere. A color or line size then goes to it; Backspace removes it."),
            ("Colors", "With a frame or bubble on, a color paints its line and box. The words turn dark or light to read."),
            ("Draw over", "Hold Shift and press on a frame or bubble: you draw over it instead of moving it."),
            ("Numbers", "Numbers follow the bar: drag a tool to a new place, even into the other group. Right-click the bar to swap the two groups."),
            ("Use apps", "Hold Ctrl to click the apps under the drawing. The wheel always scrolls them."),
            ("Undo, redo", "Ctrl+Z takes back the last thing, Ctrl+Y or Ctrl+Shift+Z brings it again (or the arrows in the bar). Drawing something new ends the redo."),
            ("Closed by mistake?", "Open it again and press Ctrl+Z: the last drawing comes back (for 30 minutes)."),
            ("The bar", "Drag it by its dots; near an edge it snaps on. The arrow by the dots folds it. Settings: the slider icon."),
            ("Copy an area", "Drag a box: just that part is copied."),
            ("Save", "Saves a PNG in Pictures\\MarzInk and keeps drawing (every copy is saved there too; Settings can stop it). Right-click the bar: Open saved pictures, Open recent copies."),
            ("Copy all", "Ctrl+C: copies everything and closes. Ctrl+Enter (also while typing): copies, saves a PNG and closes. Both stay in Recent."),
            ("Recent", "Right-click the tray icon: your last 10 copies, still editable."),
        };
        Closed += (_, _) => open = null;
    }

    /// <summary>One help card at a time.</summary>
    public static void ShowOnce(Window? owner)
    {
        if (open != null) { open.Activate(); return; }
        open = new HelpWindow();
        open.Show();
        open.Activate();
    }

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        Close();
    }
}
