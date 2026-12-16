namespace PacDancegameDemo;

internal static class CabinetShow
{
    public const double PreRollSeconds = 3;
    public const double GradeDelay = .78;

    public static string StageTitle(ArcadeSession? session) => session switch
    {
        { IsExtraStage: true } => "EXTRA STAGE",
        { IsFinalStage: true } => "FINAL STAGE",
        not null => $"STAGE {session.StageNumber:00}",
        _ => "FREE PLAY"
    };

    public const double IntroSeconds = 1.18;
    public static string CountIn(double elapsed) => elapsed switch
    {
        < IntroSeconds => "HERE WE GO!",
        < 2 => "2",
        _ => "1"
    };

    public static double Punch(double seconds, double span)
    {
        double progress = Math.Clamp(seconds / span, 0, 1);
        return 1 + .18 * Math.Sin(progress * Math.PI) * (1 - progress);
    }
}

/// <summary>Presentation-only beat clock. A chart stop holds the pose at that beat.</summary>
internal sealed class MascotBeat
{
    private readonly (double Time, double Resume, double Beat, double Bpm)[] markers;

    public MascotBeat(double bpm, double firstBeat = 0)
        : this([(0, bpm)], [], firstBeat) { }

    public MascotBeat((double Beat, double Value)[] tempos, (double Beat, double Value)[] stops, double firstBeat)
    {
        var beats = tempos.Select(e => e.Beat).Concat(stops.Select(e => e.Beat)).Distinct().Order();
        var rates = tempos.ToLookup(e => e.Beat, e => e.Value);
        var pauses = stops.ToLookup(e => e.Beat, e => e.Value);
        var rows = new List<(double, double, double, double)>();
        double prior = 0, time = firstBeat, tempo = tempos[0].Value;
        foreach (double beat in beats)
        {
            time += (beat - prior) * 60 / tempo;
            if (rates.Contains(beat)) tempo = rates[beat].Last();
            double resume = time + pauses[beat].Sum();
            rows.Add((time, resume, beat, tempo));
            time = resume;
            prior = beat;
        }
        markers = rows.ToArray();
    }

    public double At(double seconds)
    {
        if (seconds < markers[0].Time) return (seconds - markers[0].Time) * markers[0].Bpm / 60;
        int low = 0, high = markers.Length - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (seconds >= markers[middle].Time) low = middle;
            else high = middle - 1;
        }
        var marker = markers[low];
        return marker.Beat + Math.Max(0, seconds - marker.Resume) * marker.Bpm / 60;
    }
}
