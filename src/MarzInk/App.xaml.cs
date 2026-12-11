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
        int autosaveTest = Array.IndexOf(e.Args, "--autosave-test");
        if (autosaveTest >= 0 && autosaveTest + 1 < e.Args.Length)
        {
            RunAutosaveTest(e.Args[autosaveTest + 1]);
            return;
        }
        single = new Mutex(initiallyOwned: true, MutexName, out bool first);
        if (!first)
        {
            // Already running: ask that copy to open Draw on screen, then leave.
            try { EventWaitHandle.OpenExisting(WakeEventName).Set(); } catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }

        // Errors outside the UI thread, and in the tray menu (WinForms), go to the log too instead of ending the app unseen.
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Fatal error", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { Log.Error("Background task error", args.Exception); args.SetObserved(); };
        System.Windows.Forms.Application.SetUnhandledExceptionMode(System.Windows.Forms.UnhandledExceptionMode.CatchException);
        System.Windows.Forms.Application.ThreadException += (_, args) => Log.Error("Tray menu error", args.Exception);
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

        Log.Info($"MarzInk started, shortcut {(host.ActiveHotkey.Length > 0 ? host.ActiveHotkey : "none")}");
        Exit += (_, _) => Log.Info("MarzInk quit");
        if (e.Args.Contains("--draw")) host.ShowInk();
        else host.WelcomeOnce();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        host?.Dispose();
        single?.Dispose();
        base.OnExit(e);
    }

    private async void RunAutosaveTest(string folder)
    {
        Log.DirectoryOverride = folder;
        try { Shutdown(await UI.InkWindow.CheckAutosave(folder) ? 0 : 1); }
        catch (Exception ex)
        {
            Log.Error("Autosave self-test could not start", ex);
            Shutdown(1);
        }
    }
}
