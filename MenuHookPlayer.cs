using System.IO;
using System.Windows.Media;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

// Separate player from gameplay and attract. A stale MediaOpened or MediaEnded
// callback cannot seek or stop a newer selection.
internal sealed class MenuHookPlayer
{
    private enum Phase { Idle, Debounce, Opening, Seeking, Playing }
    private Phase phase;
    private MediaPlayer? player;
    private SongItem? track;
    private int sourceIndex;
    public string? OpenSource { get; private set; }
    public event Action<SongItem, string>? SourceOpened;
    private AttractPreview tags, overrides;
    private double deadline, time, start, end;

    public void Queue(SongItem song, AttractPreview metadata, AttractPreview settings, double now)
    {
        Stop();
        track = song;
        sourceIndex = 0;
        tags = metadata;
        overrides = settings;
        time = now;
        deadline = now + .23;
        phase = Phase.Debounce;
    }

    public void Stop()
    {
        phase = Phase.Idle;
        var old = player;
        player = null;
        OpenSource = null;
        track = null;
        if (old is not null) { old.Volume = 0; old.Close(); }
    }

    public void Tick(double now)
    {
        time = now;
        if (phase == Phase.Debounce && now >= deadline) Open();
        if (phase == Phase.Opening && now >= deadline) { Open(); return; }
        if (player is not { } media) return;
        double position = media.Position.TotalSeconds;
        if (phase == Phase.Seeking)
        {
            if (MenuPreviewLoop.ReachedStart(position, start, end))
            {
                phase = Phase.Playing;
                deadline = now + end - position + 1;
            }
            else if (now >= deadline) { Open(); return; }
        }
        if (phase != Phase.Playing) return;
        switch (MenuPreviewLoop.At(position, end, now >= deadline))
        {
            case PreviewAction.Rewind: SeekAndPlay(media); break;
            case PreviewAction.TryNextSource: Open(); break;
            default: media.Volume = MenuPreviewLoop.Volume(position, start, end); break;
        }
    }

    private void SeekAndPlay(MediaPlayer media)
    {
        if (player != media) return;
        phase = Phase.Seeking;
        deadline = time + 2.5;
        try
        {
            media.Volume = 0;
            media.Position = TimeSpan.FromSeconds(start);
            if (player == media) media.Play();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or NotSupportedException)
        {
            if (player == media) Open();
        }
    }

    private void Open()
    {
        if (track is not { } song || sourceIndex >= song.PlaybackFiles.Count) { Stop(); return; }
        string path = song.PlaybackFiles[sourceIndex++];
        var old = player;
        player = null;
        OpenSource = null;
        if (old is not null) { old.Volume = 0; old.Close(); }
        var media = new MediaPlayer { Volume = 0 };
        player = media;
        phase = Phase.Opening;
        deadline = time + 4;
        media.MediaOpened += (_, _) =>
        {
            if (player != media || phase != Phase.Opening) return;
            if (!SongSoundtrack.Usable(media) ||
                SongWheelRules.Hook(media.NaturalDuration.TimeSpan.TotalSeconds, tags, overrides) is not { } cut)
            {
                Open();
                return;
            }
            (start, end) = cut;
            SeekAndPlay(media);
            if (player != media) return;
            OpenSource = path;
            SourceOpened?.Invoke(song, path);
        };
        media.MediaFailed += (_, _) => { if (player == media) Open(); };
        media.MediaEnded += (_, _) =>
        {
            if (player != media) return;
            if (phase == Phase.Playing) SeekAndPlay(media);
            else if (phase == Phase.Opening) Open();
            // A queued end event during a seek must not stop the next lap.
            // The seek timeout still advances to the fallback if needed.
        };
        if (!SongSoundtrack.Open(media, path))
        {
            if (player == media) Open();
        }
        else if (player == media) media.Play();
    }
}
