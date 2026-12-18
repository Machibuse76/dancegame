using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private readonly Dictionary<(int Index, double Bpm, double Beat), GrooveRadar> radarProfiles = new();
    private SongItem? radarSong;
    private TextBlock chartRadarHeading = null!, chartRadarBpm = null!;
    private Border chartRadarBox = null!;
    private StackPanel chartRadarLegend = null!;
    private StackPanel chartRadarRows = null!;
    private Polygon chartRadarOne = null!, chartRadarTwo = null!;
    private (int One, int Two, int Count, int Offset)? renderedDifficulty;
    private (GrooveRadar One, GrooveRadar? Two)? renderedRadar;

    private static readonly Brush GoldRadar = Brushes.Gold;
    private static readonly Brush CyanRadar = FrozenBrush(129, 255, 240);
    private static readonly Brush PinkRadar = FrozenBrush(255, 173, 229);
    private static readonly FontFamily RadarFont = new("Arial Black, Segoe UI");
    private static readonly Point RadarCenter = new(207, 61);
    private static readonly PointCollection RadarPip = CreateRadarPip();
    private const int VisibleRadarLevels = 5;

    private void InitializeChartRadar()
    {
        var content = new Grid();
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition());
        chartRadarHeading = RadarText("GROOVE RADAR", 12, GoldRadar);
        chartRadarHeading.Margin = new(3, 0, 3, 1);
        var header = new DockPanel();
        chartRadarLegend = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
        chartRadarLegend.Children.Add(RadarText("P1", 10, CyanRadar));
        var p2Key = RadarText("P2", 10, PinkRadar);
        p2Key.Margin = new(5, 0, 3, 0);
        chartRadarLegend.Children.Add(p2Key);
        DockPanel.SetDock(chartRadarLegend, Dock.Right);
        header.Children.Add(chartRadarLegend);
        header.Children.Add(chartRadarHeading);
        content.Children.Add(header);

        var canvas = new Canvas { Width = 306, Height = 112 };
        var dial = new Ellipse
        {
            Width = 86, Height = 86, Stroke = GoldRadar, StrokeThickness = 2,
            Fill = new LinearGradientBrush(Color.FromRgb(89, 53, 31), Color.FromRgb(8, 19, 39), 90)
        };
        Place(canvas, dial, RadarCenter.X - 43, RadarCenter.Y - 43);
        foreach (double ring in new[] { .33, .66, 1d })
            canvas.Children.Add(new Polygon { Points = RadarPoints([ring, ring, ring, ring, ring]),
                Stroke = FrozenBrush(123, 106, 83), StrokeThickness = .8 });
        for (int i = 0; i < 5; i++)
        {
            Point end = RadarPoint(i, 1);
            canvas.Children.Add(new Line { X1 = RadarCenter.X, Y1 = RadarCenter.Y, X2 = end.X, Y2 = end.Y,
                Stroke = FrozenBrush(135, 117, 94), StrokeThickness = .8 });
            Place(canvas, new Ellipse { Width = 4, Height = 4, Fill = GoldRadar }, end.X - 2, end.Y - 2);
        }
        chartRadarOne = new Polygon { Stroke = CyanRadar, StrokeThickness = 1.7, Fill = FrozenBrush(71, 225, 254, 90) };
        chartRadarTwo = new Polygon { Stroke = PinkRadar, StrokeThickness = 1.7,
            StrokeDashArray = new([2d, 1.7]), Fill = FrozenBrush(255, 96, 205, 54) };
        canvas.Children.Add(chartRadarOne);
        canvas.Children.Add(chartRadarTwo);
        RadarLabel("STREAM", 174, 3, 66, "Average step rows per second.");
        RadarLabel("CHAOS", 244, 37, 61, "Share of rows that land between beats.");
        RadarLabel("FREEZE", 239, 96, 65, "Share of panels that start a hold.");
        RadarLabel("AIR", 119, 96, 55, "Share of rows with two or more arrows at once.");
        RadarLabel("VOLTAGE", 93, 37, 74, "Peak step rows per second.");

        const double bpmX = 51, bpmY = 60;
        for (int i = 0; i <= 12; i++)
        {
            double angle = (44 + 22 * i) * Math.PI / 180;
            var tick = new Line { X1 = bpmX + 31 * Math.Cos(angle), Y1 = bpmY + 31 * Math.Sin(angle),
                X2 = bpmX + 37 * Math.Cos(angle), Y2 = bpmY + 37 * Math.Sin(angle),
                Stroke = i < 9 ? GoldRadar : PinkRadar, StrokeThickness = 2.5, Opacity = .44 + .04 * i };
            canvas.Children.Add(tick);
        }
        Place(canvas, new Ellipse { Width = 62, Height = 62, Stroke = GoldRadar, StrokeThickness = 2,
            Fill = FrozenBrush(15, 25, 42) }, bpmX - 31, bpmY - 31);
        chartRadarBpm = RadarText("—", 21, GoldRadar);
        var bpmFit = new Viewbox { Width = 54, Height = 23, StretchDirection = StretchDirection.DownOnly, Child = chartRadarBpm };
        Place(canvas, bpmFit, bpmX - 27, bpmY - 18);
        Place(canvas, new TextBlock { Text = "BPM", Width = 52, FontSize = 10, FontWeight = FontWeights.Black,
            TextAlignment = TextAlignment.Center, Foreground = GoldRadar }, bpmX - 26, bpmY + 7);
        var plot = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = canvas };
        Grid.SetRow(plot, 1);
        content.Children.Add(plot);
        chartRadarRows = new StackPanel { Margin = new(3, 1, 3, 2), Visibility = Visibility.Collapsed };
        RadarLevelsHost.Children.Add(chartRadarRows);
        chartRadarBox = new Border
        {
            Child = content, Background = FrozenBrush(7, 31, 44),
            BorderBrush = FrozenBrush(54, 174, 168), BorderThickness = new(1),
            Padding = new(4, 1, 4, 1), CornerRadius = new(7),
            Focusable = false, Visibility = Visibility.Collapsed
        };
        RadarPlotHost.Children.Add(chartRadarBox);

        void RadarLabel(string label, double x, double y, double width, string help)
        {
            var text = RadarText(label, 11, Brushes.Wheat);
            text.TextAlignment = TextAlignment.Center;
            text.ToolTip = help;
            Place(canvas, new Border { Width = width, CornerRadius = new(6), Child = text,
                Background = FrozenBrush(20, 29, 43), BorderBrush = FrozenBrush(140, 111, 61),
                BorderThickness = new(1) }, x, y);
        }
    }

    private void RefreshChartRadar()
    {
        if (!ReferenceEquals(radarSong, selectedSong))
        {
            radarSong = selectedSong;
            radarProfiles.Clear();
            renderedDifficulty = null;
        }
        if (ChartAt(player1Index) is not Chart chart)
        {
            chartRadarBox.Visibility = chartRadarRows.Visibility = Visibility.Collapsed;
            RadarPlotRow.Height = new(0);
            return;
        }

        if (chartRadarBox.Visibility != Visibility.Visible)
        {
            chartRadarBox.Visibility = chartRadarRows.Visibility = Visibility.Visible;
            RadarPlotRow.Height = new(1, GridUnitType.Star);
            RadarPlotRow.MaxHeight = 139;
        }
        int two = duo && ChartAt(player2Index) is not null ? player2Index : -1;
        chartRadarHeading.Text = practice ? "GROOVE RADAR  /  PRACTICE ESTIMATE" : "GROOVE RADAR";
        chartRadarHeading.ToolTip = practice ? "Based on a 30-second sample of the generated pattern." :
            "Based on the selected step chart. In versus, cyan is P1 and pink is P2.";
        chartRadarBpm.Text = (practice && estimatedBpm ? "~" : "") +
            (practice ? settings.Bpm : chart.Bpm).ToString("0.##", CultureInfo.InvariantCulture);
        AutomationProperties.SetName(chartRadarBpm, $"Starting tempo: {chartRadarBpm.Text} beats per minute");

        GrooveRadar one = Profile(player1Index, chart);
        GrooveRadar? second = ChartAt(two) is Chart secondChart ? Profile(two, secondChart) : null;
        if (renderedRadar != (one, second))
        {
            renderedRadar = (one, second);
            PaintPolygon(chartRadarOne, one, "Player 1");
            chartRadarTwo.Visibility = chartRadarLegend.Visibility = second.HasValue ? Visibility.Visible : Visibility.Collapsed;
            if (second.HasValue) PaintPolygon(chartRadarTwo, second.Value, "Player 2");
        }

        int offset = Math.Clamp(player1Index - 2, 0, Math.Max(0, charts.Count - VisibleRadarLevels));
        if (two >= 0 && Math.Abs(two - player1Index) < VisibleRadarLevels)
            offset = Math.Clamp(offset, Math.Max(0, Math.Max(two, player1Index) - (VisibleRadarLevels - 1)), Math.Min(two, player1Index));
        if (renderedDifficulty == (player1Index, two, charts.Count, offset)) return;
        renderedDifficulty = (player1Index, two, charts.Count, offset);
        chartRadarRows.Children.Clear();
        int meterScale = charts.Any(c => c.Meter > 10) ? 20 : 10;
        for (int i = offset; i < Math.Min(offset + VisibleRadarLevels, charts.Count); i++)
            chartRadarRows.Children.Add(DifficultyRow(charts[i], i, meterScale, i == player1Index, i == two));
    }

    private GrooveRadar Profile(int index, Chart chart)
    {
        var key = (index, practice ? settings.Bpm : 0d, practice ? settings.FirstBeatSeconds : 0d);
        if (radarProfiles.TryGetValue(key, out GrooveRadar radar)) return radar;
        if (radarProfiles.Count >= 24) radarProfiles.Clear();
        return radarProfiles[key] = practice ? ChartRadar.GrooveForPractice(index, settings.Bpm, settings.FirstBeatSeconds)
            : ChartRadar.GrooveForChart(chart);
    }

    private static Point RadarPoint(int axis, double reach)
    {
        double angle = (axis * 72 - 90) * Math.PI / 180;
        return new(RadarCenter.X + 41 * Math.Cos(angle) * reach, RadarCenter.Y + 41 * Math.Sin(angle) * reach);
    }

    private static PointCollection RadarPoints(double[] axes) =>
        new(axes.Select((value, axis) => RadarPoint(axis, value)));

    private static void PaintPolygon(Polygon shape, GrooveRadar profile, string player)
    {
        shape.Points = RadarPoints(profile.Clockwise());
        string info = $"{player}: Stream {profile.Stream:P0}, Voltage {profile.Voltage:P0}, Chaos {profile.Chaos:P0}, " +
            $"Freeze {profile.Freeze:P0}, Air {profile.Air:P0}";
        var detail = profile.Detail;
        shape.ToolTip = $"{info}\n{detail.Jumps:N0} jumps • {detail.Holds:N0} holds • {detail.Speed:0.#} peak steps/s • {detail.Stamina:0.#}s longest run";
        AutomationProperties.SetName(shape, info);
    }

    private Border DifficultyRow(Chart chart, int index, int meterScale, bool one, bool two)
    {
        string name = string.IsNullOrWhiteSpace(chart.Name) ? "CUSTOM" : chart.Name.ToUpperInvariant();
        Brush accent = name switch
        {
            "BEGINNER" or "NOVICE" => CyanRadar,
            "BASIC" or "EASY" => GoldRadar,
            "DIFFICULT" or "MEDIUM" => FrozenBrush(255, 168, 185),
            "EXPERT" or "HARD" => FrozenBrush(154, 255, 145),
            "CHALLENGE" or "ONI" or "EDIT" => FrozenBrush(217, 177, 255),
            _ => Brushes.Wheat
        };
        int level = chart.Meter > 0 ? chart.Meter : practice ? index + 1 : 0;
        var row = new Grid { Height = 17, Margin = new(3, 0, 3, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new(33) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new(99) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new(32) });

        var players = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (one) players.Children.Add(RadarText("P1", 9, CyanRadar));
        if (two) players.Children.Add(RadarText("P2", 9, PinkRadar));
        row.Children.Add(players);
        var title = RadarText(name, 13, accent);
        title.FontStyle = FontStyles.Italic;
        Grid.SetColumn(title, 1);
        row.Children.Add(title);

        var pips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var meterTrack = FrozenBrush(60, 81, 94);
        int litPips = (int)Math.Ceiling(10d * Math.Clamp(level, 0, meterScale) / meterScale);
        for (int j = 0; j < 10; j++)
        {
            var pip = new Polygon { Points = RadarPip,
                Fill = j < litPips ? accent : meterTrack,
                Margin = new(0, 0, 1, 0) };
            pips.Children.Add(pip);
        }
        Grid.SetColumn(pips, 2);
        row.Children.Add(pips);

        var rating = RadarText(level > 0 ? level.ToString(CultureInfo.InvariantCulture) : "—", 12, accent);
        rating.TextAlignment = TextAlignment.Right;
        Grid.SetColumn(rating, 3);
        row.Children.Add(rating);
        var border = new Border
        {
            Child = row, CornerRadius = new(3), BorderThickness = new(1),
            BorderBrush = one ? CyanRadar : two ? PinkRadar : Brushes.Transparent,
            Background = one || two ? FrozenBrush(20, 65, 84) : FrozenBrush(7, 24, 38)
        };
        AutomationProperties.SetName(border, $"{(one ? "P1 selected. " : "")}{(two ? "P2 selected. " : "")}{name}, " +
            (level > 0 ? $"level {level}" : "unrated"));
        return border;
    }

    private static TextBlock RadarText(string value, double size, Brush foreground) => new()
    {
        Text = value, FontSize = size, FontFamily = RadarFont, FontWeight = FontWeights.Black,
        Foreground = foreground, TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static void Place(Canvas host, UIElement item, double x, double y)
    {
        Canvas.SetLeft(item, x);
        Canvas.SetTop(item, y);
        host.Children.Add(item);
    }

    private static PointCollection CreateRadarPip()
    {
        var points = new PointCollection([new(0, 0), new(4, 0), new(8, 5), new(4, 10), new(0, 10), new(4, 5)]);
        points.Freeze();
        return points;
    }

    private static SolidColorBrush FrozenBrush(byte r, byte g, byte b, byte a = 255)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
