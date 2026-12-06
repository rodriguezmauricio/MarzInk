using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// The small strip that floats by the words being typed in a frame's caption or a balloon: where the caption goes (five
/// icons, frames only) and its color (six dots: the line and the box the words sit on; the words go dark or light to read). It is part of the pen layer, never of a copy, and its buttons
/// never take the keyboard, so typing goes on while it is used.
/// </summary>
internal sealed class InkTextStrip : Border
{
    private static readonly Brush Active = Theme.ActiveFill;
    private static readonly Brush Quiet = Theme.Quiet;
    private static readonly Brush FrameOrange = Theme.Accent;
    private readonly List<Button> places = new();
    private readonly List<Ellipse> tones = new();
    private readonly StackPanel placeRow;
    private readonly Rectangle divider;

    public InkTextStrip(Style buttonStyle, Action<TextPlace> choosePlace, Action<int> chooseTone)
    {
        Background = Theme.Glass;
        BorderBrush = Theme.Rim;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(14);
        Padding = new Thickness(4);
        Cursor = Cursors.Arrow;
        UseLayoutRounding = true;
        TextElement.SetForeground(this, Theme.Cream);
        Visibility = Visibility.Collapsed;

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        placeRow = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var place in Enum.GetValues<TextPlace>())
        {
            var button = new Button
            {
                Style = buttonStyle, Width = 30, Height = 28, Content = new InkGlyph { Icon = place.ToString(), OutlineBrush = place == TextPlace.Center ? null : FrameOrange },
                ToolTip = $"{InkText.Name(place)}: {InkText.Describe(place)}",
            };
            var chosen = place;
            button.Click += (_, _) => choosePlace(chosen);
            places.Add(button);
            placeRow.Children.Add(button);
        }
        row.Children.Add(placeRow);
        divider = new Rectangle { Width = 1, Fill = Theme.Line, Margin = new Thickness(4, 6, 4, 6) };
        row.Children.Add(divider);
        for (int i = 0; i < InkText.Tones.Length; i++)
        {
            int index = i;
            var dot = new Ellipse { Width = 14, Height = 14, StrokeThickness = 2, Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(InkText.NoteColor(i))) };
            var button = new Button { Style = buttonStyle, Width = 24, Height = 28, Content = dot, ToolTip = $"Color: {InkText.ToneName(i).ToLowerInvariant()}{(i == 0 ? " (the usual)" : "")} (C)" };
            button.Click += (_, _) => chooseTone(index);
            tones.Add(dot);
            row.Children.Add(button);
        }
        Child = row;
    }

    /// <summary>Whether the caption places show (a frame) or only the colors (a balloon).</summary>
    public bool ShowsPlaces => placeRow.Visibility == Visibility.Visible;

    internal IReadOnlyList<Button> PlaceButtons => places;

    /// <summary>Which choices show and which are on.</summary>
    public void Show(bool withPlaces, TextPlace place, int tone)
    {
        placeRow.Visibility = divider.Visibility = withPlaces ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < places.Count; i++) places[i].Background = (int)place == i ? Active : Brushes.Transparent;
        for (int i = 0; i < tones.Count; i++)
        {
            tones[i].Stroke = i == tone ? Theme.Cream : Quiet;
            tones[i].Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(InkText.NoteColor(i))); // the user's colors may have changed
        }
        Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Puts the strip by the text box <paramref name="box"/> on a <paramref name="screen"/>-sized layer (WPF units):
    /// under it, or above it when <paramref name="preferAbove"/> or when there is no room below (see
    /// <see cref="InkText.StripAt"/>). Returns where it went.
    /// </summary>
    public Rect PlaceBy(BalloonRect box, Size screen, bool preferAbove)
    {
        // A choice row that just showed or hid changes the size: measure afresh, not from the last layout.
        placeRow.InvalidateMeasure();
        ((UIElement)Child).InvalidateMeasure();
        InvalidateMeasure();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = DesiredSize;
        var (x, y) = InkText.StripAt(box, size.Width, size.Height, screen.Width, screen.Height, preferAbove);
        Canvas.SetLeft(this, Math.Round(x));
        Canvas.SetTop(this, Math.Round(y));
        return new Rect(Math.Round(x), Math.Round(y), size.Width, size.Height);
    }

    private static T Frozen<T>(T value) where T : Freezable
    {
        value.Freeze();
        return value;
    }
}
