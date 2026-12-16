using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private readonly MenuHookPlayer preview = new();
    private readonly PadJoinGate joinGate = new();
    private IReadOnlyList<SongItem> librarySongs = [];
    private int songIndex = -1, wheelDirection;
    private AttractPreview hookTags;
    private readonly Dictionary<string, ImageSource> wheelArt = new(StringComparer.OrdinalIgnoreCase);

    private void MoveWheel(int direction)
    {
        if (librarySongs.Count < 2 || !TrackSelectOpen) return;
        wheelDirection = direction;
        songIndex = SongWheelRules.Wrap(songIndex + direction, librarySongs.Count);
        SelectTrack();
    }

    private bool TrackSelectOpen => Menu.IsVisible && !inStage && !Attract.IsVisible && !awaitAttractNeutral &&
        !PadOptions.IsVisible && !calibrating && !pairing && !calibratingTiming;

    private bool CanJoin => IsActive && TrackSelectOpen && !duo && arcade is null;

    private void OnWheelNeighbor(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int direction))
        {
            lastActivity = interfaceClock.Elapsed.TotalSeconds;
            MoveWheel(direction);
        }
    }

    private void OnSongWheelScroll(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0 || !TrackSelectOpen) return;
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        MoveWheel(e.Delta < 0 ? 1 : -1);
        e.Handled = true;
    }

    private void SyncWheel()
    {
        var (prior, next) = SongWheelRules.Neighbors(songIndex, librarySongs.Count);
        Put(prior, PriorTrackCard, PriorTrackArt, PriorTrackName);
        Put(next, NextTrackCard, NextTrackArt, NextTrackName);
        CurrentTrackName.Text = selectedSong?.Name ?? "NO SONGS FOUND";
        CurrentTrackArt.Source = Thumbnail(selectedSong);
        CurrentTrackStats.Text = charts.Count == 0 ? "NO PLAYABLE CHART" :
            $"{(practice ? settings.Bpm : charts[0].Bpm):0.##} BPM   •   {charts.Count} {(charts.Count == 1 ? "CHART" : "CHARTS")}";
        var travel = (TranslateTransform)CurrentTrackCard.RenderTransform;
        if (wheelDirection != 0 && SystemParameters.ClientAreaAnimation)
            travel.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(wheelDirection * 14, 0,
                TimeSpan.FromMilliseconds(165)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        wheelDirection = 0;

        void Put(int index, Button card, Image art, TextBlock label)
        {
            card.Visibility = index < 0 ? Visibility.Hidden : Visibility.Visible;
            if (index < 0) { art.Source = null; label.Text = ""; return; }
            var song = librarySongs[index];
            label.Text = song.Name;
            art.Source = Thumbnail(song);
        }
    }

    private ImageSource Thumbnail(SongItem? song)
    {
        var fallback = (ImageSource)FindResource("KickMascot");
        if (song?.ImagePath is not { } path) return fallback;
        if (wheelArt.TryGetValue(path, out var image)) return image;
        image = (ImageSource?)ReadImage(path, 160) ?? fallback;
        if (wheelArt.Count >= 24) wheelArt.Remove(wheelArt.Keys.First());
        wheelArt[path] = image;
        return image;
    }

    private int player1Index = -1;
    private Chart? SelectedChart => ChartAt(player1Index);
    private Chart? ChartAt(int index) => index >= 0 && index < charts.Count ? charts[index] : null;

    private void OnChartArrow(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || tag.Split(':') is not [var player, var move]) return;
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        MoveChart(player == "2" ? 2 : 1, move == "-1" ? -1 : 1);
    }

    private void MoveChart(int player, int move)
    {
        if (!TrackSelectOpen || charts.Count == 0 || (player == 2 && !duo)) return;
        if (player == 2)
            player2Index = Math.Clamp(player2Index + move, 0, charts.Count - 1);
        else
        {
            player1Index = Math.Clamp(player1Index + move, 0, charts.Count - 1);
            RefreshTrackDetails();
        }
        UpdateArcadeMenu();
    }

    private void RefreshChartCards()
    {
        Player2DifficultyColumn.Width = duo ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        P2DifficultyCard.Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
        Paint(player1Index, P1DifficultyName, P1ChartLevel, P1ChartMeter, P1ChartHint, P1ChartBack, P1ChartNext, "P1");
        if (duo)
            Paint(player2Index, P2DifficultyName, P2ChartLevel, P2ChartMeter, P2ChartHint, P2ChartBack, P2ChartNext, "P2");

        void Paint(int index, TextBlock name, TextBlock level, ProgressBar meter, TextBlock hint, Button back, Button next, string player)
        {
            var chart = ChartAt(index);
            name.Text = chart is { Name.Length: > 0 } ? chart.Name.ToUpperInvariant() : chart is null ? "NO CHART" : "CUSTOM";
            int? rating = chart?.Meter > 0 ? chart.Meter : practice && chart is not null ? index + 1 : null;
            level.Text = rating is int value ? value.ToString() : "—";
            meter.Maximum = practice ? 3 : 20;
            meter.Value = Math.Clamp(rating ?? 0, 0, meter.Maximum);
            hint.Text = chart is null ? $"{player} DIFFICULTY" :
                $"{player} {(practice ? "PRACTICE" : "DIFFICULTY")}  •  {index + 1}/{charts.Count}";
            AutomationProperties.SetName(meter, rating is int rank ? $"{player} difficulty level {rank}" : $"{player} difficulty unrated");
            back.IsEnabled = index > 0;
            next.IsEnabled = index >= 0 && index < charts.Count - 1;
        }
    }

    private void PreviewSong()
    {
        if (selectedSong is { } song && Menu.IsVisible && !inStage && !Results.IsVisible &&
            !Attract.IsVisible && !PadOptions.IsVisible && !calibratingTiming && !calibrating && IsActive)
            preview.Queue(song.FilePath, hookTags, new(song.PreviewStart, song.PreviewLength), interfaceClock.Elapsed.TotalSeconds);
        else preview.Stop();
    }
}
