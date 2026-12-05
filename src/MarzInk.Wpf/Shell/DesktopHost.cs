using static MarzInk.Shell.NativeMethods;

namespace MarzInk.Shell;

internal static class DesktopHost
{
    /// <summary>
    /// Brings a window to the foreground even when Windows' focus-stealing rules say no, by briefly joining the input
    /// queue of the thread that has the foreground.
    /// </summary>
    public static bool ForceForeground(IntPtr hwnd)
    {
        if (SetForegroundWindow(hwnd) && GetForegroundWindow() == hwnd) return true;
        var fg = GetForegroundWindow();
        uint fgThread = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out _);
        uint self = GetCurrentThreadId();
        if (fgThread == 0 || fgThread == self) return SetForegroundWindow(hwnd);
        AttachThreadInput(self, fgThread, true);
        try { SetForegroundWindow(hwnd); }
        finally { AttachThreadInput(self, fgThread, false); }
        return GetForegroundWindow() == hwnd;
    }
}
