using System.Text.Json;
using MarzInk.Core;

namespace MarzInk.Tests;

public class BarPresetTests
{
    [Theory]
    [InlineData("Essential", 4, "0,1,3", "Eraser")]
    [InlineData("Teacher", 4, "0,3,5", "UseApps,Eraser,Clear")]
    [InlineData("Trader", 3, "2,0,1", "Freeze,Eraser,Save")]
    [InlineData("Designer", 3, "0,1,5", "Select,Pick,Lock,Save")]
    [InlineData("Venuz", 4, "0,1,4", "")]
    public void Presets_are_valid_and_apply_their_exact_layout(string name, int first, string colors, string extras)
    {
        var p = Assert.IsType<BarPreset>(BarPresets.ByName(name));
        Assert.Equal(p.Tools.Length, p.Tools.Distinct().Count());
        Assert.All(p.Tools, t => Assert.Contains(t, ToolOrder.Catalog));
        Assert.InRange(p.First, 1, p.Tools.Length);
        Assert.Equal(first, p.First);
        Assert.Equal(3, p.Colors.Length);
        Assert.Equal(3, p.Colors.Distinct().Count());
        Assert.All(p.Colors, c => Assert.InRange(BarPresets.ColorIndex(c), 0, ScreenInk.DefaultColors.Length - 1));

        var s = new InkSettings { InkPenSize = 0, InkHoldToSnap = false };
        s.InkColors[0] = "#123456";
        var palette = s.InkColors.ToArray();
        var keys = s.InkKeys.ToArray();
        BarPresets.Apply(p, s);
        Assert.Equal(name, s.InkBarPreset);
        Assert.Equal(ToolOrder.Names(p.Tools, p.First), s.InkToolOrder);
        Assert.Equal(ToolOrder.Names(ToolOrder.Catalog.Except(p.Tools)), s.InkToolsInMore);
        Assert.Equal(colors, string.Join(",", s.InkBarColors!));
        Assert.Equal(extras, string.Join(",", s.InkBarExtras!));
        Assert.Equal(palette, s.InkColors);
        Assert.Equal(keys, s.InkKeys.ToArray());
        Assert.Equal(p.PenSize ?? 0, s.InkPenSize);
        Assert.Equal(p.HoldToSnap ?? false, s.InkHoldToSnap);

        InkSettings.Sanitize(s);
        var arranged = ToolOrder.Arrange(s.InkToolOrder, s.InkToolsInMore);
        Assert.Equal(p.Tools, arranged.Order);
        Assert.Equal(p.First, arranged.First);
        Assert.Equal(ToolOrder.Catalog.Except(p.Tools), arranged.More);
    }

    [Fact]
    public void Teacher_increases_default_size_and_trader_enables_snap()
    {
        var s = new InkSettings { InkHoldToSnap = false };
        BarPresets.Apply(BarPresets.Teacher, s);
        Assert.Equal(ScreenInk.NextSize(ScreenInk.DefaultSize), s.InkPenSize);
        Assert.False(s.InkHoldToSnap);
        BarPresets.Apply(BarPresets.Trader, s);
        Assert.True(s.InkHoldToSnap);
    }

    [Fact]
    public void Essential_preserves_size_snap_and_other_settings()
    {
        var s = new InkSettings { InkPenSize = 3, InkHoldToSnap = false, InkFrozen = true };
        BarPresets.Apply(BarPresets.Essential, s);
        Assert.Equal(3, s.InkPenSize);
        Assert.False(s.InkHoldToSnap);
        Assert.True(s.InkFrozen);
    }

    [Fact]
    public void Old_json_keeps_its_bar_with_all_extras_and_colors()
    {
        var s = InkSettings.Sanitize(JsonSerializer.Deserialize<InkSettings>("""
            { "InkToolOrder": ["Pen", "Highlighter", "Arrow", "Text", "|", "Frame", "Balloon", "Circle"],
              "InkToolsInMore": ["PathArrow", "Candles", "Line", "PathBubble", "Steps", "Note"],
              "InkPenSize": 2, "InkColors": ["#112233", "#E2A93B", "#43C684", "#4B8CF5", "#F5EFE1", "#191B1D"] }
            """)!);
        Assert.Null(s.InkBarPreset);
        Assert.Null(s.InkBarExtras);
        Assert.Null(s.InkBarColors);
        Assert.Equal(ToolOrder.NewUserBar, ToolOrder.Arrange(s.InkToolOrder, s.InkToolsInMore).Order);
        Assert.Equal(2, s.InkPenSize);
        Assert.Equal("#112233", s.InkColors[0]);
    }

    [Fact]
    public void New_user_starts_essential_with_the_first_open_question_unanswered()
    {
        var s = InkSettings.NewUser();
        Assert.Null(s.InkBarPreset);
        Assert.Equal(new[] { 0, 1, 3 }, s.InkBarColors);
        Assert.Equal(new[] { "Eraser" }, s.InkBarExtras);
        Assert.Equal(BarPresets.Essential.Tools, ToolOrder.Arrange(s.InkToolOrder, s.InkToolsInMore).Order);
    }

    [Fact]
    public void Preset_settings_round_trip_and_nulls_remain_null()
    {
        foreach (var preset in BarPresets.All)
        {
            var s = new InkSettings();
            BarPresets.Apply(preset, s);
            var back = InkSettings.Sanitize(JsonSerializer.Deserialize<InkSettings>(JsonSerializer.Serialize(s))!);
            Assert.Equal(s.InkBarPreset, back.InkBarPreset);
            Assert.Equal(s.InkBarExtras, back.InkBarExtras);
            Assert.Equal(s.InkBarColors, back.InkBarColors);
        }
        var old = InkSettings.Sanitize(JsonSerializer.Deserialize<InkSettings>("{}")!);
        Assert.Null(old.InkBarPreset);
        Assert.Null(old.InkBarExtras);
        Assert.Null(old.InkBarColors);
        Assert.Equal(ToolOrder.Default.Append(InkTool.Circle), ToolOrder.Arrange(old.InkToolOrder, old.InkToolsInMore).Order);
    }

    [Theory]
    [InlineData("essential", "Essential")]
    [InlineData("tRaDeR", "Trader")]
    [InlineData("unknown", null)]
    [InlineData("Custom", null)]
    [InlineData(null, null)]
    public void Lookup_is_case_insensitive_and_unknown_names_are_null(string? name, string? expected) =>
        Assert.Equal(expected, BarPresets.ByName(name)?.Name);
}
