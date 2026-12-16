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
            if (position >= Math.Max(0, start - .065) && position < end - .16)
            {
                phase = Phase.Playing;
                deadline = now + end - position + 1;
            }
            else if (now >= deadline) { Open(); return; }
        }
        if (phase != Phase.Playing) return;
        if (position >= end || now >= deadline) { Stop(); return; }
        media.Volume = .35 * Math.Min(Math.Clamp((position - start) / .19, 0, 1),
            Math.Clamp((end - position) / .37, 0, 1));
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
            media.Position = TimeSpan.FromSeconds(start);
            phase = Phase.Seeking;
            deadline = time + 2.5;
            OpenSource = path;
            SourceOpened?.Invoke(song, path);
        };
        media.MediaFailed += (_, _) => { if (player == media) Open(); };
        media.MediaEnded += (_, _) =>
        {
            if (player != media) return;
            if (phase is Phase.Opening or Phase.Seeking) Open();
            else Stop();
        };
        if (!SongSoundtrack.Open(media, path))
        {
            if (player == media) Open();
        }
        else if (player == media) media.Play();
    }
}
