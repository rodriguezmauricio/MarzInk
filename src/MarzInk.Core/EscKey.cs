namespace MarzInk.Core;

/// <summary>Who gets a press of Esc while Draw on screen is up.</summary>
public enum EscRoute
{
    /// <summary>Esc goes where Windows sends it (the layer itself, a pen dialog, or anything when the pen is put away).</summary>
    Pass,
    /// <summary>Esc is the pen's: the window behind never sees it.</summary>
    Take,
}

public enum EscStep { EndTyping, CancelAction, LeaveUseApps, BackToPen, Close, PutAway }

/// <summary>
/// Esc belongs to the pen while its drawing is on screen (his ask, 13 Dec 2026: Esc sometimes closed a window behind
/// the layer instead of the pen). A low-level hook asks <see cref="Route"/> for every plain Esc. With Ctrl, Alt or Win
/// held it is another shortcut (Ctrl+Esc is the Start menu) and passes. Shift+Esc is the pen's too: it closes for real.
/// </summary>
public static class EscKey
{
    public const int VkEscape = 0x1B;

    /// <summary>How long a put-away drawing waits for the shortcut before the layer closes (the draft stays in Recent).</summary>
    public static readonly TimeSpan PutAwayFor = TimeSpan.FromMinutes(30);

    /// <summary>One Esc = one step down, never two (his ask 16 Dec 2026).</summary>
    public static EscStep Step(bool typing, bool actionInProgress, bool useApps, InkTool tool, bool snipping, bool shift) =>
        typing ? EscStep.EndTyping :
        actionInProgress ? EscStep.CancelAction :
        shift || snipping ? EscStep.Close :
        useApps ? EscStep.LeaveUseApps :
        tool is not (InkTool.Pen or InkTool.Highlighter) ? EscStep.BackToPen : EscStep.PutAway;

    /// <summary>The same tool asked for again while it is on: back to the pen (true) or nothing to do.</summary>
    public static bool SameToolBacksOut(InkTool current, InkTool asked) =>
        current == asked && current is not (InkTool.Pen or InkTool.Highlighter);

    /// <param name="drawingShows">The layer or its click-through copy (Use apps) is on screen.</param>
    /// <param name="foregroundIsLayer">The layer has the keyboard: its own key handling already gets Esc.</param>
    /// <param name="foregroundIsPenDialog">The pen's settings or help window has the keyboard: Esc closes that.</param>
    public static EscRoute Route(bool drawingShows, bool foregroundIsLayer, bool foregroundIsPenDialog, bool ctrl, bool alt, bool win) =>
        !drawingShows || foregroundIsLayer || foregroundIsPenDialog || ctrl || alt || win ? EscRoute.Pass : EscRoute.Take;
}
