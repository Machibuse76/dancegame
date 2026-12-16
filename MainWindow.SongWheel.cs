using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PacDancegameDemo.Models;
using Rectangle = System.Windows.Shapes.Rectangle;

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

    private void RefreshMeter()
    {
        DifficultyMeter.Children.Clear();
        if (DifficultyList.SelectedItem is not Chart chart) return;
        int range = practice ? 3 : 20;
        int active = Math.Clamp(practice ? DifficultyList.SelectedIndex + 1 : chart.Meter, 0, range);
        if (active == 0) return;
        for (int i = 0; i < range; i++)
            DifficultyMeter.Children.Add(new Rectangle
            {
                Width = 5, Height = 10, Margin = new Thickness(1, 0, 0, 0),
                RadiusX = 1.2, RadiusY = 1.2,
                Fill = i < active ? Brushes.Gold : Brushes.Transparent,
                Stroke = i < active ? Brushes.Gold : Brushes.MediumOrchid, StrokeThickness = 1
            });
        AutomationProperties.SetName(DifficultyMeter, practice ? $"Practice difficulty {active} of {range}" : $"Chart level {chart.Meter}");
    }

    private void PreviewSong()
    {
        if (selectedSong is { } song && Menu.IsVisible && !inStage && !Results.IsVisible &&
            !Attract.IsVisible && !PadOptions.IsVisible && !calibratingTiming && !calibrating && IsActive)
            preview.Queue(song.FilePath, hookTags, new(song.PreviewStart, song.PreviewLength), interfaceClock.Elapsed.TotalSeconds);
        else preview.Stop();
    }
}
