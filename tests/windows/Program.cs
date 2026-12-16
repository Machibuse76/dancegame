using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PacDancegameDemo;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var app = new App();
        app.InitializeComponent();
        var window = new MainWindow();
        var root = (FrameworkElement)window.Content;
        T Get<T>(string name) where T : class => (T)window.FindName(name);
        Get<FrameworkElement>("Menu").Visibility = Visibility.Collapsed;
        Get<FrameworkElement>("Stage").Visibility = Visibility.Visible;
        var field = Get<FrameworkElement>("FieldContrast");
        var targets = Get<Canvas>("Receptors");
        void Layout(Size size)
        {
            root.Measure(size);
            root.Arrange(new Rect(new Point(0, 0), size));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            root.UpdateLayout();
        }

        Get<FrameworkElement>("Menu").Visibility = Visibility.Visible;
        Get<FrameworkElement>("Stage").Visibility = Visibility.Collapsed;
        foreach (double width in new[] { 860d, 1280d, 1920d })
        {
            foreach (bool duo in new[] { false, true })
            {
                Get<ColumnDefinition>("Player2DifficultyColumn").Width = duo ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
                Get<Border>("P2DifficultyCard").Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
                Get<TextBlock>("P1DifficultyName").Text = "SUPER EXTRA CHALLENGE";
                Get<TextBlock>("P2DifficultyName").Text = "DIFFICULT";
                Layout(new Size(width, width == 860 ? 570 : 720));
                CheckChartLabel("P1");
                if (duo) CheckChartLabel("P2");
            }
        }

        void CheckChartLabel(string player)
        {
            var label = Get<TextBlock>(player + "DifficultyName");
            var box = Get<Viewbox>(player + "ChartNameBox");
            var visible = label.TransformToAncestor(box).TransformBounds(new Rect(label.RenderSize));
            if (visible.Width <= 0 || visible.Height <= 10 ||
                visible.Right > box.ActualWidth + 1 || visible.Bottom > box.ActualHeight + 1)
                throw new Exception($"Chart label does not fit the {player} card.");
        }
        Console.WriteLine("PASS Windows WPF chart cards fit at compact and wide widths.");

        Get<FrameworkElement>("Menu").Visibility = Visibility.Collapsed;
        Get<FrameworkElement>("Stage").Visibility = Visibility.Visible;
        foreach (double width in new[] { 860d, 1024d, 1280d, 1920d })
        {
            var size = new Size(width, 720);
            Layout(size);
            Point origin = field.TranslatePoint(new Point(), root);
            double fieldWidth = field.ActualWidth;
            double[] xs = targets.Children.Cast<UIElement>().Select(Canvas.GetLeft).ToArray();
            if (window.FindResource("KickMascot") is not System.Windows.Media.DrawingImage)
                throw new Exception("Missing cartoon marquee artwork.");
            if (fieldWidth <= 0 || xs.Length != 4 || xs.Any(double.IsNaN))
                throw new Exception("The WPF layout was not initialized.");
            for (int i = 0; i < 20; i++)
            {
                Get<TextBlock>("StreakStatus").Text = i % 2 == 0 ? "NEXT 10" : "OVERDRIVE / 50";
                Get<TextBlock>("StreakValue").Text = i % 2 == 0 ? "1" : "200";
                Get<TextBlock>("Countdown").Text = i % 2 == 0 ? "" : "LEAVE STAGE?";
                Get<Grid>("StageIntro").Visibility = i % 2 == 0 ? Visibility.Visible : Visibility.Collapsed;
                Get<TextBlock>("StageIntroTitle").Text = "EXTRA STAGE";
                Get<TextBlock>("StageIntroLine").Text = "HERE WE GO!";
                Get<TextBlock>("StageIntroTrack").Text = new string('W', 70);
                Get<TextBlock>("Score").Text = (i * 50000).ToString("0000000");
                Get<TextBlock>("PlayingTitle").Text = i % 2 == 0 ? "Track" : new string('W', 65);
                Get<TextBlock>("Feedback").Text = i % 2 == 0 ? "" : "MARVELOUS";
                Get<Border>("StreakBanner").Opacity = i % 2 == 0 ? 0 : 1;
                Get<FrameworkElement>("BackdropVideo").Visibility = i % 2 == 0 ? Visibility.Visible : Visibility.Collapsed;
                Layout(size);
                Point current = field.TranslatePoint(new Point(), root);
                if (Math.Abs(field.ActualWidth - fieldWidth) > .001 || (current - origin).Length > .001 ||
                    !xs.SequenceEqual(targets.Children.Cast<UIElement>().Select(Canvas.GetLeft)))
                    throw new Exception($"Stage moved at viewport width {width} on HUD step {i}.");
            }
            Console.WriteLine($"PASS Windows WPF stage at {width:0}px");
        }
        Get<Grid>("Stage").Visibility = Visibility.Collapsed;
        Get<Grid>("Results").Visibility = Visibility.Visible;
        foreach (bool duo in new[] { false, true })
        {
            Get<Border>("GradeCard2").Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
            Get<ColumnDefinition>("ResultPlayer2Column").Width = duo ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            Get<TextBlock>("Grade").Text = "AAA";
            Get<TextBlock>("Grade2").Text = "AA";
            Get<TextBlock>("ResultChart1").Text = new string('W', 70);
            Get<TextBlock>("ResultChart2").Text = "CHALLENGE   •   19";
            Get<TextBlock>("RevealCaption").Text = "EXTRA STAGE UNLOCKED!";
            Layout(new Size(860, 480));
            foreach (string card in duo ? new[] { "GradeCard1", "GradeCard2" } : new[] { "GradeCard1" })
            {
                var el = Get<Border>(card);
                if (el.TransformToAncestor(root).TransformBounds(new Rect(el.RenderSize)) is var bounds &&
                    (bounds.Width < 180 || bounds.Left < 0 || bounds.Right > 860 || bounds.Top < 0 || bounds.Bottom > 480))
                    throw new Exception($"{card} is clipped at the compact cabinet size.");
            }
        }
        Console.WriteLine("PASS Windows WPF cabinet result cards fit single and versus layouts.");
        window.Close();
        app.Shutdown();
    }
}
