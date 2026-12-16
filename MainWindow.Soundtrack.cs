using System.Windows;
using System.Windows.Media;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private MediaPlayer player = new();
    private int stageSourceIndex;
    private double stageOpenDeadline;
    private bool stageOpening, manualBpm, manualBeat, estimatedBpm;
    private string sourceLabel = "";

    private void OpenStageSource()
    {
        StopStageLeds();
        var old = player;
        player = new MediaPlayer();
        old.Close();
        stageOpening = false;
        if (selectedSong is not { } song || stageSourceIndex >= song.PlaybackFiles.Count)
        {
            ShowProblem("No playable soundtrack. Add an MP4 with audio or an MP3/WAV backup.");
            return;
        }

        string source = song.PlaybackFiles[stageSourceIndex++];
        var opening = player;
        stageOpening = true;
        stageOpenDeadline = interfaceClock.Elapsed.TotalSeconds + 5;
        opening.MediaOpened += async (_, _) =>
        {
            if (!inStage || player != opening || !stageOpening) return;
            if (!SongSoundtrack.Usable(opening)) { OpenStageSource(); return; }
            stageOpening = false;
            OpenStageLeds(source, opening.NaturalDuration.TimeSpan.TotalSeconds);
            var tempo = await SongSoundtrack.TempoFor(song, source, 2.5);
            if (!inStage || player != opening || !ReferenceEquals(song, selectedSong)) return;
            SetTrackTiming(song, source, tempo);
            StageSoundtrackVideo.Source = SongSoundtrack.Picture(opening);
            StageSoundtrackVideo.Visibility = StageSoundtrackVideo.Source is null ? Visibility.Collapsed : Visibility.Visible;
            PrepareRound();
        };
        opening.MediaFailed += (_, _) =>
        {
            if (!inStage || player != opening) return;
            if (!started && round is null) OpenStageSource();
            else ShowProblem("The soundtrack stopped unexpectedly. Check the MP4/MP3 file and try again.");
        };
        opening.MediaEnded += (_, _) => { if (player == opening) FinishRound(); };
        if (!SongSoundtrack.Open(opening, source) && player == opening) OpenStageSource();
    }

    private async void OnPreviewSourceOpened(SongItem song, string source)
    {
        if (!ReferenceEquals(song, selectedSong)) return;
        SetTrackTiming(song, source, null, updateTiming: false);
        var tempo = await SongSoundtrack.TempoFor(song, source, 12);
        if (!ReferenceEquals(song, selectedSong) || !Menu.IsVisible || inStage || Attract.IsVisible ||
            !string.Equals(preview.OpenSource, source, StringComparison.OrdinalIgnoreCase)) return;
        SetTrackTiming(song, source, tempo);
    }

    private void SetTrackTiming(SongItem song, string source, TempoEstimate? tempo, bool updateTiming = true)
    {
        sourceLabel = System.IO.Path.GetExtension(source).TrimStart('.').ToUpperInvariant();
        if (updateTiming && practice)
        {
            if (!manualBpm && !song.ConfiguredBpm)
            {
                settings.Bpm = tempo?.Bpm ?? song.PracticeBpm;
                estimatedBpm = tempo is not null;
            }
            if (!manualBeat && !song.ConfiguredFirstBeat) settings.FirstBeatSeconds = tempo?.FirstBeat ?? song.FirstBeat;
        }
        if (Menu.IsVisible)
        {
            RefreshTrackDetails();
            SyncWheel();
        }
    }
}
