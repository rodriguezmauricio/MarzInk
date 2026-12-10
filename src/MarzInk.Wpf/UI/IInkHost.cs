using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// What Draw on screen needs from the app that opens it: the MarzInk tray app, or FenceCraft. Both keep the pen's
/// settings in %AppData%\MarzInk\settings.json, so the pen remembers the same choices wherever it opens.
/// </summary>
public interface IInkHost
{
    /// <summary>The pen's remembered choices (tool size, text place, frozen, bar direction, save folder).</summary>
    InkSettings Settings { get; }

    /// <summary>Saves <see cref="Settings"/> a moment later.</summary>
    void SaveSoon();

    /// <summary>Where Save puts pictures: the chosen folder, or Pictures\MarzInk.</summary>
    string SaveFolder { get; }

    /// <summary>The shortcut that opens the pen, as text ("Ctrl+Alt+D"); null when this host keeps it elsewhere.</summary>
    string? Shortcut => null;

    /// <summary>
    /// Changes the shortcut that opens the pen (from the pen's settings). Returns why it couldn't, or null when it works.
    /// Hosts that keep the shortcut elsewhere say so.
    /// </summary>
    string? SetShortcut(string text) => "This app keeps the shortcut in its own settings.";

    /// <summary>
    /// The Win+Shift+S switch (<see cref="InkSettings.SnipTakeover"/>) changed in the pen's settings: take the keys or
    /// give them back. Returns why it couldn't take them, or null.
    /// </summary>
    string? SnipTakeoverChanged() => null;
}
