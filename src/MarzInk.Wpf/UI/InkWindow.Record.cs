using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// Record the screen (More > Screen and fixes, or right-click the bar): the Snipping Tool's own recorder, screen and
/// microphone, no editing (his pick 16 Dec 2026). The drawing stays on screen as Use apps, so it is in the video and
/// the recorder's area picker gets the clicks; the shortcut brings the pen back to draw while recording.
/// </summary>
public partial class InkWindow
{
    internal void RecordScreen()
    {
        try
        {
            if (IsFrozen) SetFrozen(false, remember: false); // the recording is of the live screen
            if (!PassThrough) SetPassThrough(true);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ScreenRecord.VideoUri) { UseShellExecute = true });
            Log.Info("Draw on screen: opened the Snipping Tool recorder");
        }
        catch (Exception ex)
        {
            Log.Error("Draw on screen: could not open the screen recorder", ex);
            if (PassThrough) SetPassThrough(false);
            toolbar.SetStatus(ScreenRecord.Unavailable);
        }
    }
}
