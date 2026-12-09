using System.Windows.Media;

namespace MarzInk.UI;

/// <summary>
/// MarzInk's look, from the MarzOS design system: graphite glass with a soft light rim, warm cream text and icons,
/// and orange only for the one main action and for what is switched on.
/// </summary>
internal static class Theme
{
    public static readonly Color GroundColor = Color.FromRgb(0x11, 0x12, 0x14);
    public static readonly Brush Glass = Freeze(new SolidColorBrush(Color.FromArgb(0xF2, 0x1A, 0x1B, 0x1E)));
    public static readonly Brush Rim = Freeze(new LinearGradientBrush(Color.FromArgb(0x33, 0xD2, 0xDC, 0xEB), Color.FromArgb(0x12, 0xD2, 0xDC, 0xEB), 90));
    public static readonly Brush Cream = Freeze(new SolidColorBrush(Color.FromRgb(0xE9, 0xE1, 0xCF)));      // --t1-soft
    public static readonly Brush Meta = Freeze(new SolidColorBrush(Color.FromRgb(0xB5, 0xAD, 0x96)));       // --t3
    public static readonly Brush Faint = Freeze(new SolidColorBrush(Color.FromRgb(0x7A, 0x73, 0x60)));      // --t4
    public static readonly Brush Ember = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x5C)));      // active icon
    public static readonly Brush Accent = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x5B, 0x1F)));     // --acc
    public static readonly Brush OnAccent = Freeze(new SolidColorBrush(Color.FromRgb(0x0A, 0x09, 0x07)));   // --on-acc
    public static readonly Brush ActiveFill = Freeze(new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0x5B, 0x1F))); // --acc-soft
    /// <summary>The tool that is on, on the bar and the strips: a light orange tint, so its ember icon and word stay
    /// above 4.5:1 contrast (the 14% tint left the small word at 4.4).</summary>
    public static readonly Brush ToolOn = Freeze(new SolidColorBrush(Color.FromArgb(0x18, 0xFF, 0x5B, 0x1F)));
    /// <summary>A tool's number key in its corner: 5.4:1 on the bar's well (t4 was 3.5).</summary>
    public static readonly Brush Number = Freeze(new SolidColorBrush(Color.FromRgb(0xA3, 0x9B, 0x85)));
    /// <summary>A filled star in the More menu: the tool is on the bar. His usual yellow.</summary>
    public static readonly Brush Star = Freeze(new SolidColorBrush(Color.FromRgb(0xE2, 0xA9, 0x3B)));
    public static readonly Brush Quiet = Freeze(new SolidColorBrush(Color.FromArgb(0x29, 0xE9, 0xE1, 0xCF)));
    public static readonly Brush Line = Freeze(new SolidColorBrush(Color.FromArgb(0x1F, 0xE9, 0xE1, 0xCF)));

    private static Brush Freeze(Brush b)
    {
        b.Freeze();
        return b;
    }
}
