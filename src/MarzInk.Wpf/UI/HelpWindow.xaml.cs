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
            ("Arrow", "Drag from the tail to the point. Hold Shift to keep it straight."),
            ("Copy an area", "Drag a box: just that part is copied."),
            ("Save", "Saves a PNG in Pictures\\MarzInk and keeps drawing."),
            ("Copy all", "Copies everything and closes. It stays in Recent."),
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
