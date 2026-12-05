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
}
