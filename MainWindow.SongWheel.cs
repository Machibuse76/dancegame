using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private readonly MenuHookPlayer preview = new();
    private readonly PadJoinGate joinGate = new();
    private IReadOnlyList<SongItem> librarySongs = [];
    private int songIndex = -1, wheelDirection;
    private readonly SongReel reel = new();
    private int drawnSong = int.MinValue;
    private AttractPreview hookTags;
    private readonly Dictionary<string, ImageSource> wheelArt = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, BitmapSource?> videoJackets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> videoJacketOrder = new();
    private bool loadingJackets;

    private void MoveWheel(int direction)
    {
        if (librarySongs.Count < 2 || !TrackSelectOpen || MarathonWheelLocked) return;
        wheelDirection = librarySongs.Count == 2 ? 1 : direction;
        songIndex = SongWheelRules.Wrap(songIndex + direction, librarySongs.Count);
        cabinetSounds.Play(CabinetCue.Wheel);
        SelectTrack();
    }

    private bool TrackSelectOpen => Menu.IsVisible && !inStage && !Attract.IsVisible && !awaitAttractNeutral &&
        !ModifiersOpen && !PadOptions.IsVisible && !ScoreOverlay.IsVisible && !calibrating && !pairing && !calibratingTiming;

    private bool CanJoin => IsActive && TrackSelectOpen && !duo && arcade is null && marathon is null;

    private void InitializeSongWheel()
    {
        ReelHost.Children.Add(reel);
        Menu.IsVisibleChanged += (_, _) => LoadVisibleJackets();
        reel.Browse += direction =>
        {
            lastActivity = interfaceClock.Elapsed.TotalSeconds;
            MoveWheel(direction);
        };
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
        string info = charts.Count == 0 ? "NO PLAYABLE CHART" :
            $"{(practice && estimatedBpm ? "~" : "")}{(practice ? settings.Bpm : charts[0].Bpm):0.##} BPM   •   " +
            $"{charts.Count} {(charts.Count == 1 ? "CHART" : "CHARTS")}";
        if (drawnSong == songIndex)
        {
            reel.UpdateDetails(info);
            return;
        }
        drawnSong = songIndex;
        var entries = SongWheelRules.ReelSlots(librarySongs.Count).Select(offset =>
        {
            var item = ReelSong(offset);
            return new ReelEntry(offset, item?.Name ?? "NO SONGS FOUND", Thumbnail(item));
        });
        reel.SetEntries(entries, info, wheelDirection);
        wheelDirection = 0;
        LoadVisibleJackets();
    }

    private SongItem? ReelSong(int offset)
    {
        int i = SongWheelRules.Wrap(songIndex + offset, librarySongs.Count);
        return i >= 0 && i < librarySongs.Count ? librarySongs[i] : null;
    }

    private static string? JacketVideo(SongItem? song) => song?.ImagePath is null ? song?.VideoPath : null;
    private BitmapSource? FrameJacket(SongItem? song) =>
        JacketVideo(song) is { } path && videoJackets.TryGetValue(path, out var frame) ? frame : null;

    // Decode one at a time, starting with the selected track. Recheck the
    // current wheel after each result so previously browsed songs don't queue up.
    private async void LoadVisibleJackets()
    {
        if (loadingJackets) return;
        loadingJackets = true;
        try
        {
            while (Menu.IsVisible && !inStage && !Attract.IsVisible && !Dispatcher.HasShutdownStarted)
            {
                string? path = SongWheelRules.ReelSlots(librarySongs.Count)
                    .OrderBy(offset => Math.Abs(offset))
                    .Select(offset => JacketVideo(ReelSong(offset)))
                    .FirstOrDefault(video => video is not null && !videoJackets.ContainsKey(video));
                if (path is null) break;
                var frame = await VideoJacket.ExtractAsync(path);
                if (Dispatcher.HasShutdownStarted) break;
                if (videoJacketOrder.Count >= 64) videoJackets.Remove(videoJacketOrder.Dequeue());
                videoJacketOrder.Enqueue(path);
                videoJackets[path] = frame;
                if (frame is null) continue;
                // Don't rebuild the reel or replay its animation when art arrives.
                foreach (int offset in SongWheelRules.ReelSlots(librarySongs.Count))
                    if (string.Equals(JacketVideo(ReelSong(offset)), path, StringComparison.OrdinalIgnoreCase))
                        reel.UpdateArtwork(offset, frame);
                if (string.Equals(JacketVideo(selectedSong), path, StringComparison.OrdinalIgnoreCase))
                    Cover.Source = frame;
            }
        }
        finally { loadingJackets = false; }
    }

    private ImageSource Thumbnail(SongItem? song)
    {
        var fallback = (ImageSource)FindResource("KickMascot");
        if (song?.ImagePath is not { } path) return FrameJacket(song) ?? fallback;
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
        if (!TrackSelectOpen || MarathonWheelLocked || charts.Count == 0 || (player == 2 && !duo)) return;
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
            back.IsEnabled = !MarathonWheelLocked && index > 0;
            next.IsEnabled = !MarathonWheelLocked && index >= 0 && index < charts.Count - 1;
        }
    }

    private void PreviewSong()
    {
        if (selectedSong is { } song && Menu.IsVisible && !inStage && !Results.IsVisible &&
            !Attract.IsVisible && !ModifiersOpen && !PadOptions.IsVisible && !ScoreOverlay.IsVisible && !calibratingTiming && !calibrating && IsActive)
            preview.Queue(song, hookTags, new(song.PreviewStart, song.PreviewLength), interfaceClock.Elapsed.TotalSeconds);
        else preview.Stop();
    }
}
