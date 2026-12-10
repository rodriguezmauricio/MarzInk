using System.Runtime.InteropServices;
using System.Windows.Threading;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;

namespace MarzInk.Shell;

/// <summary>
/// Win+Shift+S as MarzInk's snip (off until turned on in Settings). Explorer owns the combination, so this is a
/// low-level keyboard hook: it sees S before Explorer and swallows it. Holding S for a second sends it on, and Windows
/// opens its own Snipping Tool. If MarzInk quits or hangs, Windows drops the hook and Win+Shift+S is Windows' again.
/// One copy owns the hook (a named mutex): the MarzInk tray app and MarzOS Desktop never both open a snip.
/// The callback stays tiny; opening the snip is queued on the dispatcher.
/// </summary>
public sealed class SnipShortcut : IDisposable
{
    private static readonly IntPtr Marker = new(0x4D5A534E); // "MZSN": keys this hook sends itself
    private const ushort MaskKey = 0xE8; // unassigned: nothing reacts to it, and it still counts as "another key" for Win

    private readonly LowLevelKeyboardProc proc; // field keeps the delegate alive for native code
    private readonly SnipKeys keys = new();
    private readonly Dispatcher dispatcher;
    private readonly Action open;
    private IntPtr hook;
    private Mutex? owner;

    /// <param name="open">Opens the snip (runs on the UI thread).</param>
    public SnipShortcut(Action open)
    {
        this.open = open;
        dispatcher = Dispatcher.CurrentDispatcher;
        proc = Callback;
    }

    /// <summary>Why it isn't on although asked (another MarzInk copy has it, or Windows refused the hook), or null.</summary>
    public string? Problem { get; private set; }

    public bool On => hook != IntPtr.Zero;

    /// <summary>Installs or removes the hook to match the switch.</summary>
    public void Sync(bool wanted)
    {
        Problem = null;
        if (wanted && hook == IntPtr.Zero)
        {
            owner ??= new Mutex(false, @"Local\MarzInk.SnipShortcut");
            bool mine;
            try { mine = owner.WaitOne(0); }
            catch (AbandonedMutexException) { mine = true; } // the last owner quit without letting go
            if (!mine)
            {
                Problem = "another MarzInk copy already has Win+Shift+S";
                Log.Info($"Win+Shift+S: not taken here, {Problem}");
                return;
            }
            hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero)
            {
                Problem = $"Windows refused the keyboard hook ({Marshal.GetLastWin32Error()})";
                Log.Warn($"Win+Shift+S: {Problem}");
                owner.ReleaseMutex();
                return;
            }
            keys.Enabled = true;
            Log.Info("Win+Shift+S opens MarzInk (hold S for a second: Windows' Snipping Tool)");
        }
        else if (!wanted && hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            keys.Enabled = false;
            keys.Reset();
            owner?.ReleaseMutex();
            Log.Info("Win+Shift+S is Windows' again");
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
                if (info.dwExtraInfo != Marker && info.vkCode == SnipKeys.VkS)
                {
                    var k = keys.OnKey(SnipKeys.VkS, down, (info.flags & LLKHF_INJECTED) != 0, Held(VK_LWIN) || Held(VK_RWIN),
                        Held(VK_CONTROL), Held(VK_MENU), Held(VK_SHIFT), Environment.TickCount64);
                    if (k.InjectMask) SendKey(MaskKey);
                    if (k.Native) SendKey(SnipKeys.VkS); // Win and Shift are still down: Windows opens its Snipping Tool
                    if (k.Open) dispatcher.BeginInvoke(open);
                    if (k.Swallow) return (IntPtr)1;
                }
            }
        }
        return CallNextHookEx(hook, nCode, wParam, lParam);
    }

    /// <summary>One key pressed and released, marked as this hook's own so it passes straight to Windows.</summary>
    private static void SendKey(int vk)
    {
        var inputs = new INPUT[2];
        for (int i = 0; i < 2; i++)
        {
            inputs[i].type = 1; // INPUT_KEYBOARD
            inputs[i].u.ki = new KEYBDINPUT { wVk = (ushort)vk, dwFlags = i == 0 ? 0u : 2u, dwExtraInfo = Marker };
        }
        SendInput(2, inputs, Marshal.SizeOf<INPUT>());
    }

    public void Dispose()
    {
        Sync(false);
        owner?.Dispose();
        owner = null;
    }
}
