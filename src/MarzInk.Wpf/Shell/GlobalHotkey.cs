using System.Runtime.InteropServices;
using System.Windows.Interop;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;

namespace MarzInk.Shell;

/// <summary>
/// One system-wide shortcut (RegisterHotKey on a message-only window). Windows lets the process that received a
/// hotkey take the foreground, so whatever the shortcut opens gets the keyboard even while another app is active.
/// </summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int Id = 1;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private readonly HwndSource source;
    private bool registered;

    public GlobalHotkey()
    {
        source = new HwndSource(new HwndSourceParameters("MarzInk hotkey") { ParentWindow = HWND_MESSAGE, WindowStyle = 0 });
        source.AddHook(Hook);
    }

    public event Action? Pressed;

    /// <summary>Replaces the shortcut (null: none). Fails when another app already owns that combination.</summary>
    public bool Set(Hotkey? key, out string? error)
    {
        error = null;
        if (registered) UnregisterHotKey(source.Handle, Id);
        registered = false;
        if (key is not { } k) return true;
        registered = RegisterHotKey(source.Handle, Id, (uint)k.Modifiers | MOD_NOREPEAT, (uint)k.VirtualKey);
        if (!registered)
        {
            int code = Marshal.GetLastWin32Error();
            error = code == 1409 ? "another app already uses it" : $"Windows error {code}"; // ERROR_HOTKEY_ALREADY_REGISTERED
        }
        return registered;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && (int)wParam == Id)
        {
            handled = true;
            Pressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (registered) UnregisterHotKey(source.Handle, Id);
        registered = false;
        source.Dispose();
    }
}
