using System.Runtime.InteropServices;
using System.Windows.Threading;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;

namespace MarzInk.Shell;

/// <summary>
/// Keeps Esc for the pen while its drawing is on screen, even when the keyboard is on an app behind the layer (after a
/// click went through, or when the layer could not take the foreground). A low-level keyboard hook, on only while the
/// drawing shows: it swallows a plain Esc meant for another window, and its key-up, and hands it to the pen instead.
/// When the layer itself or a pen dialog has the keyboard, Esc passes and is handled there as usual. If the app hangs,
/// Windows drops the hook and Esc reaches the apps again. The callback stays tiny; the work is queued on the dispatcher.
/// </summary>
public sealed class EscGuard : IDisposable
{
    private readonly LowLevelKeyboardProc proc; // field keeps the delegate alive for native code
    private readonly Dispatcher dispatcher;
    private readonly Func<IntPtr, bool> isLayer, isPenDialog;
    private readonly Action<bool> pressed;
    private IntPtr hook;
    private bool swallowing;

    /// <param name="isLayer">Whether a window handle is the pen layer.</param>
    /// <param name="isPenDialog">Whether a window handle is one of the pen's dialogs (settings, help).</param>
    /// <param name="pressed">Esc taken from another window; true when Shift was held (runs on the UI thread).</param>
    public EscGuard(Func<IntPtr, bool> isLayer, Func<IntPtr, bool> isPenDialog, Action<bool> pressed)
    {
        this.isLayer = isLayer;
        this.isPenDialog = isPenDialog;
        this.pressed = pressed;
        dispatcher = Dispatcher.CurrentDispatcher;
        proc = Callback;
    }

    public bool On => hook != IntPtr.Zero;

    public void Sync(bool wanted)
    {
        if (wanted && hook == IntPtr.Zero)
        {
            hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) Log.Warn($"Esc guard: Windows refused the keyboard hook ({Marshal.GetLastWin32Error()})");
        }
        else if (!wanted && hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            swallowing = false;
        }
    }

    private static bool Held(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            bool down = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
            if (down || msg is WM_KEYUP or WM_SYSKEYUP)
            {
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                if (info.vkCode == EscKey.VkEscape)
                {
                    if (!down)
                    {
                        if (swallowing) { swallowing = false; return (IntPtr)1; }
                    }
                    else if (swallowing) return (IntPtr)1; // held: one press, the repeats go nowhere
                    else
                    {
                        var fg = GetForegroundWindow();
                        var route = EscKey.Route(drawingShows: true, isLayer(fg), isPenDialog(fg),
                            Held(VK_CONTROL), Held(VK_MENU), Held(VK_LWIN) || Held(VK_RWIN));
                        if (route == EscRoute.Take)
                        {
                            swallowing = true;
                            bool shift = Held(VK_SHIFT);
                            dispatcher.BeginInvoke(() => pressed(shift));
                            return (IntPtr)1;
                        }
                    }
                }
            }
        }
        return CallNextHookEx(hook, nCode, wParam, lParam);
    }

    public void Dispose() => Sync(false);
}
