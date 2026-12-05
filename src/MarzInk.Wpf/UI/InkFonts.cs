using System.Windows.Media;

namespace MarzInk.UI;

/// <summary>
/// The pen's own fonts, loaded from this library, so they work in any app that hosts it (no app-level resources needed).
/// </summary>
public static class InkFonts
{
    private static readonly Uri Base = new("pack://application:,,,/MarzInk.Wpf;component/");

    /// <summary>Inter, for the bar, menus and notes.</summary>
    public static FontFamily Menu { get; } = new(Base, "./Assets/Fonts/#Inter, Segoe UI Variable Text, Segoe UI");

    /// <summary>Fraunces Light, for card titles.</summary>
    public static FontFamily Title { get; } = new(Base, "./Assets/Fonts/#Fraunces Light, Georgia");
}
