using System.IO;
using System.Windows;
using PacDancegameDemo.Models;
using IOPath = System.IO.Path;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private IReadOnlyList<SongItem> allSongShelf = [];
    private SongItem? lastAllSong;
    private bool firstStepShelf;

    private void AddFirstStepTracks(List<SongItem> songs)
    {
        foreach (var track in StarterPack.Tracks)
        {
            try
            {
                string directory = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PacDancegameDemo", "starter-audio");
                Directory.CreateDirectory(directory);
                string path = IOPath.Combine(directory, track.Slug + ".wav");
                long expected = (long)Math.Ceiling(track.Duration * 22050) * 2 + 44;
                if (!File.Exists(path) || new FileInfo(path).Length != expected)
                {
                    string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllBytes(temporary, StarterPack.Wave(track));
                        File.Move(temporary, path, overwrite: true);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                }
                songs.Add(new SongItem
                {
                    Name = track.Name, FilePath = path, IsDemo = true, BuiltInCharts = [track.Chart],
                    PracticeBpm = track.Chart.Bpm, PreviewStart = 4 * 60 / track.Chart.Bpm,
                    TrainingTip = track.Chart.Meter == 1 ? "LEARN TAPS AND HOLDS" : "TRY TWO-PANEL JUMPS"
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private void OnFirstStepClick(object sender, RoutedEventArgs e) => ToggleFirstStep();

    private void ToggleFirstStep()
    {
        if (!TrackSelectOpen || MarathonWheelLocked || !allSongShelf.Any(song => song.IsDemo)) return;
        if (!firstStepShelf) lastAllSong = selectedSong;
        firstStepShelf = !firstStepShelf;
        librarySongs = firstStepShelf
            ? allSongShelf.Where(song => song.IsDemo).OrderBy(song => (song.BuiltInCharts ?? Showcase.Charts)[0].Meter).ToArray()
            : allSongShelf;
        FirstStepButton.Content = firstStepShelf ? "ALL SONGS" : "FIRST STEP";
        WheelHeading.Text = firstStepShelf ? "✦  FIRST STEP" : "✦  SONG WHEEL";
        var target = firstStepShelf ? librarySongs.FirstOrDefault() : lastAllSong;
        songIndex = Math.Max(0, librarySongs.ToList().IndexOf(target!));
        drawnSong = int.MinValue; // Shelf may change even when the slot number is the same.
        wheelDirection = 0;
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
        SelectTrack();
    }
}
