using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private readonly Dictionary<(int Index, double Bpm, double Beat), ChartRadar> radarProfiles = new();
    private SongItem? radarSong;
    private TextBlock chartRadarHeading = null!;
    private Border chartRadarBox = null!;
    private RadarLine chartRadarOne = null!, chartRadarTwo = null!;

    private void InitializeChartRadar()
    {
        var content = new StackPanel();
        chartRadarHeading = new TextBlock
        {
            Text = "CHART RADAR", FontSize = 12, FontWeight = FontWeights.Black,
            Foreground = Brushes.Gold, Margin = new(0, 0, 0, 2), TextTrimming = TextTrimming.CharacterEllipsis
        };
        content.Children.Add(chartRadarHeading);
        chartRadarOne = new("P1", Color.FromRgb(95, 244, 228));
        chartRadarTwo = new("P2", Color.FromRgb(255, 158, 204));
        content.Children.Add(chartRadarOne.View);
        content.Children.Add(chartRadarTwo.View);
        chartRadarBox = new Border
        {
            Child = content, Background = new SolidColorBrush(Color.FromRgb(38, 21, 65)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(153, 110, 182)), BorderThickness = new(1),
            Padding = new(6, 3, 6, 2), Margin = new(0, 6, 0, 0), CornerRadius = new(8),
            Visibility = Visibility.Collapsed
        };
        if (BestOnMenu.Parent is StackPanel trackInfo) trackInfo.Children.Add(chartRadarBox);
    }

    private void RefreshChartRadar()
    {
        if (!ReferenceEquals(radarSong, selectedSong))
        {
            radarSong = selectedSong;
            radarProfiles.Clear();
        }
        chartRadarBox.Visibility = ChartAt(player1Index) is null ? Visibility.Collapsed : Visibility.Visible;
        chartRadarHeading.Text = practice ? "CHART RADAR  /  PRACTICE SAMPLE" : "CHART RADAR";
        chartRadarHeading.ToolTip = practice ? "Estimated from a 30-second sample of the generated pattern." : "Profile of the selected authored chart.";
        PaintRadar(chartRadarOne, player1Index);
        if (duo) PaintRadar(chartRadarTwo, player2Index);
        else chartRadarTwo.View.Visibility = Visibility.Collapsed;
    }

    private void PaintRadar(RadarLine line, int index)
    {
        if (ChartAt(index) is not Chart chart) { line.View.Visibility = Visibility.Collapsed; return; }
        var key = (index, practice ? settings.Bpm : 0d, practice ? settings.FirstBeatSeconds : 0d);
        if (!radarProfiles.TryGetValue(key, out ChartRadar profile))
        {
            if (radarProfiles.Count >= 24) radarProfiles.Clear();
            radarProfiles[key] = profile = practice ? ChartRadar.ForPractice(index, settings.Bpm, settings.FirstBeatSeconds) : ChartRadar.Measure(chart.Steps);
        }
        line.View.Visibility = Visibility.Visible;
        line.Paint(profile);
    }

    private sealed class RadarLine
    {
        private static readonly string[] labels = ["JUMPS", "HOLDS", "SPEED", "STAMINA"];
        private static readonly string[] help = ["Rows with two or more simultaneous panels", "Number of hold arrows",
            "Peak step rows per second over two seconds", "Longest run with at most half a second between steps"];
        private readonly TextBlock[] values = new TextBlock[4];
        private readonly Grid[] barTracks = new Grid[4];
        private ChartRadar? shown;
        private readonly string player;
        public Grid View { get; } = new() { ClipToBounds = true, Height = 34 };

        public RadarLine(string player, Color color)
        {
            this.player = player;
            var accent = new SolidColorBrush(color);
            var rail = new SolidColorBrush(Color.FromRgb(81, 55, 108));
            View.ColumnDefinitions.Add(new ColumnDefinition { Width = new(24) });
            View.ColumnDefinitions.Add(new ColumnDefinition());
            View.Children.Add(new TextBlock
            {
                Text = player, Foreground = accent, FontWeight = FontWeights.Black, FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            });
            var tiles = new UniformGrid { Columns = 4 };
            Grid.SetColumn(tiles, 1);
            View.Children.Add(tiles);
            for (int i = 0; i < labels.Length; i++)
            {
                var tile = new StackPanel { Margin = new(2, 0, 2, 1), ToolTip = help[i] };
                var label = new TextBlock
                {
                    Text = labels[i], Foreground = Brushes.Lavender, FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis,
                    TextAlignment = TextAlignment.Center
                };
                var value = values[i] = new TextBlock
                {
                    Foreground = accent, FontWeight = FontWeights.Black, FontSize = 13,
                    TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
                };
                var track = barTracks[i] = new Grid { Height = 3, Background = rail, Margin = new(0, 1, 0, 0) };
                track.ColumnDefinitions.Add(new ColumnDefinition());
                track.ColumnDefinitions.Add(new ColumnDefinition());
                track.Children.Add(new Border { Background = accent });
                tile.Children.Add(label);
                tile.Children.Add(value);
                tile.Children.Add(track);
                tiles.Children.Add(tile);
            }
        }

        public void Paint(ChartRadar profile)
        {
            if (shown == profile) return;
            shown = profile;
            string[] text = [profile.Jumps.ToString("N0"), profile.Holds.ToString("N0"), $"{profile.Speed:0.#}/s", $"{profile.Stamina:0.#}s"];
            double[] bars = [profile.Jumps * 4d / Math.Max(1, profile.Rows), profile.Holds * 4d / Math.Max(1, profile.Panels),
                profile.Speed / 8, profile.Stamina / 30];
            for (int i = 0; i < labels.Length; i++)
            {
                values[i].Text = text[i];
                AutomationProperties.SetName(values[i], $"{player} {labels[i]}: {text[i]}. {help[i]}");
                double fill = Math.Clamp(bars[i], 0, 1);
                barTracks[i].ColumnDefinitions[0].Width = new GridLength(fill, GridUnitType.Star);
                barTracks[i].ColumnDefinitions[1].Width = new GridLength(1 - fill, GridUnitType.Star);
            }
        }
    }
}
