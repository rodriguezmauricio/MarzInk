using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// The small strip by a text being typed (the text tool): title or plain text, bold, italic, underline, the
/// line-up, and the back (white or black). Like the caption strip, it is part of the pen layer, never of a copy, and its buttons never take the
/// keyboard, so typing goes on while it is used.
/// </summary>
internal sealed class InkFormatStrip : Border
{
    private readonly Action<TextLook> choose;
    private readonly Button title, bold, italic, underline;
    private readonly Button[] aligns;
    private readonly Button back;
    private readonly Rectangle swatch;
    private TextLook look;

    public InkFormatStrip(Style buttonStyle, Action<TextLook> choose)
    {
        this.choose = choose;
        Background = Theme.Glass;
        BorderBrush = Theme.Rim;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(14);
        Padding = new Thickness(4);
        Cursor = Cursors.Arrow;
        UseLayoutRounding = true;
        TextElement.SetForeground(this, Theme.Cream);
        Visibility = Visibility.Collapsed;

        Button Letter(string text, string tip, FontWeight weight, FontStyle style, bool line, double size, Func<TextLook, TextLook> flip)
        {
            var block = new TextBlock { Text = text, FontSize = size, FontWeight = weight, FontStyle = style, FontFamily = InkFonts.Menu, VerticalAlignment = VerticalAlignment.Center };
            if (line) block.TextDecorations = TextDecorations.Underline;
            var b = new Button { Style = buttonStyle, Width = 30, Height = 28, Content = block, ToolTip = tip };
            b.Click += (_, _) => choose(look = flip(look));
            return b;
        }
        title = Letter("T", "Title (bigger words)", FontWeights.SemiBold, FontStyles.Normal, false, 17, l => l with { Title = !l.Title });
        bold = Letter("B", "Bold (Ctrl+B)", FontWeights.Bold, FontStyles.Normal, false, 14, l => l with { Bold = !l.Bold });
        italic = Letter("I", "Italic (Ctrl+I)", FontWeights.Normal, FontStyles.Italic, false, 14, l => l with { Italic = !l.Italic });
        underline = Letter("U", "Underline (Ctrl+U)", FontWeights.Normal, FontStyles.Normal, true, 14, l => l with { Underline = !l.Underline });

        aligns = new[] { TextAlign.Left, TextAlign.Center, TextAlign.Right }.Select(a =>
        {
            var b = new Button { Style = buttonStyle, Width = 30, Height = 28, Content = new InkGlyph { Icon = $"Align{a}" }, ToolTip = $"Line up: {a.ToString().ToLowerInvariant()}" };
            b.Click += (_, _) => choose(look = look with { Align = a });
            return b;
        }).ToArray();

        swatch = new Rectangle { Width = 14, Height = 14, RadiusX = 3, RadiusY = 3, StrokeThickness = 1, Stroke = Theme.Rim };
        back = new Button { Style = buttonStyle, Width = 30, Height = 28, Content = swatch, ToolTip = "Back: white or black" };
        back.Click += (_, _) => choose(look = look with { Dark = !look.Dark });

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(title);
        row.Children.Add(Divider());
        row.Children.Add(bold);
        row.Children.Add(italic);
        row.Children.Add(underline);
        row.Children.Add(Divider());
        foreach (var a in aligns) row.Children.Add(a);
        row.Children.Add(Divider());
        row.Children.Add(back);
        Child = row;
    }

    private static Brush Swatch(string hex)
    {
        var (r, g, b) = InkText.Parse(hex);
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Rectangle Divider() => new() { Width = 1, Fill = Theme.Line, Margin = new Thickness(4, 6, 4, 6) };

    /// <summary>Shows the strip with what is on.</summary>
    public void Show(TextLook current)
    {
        look = current;
        On(title, look.Title);
        On(bold, look.Bold);
        On(italic, look.Italic);
        On(underline, look.Underline);
        for (int i = 0; i < aligns.Length; i++) On(aligns[i], (int)look.Align == i);
        swatch.Fill = look.Dark ? Swatch(InkText.Graphite) : Swatch(TextLabels.Paper);
        Visibility = Visibility.Visible;
    }

    private static void On(Button b, bool on)
    {
        b.Background = on ? Theme.ActiveFill : Brushes.Transparent;
        b.Foreground = on ? Theme.Ember : Theme.Cream;
    }

    /// <summary>Under the words being typed (above them near the bottom), as the caption strip does.</summary>
    public void PlaceBy(BalloonRect words, Size screen)
    {
        InvalidateMeasure();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = DesiredSize;
        var (x, y) = InkText.StripAt(words, size.Width, size.Height, screen.Width, screen.Height);
        Canvas.SetLeft(this, Math.Round(x));
        Canvas.SetTop(this, Math.Round(y));
    }
}
