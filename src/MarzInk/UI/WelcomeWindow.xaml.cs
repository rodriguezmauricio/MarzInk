using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace MarzInk.UI;

/// <summary>The first run's only words: what MarzInk does and its shortcut, with a way to try it at once.</summary>
public partial class WelcomeWindow : Window
{
    private readonly Action tryIt;

    public WelcomeWindow(string shortcut, Action tryIt)
    {
        this.tryIt = tryIt;
        InitializeComponent();
        Keys.ItemsSource = shortcut.Length > 0 ? shortcut.Split('+') : new[] { "Tray icon" };
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MarzInk.ico");
        if (stream != null)
        {
            var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Mark.Source = decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
        }
    }

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void Try_Click(object sender, RoutedEventArgs e)
    {
        Close();
        tryIt();
    }

    private void Later_Click(object sender, RoutedEventArgs e) => Close();
}
