using System.Windows;
using MarzInk.Core;

namespace MarzInk;

/// <summary>
/// A tray app: no main window. The global shortcut (Ctrl+Alt+D by default) or the tray icon opens Draw on screen.
/// One copy runs at a time; starting a second one opens Draw on screen in the first.
/// </summary>
public partial class App : Application
{
    private const string MutexName = "MarzInk.SingleInstance";
    private const string WakeEventName = "MarzInk.Wake";

    private Mutex? single;
    private EventWaitHandle? wake;
    private InkHost? host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        single = new Mutex(initiallyOwned: true, MutexName, out bool first);
        if (!first)
        {
            // Already running: ask that copy to open Draw on screen, then leave.
            try { EventWaitHandle.OpenExisting(WakeEventName).Set(); } catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Unhandled error", args.Exception);
            args.Handled = true;
        };

        host = new InkHost(new SettingsStore(), Shutdown);
        wake = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
        var listener = new Thread(() =>
        {
            while (wake.WaitOne())
                Dispatcher.BeginInvoke(() => host?.ShowInk());
        }) { IsBackground = true, Name = "MarzInk wake" };
        listener.Start();

        Log.Info($"MarzInk started, shortcut {(host.Settings.InkHotkey.Length > 0 ? host.Settings.InkHotkey : "none")}");
        if (e.Args.Contains("--draw")) host.ShowInk();
        else host.WelcomeOnce();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        host?.Dispose();
        single?.Dispose();
        base.OnExit(e);
    }
}
