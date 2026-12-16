namespace MarzInk.Core;

/// <summary>
/// Record the screen: MarzInk has no recorder of its own; it opens the Windows Snipping Tool's own recorder (screen and
/// microphone, no editing), his pick 16 Dec 2026. The same recorder Win+Shift+R opens.
/// </summary>
public static class ScreenRecord
{
    /// <summary>Snipping Tool's documented launch address for a screen recording (rectangle, its own bar has the mic switch).</summary>
    public const string VideoUri = "ms-screenclip://capture/video?user-agent=MarzInk";

    /// <summary>What the status line says when the recorder could not be opened (an old Snipping Tool has no recording).</summary>
    public const string Unavailable = "Could not open the screen recorder: update the Snipping Tool from the Microsoft Store, or press Win+Shift+R";
}
