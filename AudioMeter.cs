using System.Buffers.Binary;

namespace PacDancegameDemo;

internal readonly record struct AudioLevel(double Bass, double Music);

/// <summary>One writer (audio decoder) and one or more readers (UI), timed against the song position.</summary>
internal sealed class AudioLevelTrack
{
    public const int FramesPerSecond = 25;
    private const int MaxFrames = 30 * 60 * FramesPerSecond;
    private readonly AudioLevel[] levels;
    private int available;

    public AudioLevelTrack(double seconds)
    {
        levels = new AudioLevel[Math.Clamp((int)Math.Ceiling(Math.Clamp(seconds, 0, 1800) * FramesPerSecond) + 2, 2, MaxFrames)];
    }

    public bool Add(AudioLevel sample)
    {
        int index = available;
        if (index >= levels.Length) return false;
        levels[index] = sample;
        Volatile.Write(ref available, index + 1);
        return true;
    }

    public AudioLevel At(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0 || seconds >= 1800) return default;
        double frame = seconds * FramesPerSecond;
        int i = (int)frame;
        int count = Volatile.Read(ref available);
        if (i >= count) return default;
        AudioLevel from = levels[i];
        if (i + 1 >= count) return from;
        AudioLevel to = levels[i + 1];
        double t = frame - i;
        return new(from.Bass + (to.Bass - from.Bass) * t, from.Music + (to.Music - from.Music) * t);
    }
}

/// <summary>RMS for the full soundtrack and two-pole low-pass RMS for kick drums and bass.</summary>
internal sealed class AudioMeter(int rate, int channels)
{
    private readonly int window = Math.Max(1, rate / AudioLevelTrack.FramesPerSecond);
    private readonly double bassFilter = 1 - Math.Exp(-Math.Tau * 155 / rate);
    private readonly double dcFilter = 1 - Math.Exp(-Math.Tau * 20 / rate);
    private readonly double[] dc = new double[channels], low = new double[channels], bass = new double[channels];
    private double bassSquared, musicSquared, bassPeak = .105, musicPeak = .18;
    private int frames;

    // Each channel is measured before summing power, so stereo bass cannot cancel itself.
    public AudioLevel? ReadPcmFrame(ReadOnlySpan<byte> frame, bool floating)
    {
        for (int channel = 0; channel < channels; channel++)
        {
            double sample = floating ? BinaryPrimitives.ReadSingleLittleEndian(frame[(4 * channel)..])
                : BinaryPrimitives.ReadInt16LittleEndian(frame[(2 * channel)..]) / 32768d;
            if (!double.IsFinite(sample)) sample = 0;
            sample = Math.Clamp(sample, -1, 1);
            dc[channel] += dcFilter * (sample - dc[channel]);
            sample -= dc[channel];
            low[channel] += bassFilter * (sample - low[channel]);
            bass[channel] += bassFilter * (low[channel] - bass[channel]);
            musicSquared += sample * sample;
            bassSquared += bass[channel] * bass[channel];
        }
        return ++frames >= window ? Flush() : null;
    }

    public AudioLevel? Flush()
    {
        if (frames == 0) return null;
        double lowRms = Math.Sqrt(bassSquared / (frames * channels));
        double mixRms = Math.Sqrt(musicSquared / (frames * channels));
        frames = 0;
        bassSquared = musicSquared = 0;
        return new(Normalize(lowRms, .008, .105, ref bassPeak), Normalize(mixRms, .009, .18, ref musicPeak));
    }

    private static double Normalize(double rms, double gate, double referenceFloor, ref double peak)
    {
        peak = Math.Max(referenceFloor, Math.Max(rms, peak * .982));
        return Math.Pow(Math.Clamp((rms - gate) / Math.Max(.002, peak - gate), 0, 1), .72);
    }
}

internal sealed class LedResponse
{
    private AudioLevel level;
    private double lastWall = double.NaN;

    public AudioLevel Update(AudioLevel detected, double wall)
    {
        double dt = double.IsFinite(lastWall) ? Math.Clamp(wall - lastWall, 0, .1) : .04;
        lastWall = wall;
        level = new(Ease(level.Bass, detected.Bass, dt, .14), Ease(level.Music, detected.Music, dt, .19));
        return level;
    }

    public void Reset() { level = default; lastWall = double.NaN; }

    private static double Ease(double previous, double target, double dt, double release) =>
        target + (previous - target) * Math.Exp(-dt / (target >= previous ? .038 : release));
}
