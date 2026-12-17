using System.IO;
using System.Text.Json;

namespace PacDancegameDemo;

internal sealed class TimingSettings
{
    private static readonly string FileName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacDancegameDemo", "timing.json");

    public TimingSettings() { }
    public int OffsetMs { get; set; }
    public bool MusicLeds { get; set; } = true;
    public bool HitParticles { get; set; } = true;
    public double ScrollMultiplier { get; set; } = 1;
    public double JudgeTime(double audioSeconds) => audioSeconds - Math.Clamp(OffsetMs, -200, 200) / 1000d;
    public double Approach(double baseSeconds) => baseSeconds / (double.IsFinite(ScrollMultiplier) ? Math.Clamp(ScrollMultiplier, .5, 3) : 1);

    public static TimingSettings Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<TimingSettings>(File.ReadAllText(FileName)) ?? new();
            settings.OffsetMs = Math.Clamp(settings.OffsetMs, -200, 200);
            settings.ScrollMultiplier = double.IsFinite(settings.ScrollMultiplier) ? Math.Clamp(settings.ScrollMultiplier, .5, 3) : 1;
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            File.WriteAllText(FileName, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
    }
}

internal sealed class TimingCalibration
{
    public const double BeatSeconds = .5, FirstBeat = 1;
    public const int MinBeat = 4, SampleCount = 14, TotalBeats = 48;
    private readonly Dictionary<int, double> measurements = new();
    public int Count => measurements.Count;
    public bool AddTap(double audioSeconds)
    {
        var relative = (audioSeconds - FirstBeat) / BeatSeconds;
        if (!double.IsFinite(relative) || relative < MinBeat - .5 || relative >= TotalBeats - .5) return false;
        int beat = (int)Math.Round(relative, MidpointRounding.AwayFromZero);
        var error = (relative - beat) * BeatSeconds;
        return Math.Abs(error) <= .20 && measurements.TryAdd(beat, error);
    }

    public int? Result()
    {
        if (Count < SampleCount) return null;
        double median = Median(measurements.Values);
        double tolerance = Math.Clamp(3 * 1.4826 * Median(measurements.Values.Select(v => Math.Abs(v - median))), .025, .070);
        var retained = measurements.Values.Where(v => Math.Abs(v - median) <= tolerance).ToArray();
        if (retained.Length < 9) return null;
        return Math.Clamp((int)Math.Round(Median(retained) * 1000, MidpointRounding.AwayFromZero), -200, 200);
    }

    private static double Median(IEnumerable<double> samples)
    {
        var ordered = samples.OrderBy(s => s).ToArray();
        return (ordered[(ordered.Length - 1) / 2] + ordered[ordered.Length / 2]) / 2;
    }
}
