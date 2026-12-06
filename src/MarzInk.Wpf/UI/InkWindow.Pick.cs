using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;

namespace MarzInk.UI;

/// <summary>
/// Draw on screen's "Pick color": a zoom box that follows the pointer, and a click that copies the color under it.
/// Both read the same pixels: from the still copy when frozen; live, from the screen with this layer left out of
/// captures for as long as the tool is on. The layer never hides for it, so the app underneath gets no pointer and
/// keeps its resting colors.
/// </summary>
public partial class InkWindow
{
    private const double LoupeGap = 24;
    private bool pickPressed, leftOut; // the button went down here; this layer is out of screen captures
    private Point loupeAt;
    private WriteableBitmap? loupePicture;
    private DispatcherTimer? loupeTimer;
    private long copiedUntil;
    private string copiedNote = "";

    internal bool LoupeShown => Loupe.Visibility == Visibility.Visible;
    internal string LoupeCode => LoupeHex.Text;
    internal string LoupeMessage => LoupeNote.Text;
    internal Color LoupeColor => (LoupeSwatch.Background as SolidColorBrush)?.Color ?? Colors.Transparent;
    internal Rect LoupeBounds => new(Canvas.GetLeft(Loupe), Canvas.GetTop(Loupe), Loupe.DesiredSize.Width, Loupe.DesiredSize.Height);

    /// <summary>For the ink self-test: the zoom box's own drawing, which a real pointer over the layer can't move away.</summary>
    internal BitmapSource DrawLoupe()
    {
        UpdateLayout();
        var size = Loupe.RenderSize;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawRectangle(new VisualBrush(Loupe), null, new Rect(size));
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(visual);
        return bmp;
    }

    /// <summary>The tool or the mode changed: this layer is out of screen captures only while picking on the live screen.</summary>
    private void UpdatePicking()
    {
        pickPressed = false;
        if (tool != InkTool.Pick) HideLoupe();
        bool want = tool == InkTool.Pick && !IsFrozen;
        if (want == leftOut) return;
        if (SetWindowDisplayAffinity(Handle, want ? WDA_EXCLUDEFROMCAPTURE : WDA_NONE)) leftOut = want;
        else Log.Warn($"Draw on screen: could not {(want ? "leave the ink out of captures" : "put the ink back into captures")}");
    }

    private void PickLayer_MouseMove(object sender, MouseEventArgs e) => MoveLoupe(e.GetPosition(PickLayer));

    private void PickLayer_MouseLeave(object sender, MouseEventArgs e) => HideLoupe();

    /// <summary>
    /// The pointer is at <paramref name="at"/>: the zoom box goes beside it. Its pixels are read on a timer, at most
    /// once a frame however fast the mouse reports, which also follows a video playing under a still pointer.
    /// </summary>
    internal void MoveLoupe(Point at)
    {
        // Live with the ink still in captures (Windows refused): the box would show the ink instead of what's under it.
        if (!IsFrozen && !leftOut) return;
        loupeAt = at;
        bool appearing = !LoupeShown;
        Loupe.Visibility = Visibility.Visible;
        if (appearing) RefreshLoupe();
        Loupe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var (x, y) = ScreenInk.LoupeSpot(at.X, at.Y, Loupe.DesiredSize.Width, Loupe.DesiredSize.Height,
            LayerSize.Width, LayerSize.Height, LoupeGap);
        Canvas.SetLeft(Loupe, x);
        Canvas.SetTop(Loupe, y);
        if (loupeTimer == null)
        {
            loupeTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            loupeTimer.Tick += (_, _) => RefreshLoupe();
        }
        loupeTimer.Start();
    }

    /// <summary>Reads the pixels around the pointer into the zoom box.</summary>
    internal void RefreshLoupe()
    {
        if (!LoupeShown) return;
        var (x, y) = ScreenInk.PixelAt(loupeAt.X, loupeAt.Y, scale, screen.Width, screen.Height);
        byte[] px;
        try { px = PixelsAround(x, y); }
        catch (Exception ex)
        {
            Log.Warn($"Draw on screen: couldn't read the screen for the zoom box ({ex.Message})");
            HideLoupe();
            return;
        }
        const int n = ScreenInk.LoupePixels;
        if (loupePicture == null)
        {
            loupePicture = new WriteableBitmap(n, n, 96, 96, PixelFormats.Bgr32, null);
            LoupeImage.Source = loupePicture;
        }
        loupePicture.WritePixels(new Int32Rect(0, 0, n, n), px, n * 4, 0);
        var (r, g, b) = Middle(px);
        LoupeSwatch.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
        LoupeHex.Text = ScreenInk.Hex(r, g, b);
        ShowLoupeNote();
    }

    private void ShowLoupeNote()
    {
        bool fresh = Environment.TickCount64 < copiedUntil;
        LoupeNote.Text = fresh ? copiedNote : "Click to copy";
        LoupeNote.FontWeight = fresh ? FontWeights.Bold : FontWeights.Normal;
        LoupeNote.Foreground = new SolidColorBrush(fresh ? Color.FromRgb(0xFF, 0x5B, 0x1F) : Color.FromArgb(0xB3, 0xF5, 0xEF, 0xE1));
    }

    private void HideLoupe()
    {
        loupeTimer?.Stop();
        Loupe.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// The pixels (BGRA) of the zoom box's square around screen pixel (x, y), from the still copy or from the screen as
    /// it is. What is off the monitor stays black.
    /// </summary>
    private byte[] PixelsAround(int x, int y)
    {
        const int n = ScreenInk.LoupePixels, stride = n * 4;
        var px = new byte[n * stride];
        var (from, left, top) = ScreenInk.LoupeSource(x, y, screen.Width, screen.Height);
        if (frozen != null)
        {
            frozen.CopyPixels(new Int32Rect(from.X, from.Y, from.Width, from.Height), px, stride, top * stride + left * 4);
            return px;
        }
        using var bmp = new System.Drawing.Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
            g.CopyFromScreen(screen.X + from.X, screen.Y + from.Y, left, top, new System.Drawing.Size(from.Width, from.Height));
        var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, n, n), System.Drawing.Imaging.ImageLockMode.ReadOnly, bmp.PixelFormat);
        try { Marshal.Copy(data.Scan0, px, 0, px.Length); }
        finally { bmp.UnlockBits(data); }
        return px;
    }

    private static (byte R, byte G, byte B) Middle(byte[] px)
    {
        int i = px.Length / 2 - 2; // the middle pixel's first byte: BGRA, an odd number of pixels
        return (px[i + 2], px[i + 1], px[i]);
    }

    private void PickLayer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        pickPressed = true;
        PickLayer.CaptureMouse();
        e.Handled = true;
    }

    // On release, not on press: if the layer has to hide for the grab, the release must not land on the app underneath.
    private void PickLayer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!pickPressed) return;
        pickPressed = false;
        var at = e.GetPosition(PickLayer);
        PickLayer.ReleaseMouseCapture();
        e.Handled = true;
        PickAndCopy(at);
    }

    /// <summary>The color code of the screen pixel under <paramref name="at"/> without anything drawn here.</summary>
    internal string PickAt(Point at)
    {
        var (x, y) = ScreenInk.PixelAt(at.X, at.Y, scale, screen.Width, screen.Height);
        byte[] px;
        if (IsFrozen) px = PixelsAround(x, y);
        else if (leftOut)
        {
            DwmFlush(); // the tool may only just have been taken: wait for a frame that knows the layer is left out
            DwmFlush();
            px = PixelsAround(x, y);
        }
        else // Windows refused to leave the ink out: hide the layer for the grab
        {
            try
            {
                CaptureUnderneath();
                px = PixelsAround(x, y);
            }
            finally { Reappear(); }
        }
        var (r, g, b) = Middle(px);
        return ScreenInk.Hex(r, g, b);
    }

    private Action<string>? pickInto;
    private Action? pickCancelled;
    private InkTool toolBeforePick;

    /// <summary>Another tool, or closing, before the settings' pick: nothing was picked.</summary>
    private void CancelPickFor()
    {
        if (pickInto == null) return;
        pickInto = null;
        var cancelled = pickCancelled;
        pickCancelled = null;
        cancelled?.Invoke();
    }

    /// <summary>
    /// The settings' eyedropper: the next pick goes to <paramref name="into"/> instead of the clipboard, then the tool
    /// in use before comes back.
    /// </summary>
    internal void PickFor(Action<string> into, Action cancelled)
    {
        CancelPickFor();
        toolBeforePick = tool == InkTool.Pick ? InkTool.Pen : tool;
        if (PassThrough) SetPassThrough(false);
        SetTool(InkTool.Pick);
        pickInto = into;
        pickCancelled = cancelled;
        toolbar.SetStatus("Click any color on the screen for your color");
        if (interactive) TakeForeground();
    }

    private void PickAndCopy(Point at)
    {
        string hex;
        try { hex = PickAt(at); }
        catch (Exception ex)
        {
            Log.Error("Draw on screen: capture failed", ex);
            toolbar.SetStatus("Couldn't capture the screen. Details are in the log.");
            return;
        }
        if (pickInto is { } into)
        {
            pickInto = null;
            pickCancelled = null;
            Log.Info($"Draw on screen: picked {hex} for a color in the settings");
            HideLoupe();
            SetTool(toolBeforePick);
            into(hex);
            return;
        }
        try
        {
            Clipboard.SetText(hex);
            Log.Info($"Draw on screen: picked {hex} ({(IsFrozen ? "frozen" : "live")})");
            copiedNote = $"Copied {hex}"; // the zoom box says so; the toolbar stays as it is
        }
        catch (Exception ex)
        {
            Log.Warn($"Draw on screen: clipboard busy ({ex.Message})");
            copiedNote = "Not copied: try again";
            toolbar.SetStatus($"The clipboard is busy. The color is {hex}.");
        }
        copiedUntil = Environment.TickCount64 + 1500;
        MoveLoupe(at);
        ShowLoupeNote();
    }
}
