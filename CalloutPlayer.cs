using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace PacDancegameDemo;

internal sealed class CalloutPlayer
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly CalloutGate gate = new();
    private MediaPlayer? voice;
    private double deadline;
    public int VolumePercent { get; private set; } = 75;

    public void SetVolume(int percent)
    {
        VolumePercent = Math.Clamp(percent, 0, 100);
        if (VolumePercent == 0) Stop();
        else if (voice is { } playing && playing.Volume > 0) playing.Volume = VolumePercent / 100d;
    }

    public void Play(CalloutClip? clip)
    {
        Tick();
        double now = clock.Elapsed.TotalSeconds;
        if (clip is null || VolumePercent == 0 || !gate.TryStart(clip.Priority, now)) return;
        CloseVoice();
        var next = new MediaPlayer { Volume = 0 };
        voice = next;
        deadline = now + (clip.Priority switch
        {
            CalloutPriority.Judgement => .45, CalloutPriority.Result => 2, _ => .9
        });
        next.MediaOpened += (_, _) =>
        {
            if (!ReferenceEquals(voice, next)) return;
            if (clock.Elapsed.TotalSeconds > deadline) { Stop(); return; }
            deadline = clock.Elapsed.TotalSeconds + 9;
            next.Volume = VolumePercent / 100d;
        };
        next.MediaEnded += (_, _) => { if (ReferenceEquals(voice, next)) Stop(); };
        next.MediaFailed += (_, _) => { if (ReferenceEquals(voice, next)) Stop(); };
        try
        {
            next.Open(new Uri(clip.Path, UriKind.Absolute));
            if (ReferenceEquals(voice, next)) next.Play();
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            if (ReferenceEquals(voice, next)) Stop();
        }
    }

    public void Tick()
    {
        if (voice is not null && clock.Elapsed.TotalSeconds > deadline) Stop();
    }

    public void Stop(bool newStage = false)
    {
        CloseVoice();
        if (newStage) gate.Reset();
        else gate.Complete();
    }

    private void CloseVoice()
    {
        if (voice is not { } old) return;
        voice = null;
        old.Volume = 0;
        old.Close();
    }
}
