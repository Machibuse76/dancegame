using System.Windows.Media;

namespace PacDancegameDemo;

// Separate player from gameplay and attract. A stale MediaOpened or MediaEnded
// callback cannot seek or stop a newer selection.
internal sealed class MenuHookPlayer
{
    private enum Phase { Idle, Debounce, Opening, Seeking, Playing }
    private Phase phase;
    private MediaPlayer? player;
    private string? path;
    private AttractPreview tags, overrides;
    private double deadline, time, start, end;

    public void Queue(string file, AttractPreview metadata, AttractPreview settings, double now)
    {
        Stop();
        path = file;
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
        path = null;
        if (old is not null) { old.Volume = 0; old.Close(); }
    }

    public void Tick(double now)
    {
        time = now;
        if (phase == Phase.Debounce && now >= deadline) Open();
        if (phase == Phase.Opening && now >= deadline) { Stop(); return; }
        if (player is not { } media) return;
        double position = media.Position.TotalSeconds;
        if (phase == Phase.Seeking)
        {
            if (position >= Math.Max(0, start - .065) && position < end - .16)
            {
                phase = Phase.Playing;
                deadline = now + end - position + 1;
            }
            else if (now >= deadline) Stop();
        }
        if (phase != Phase.Playing) return;
        if (position >= end || now >= deadline) { Stop(); return; }
        media.Volume = .35 * Math.Min(Math.Clamp((position - start) / .19, 0, 1),
            Math.Clamp((end - position) / .37, 0, 1));
    }

    private void Open()
    {
        if (path is null) { Stop(); return; }
        var media = new MediaPlayer { Volume = 0 };
        player = media;
        phase = Phase.Opening;
        deadline = time + 4;
        media.MediaOpened += (_, _) =>
        {
            if (player != media || phase != Phase.Opening) return;
            if (!media.NaturalDuration.HasTimeSpan ||
                SongWheelRules.Hook(media.NaturalDuration.TimeSpan.TotalSeconds, tags, overrides) is not { } cut)
            {
                Stop();
                return;
            }
            (start, end) = cut;
            media.Position = TimeSpan.FromSeconds(start);
            phase = Phase.Seeking;
            deadline = time + 2.5;
        };
        media.MediaFailed += (_, _) => { if (player == media) Stop(); };
        media.MediaEnded += (_, _) => { if (player == media) Stop(); };
        try
        {
            media.Open(new Uri(path, UriKind.Absolute));
            if (player == media) media.Play();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or System.IO.IOException)
        {
            if (player == media) Stop();
        }
    }
}
