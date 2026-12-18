namespace PacDancegameDemo;

/// <summary>Profile of charted actions, independent of scoring and visual modifiers.</summary>
internal readonly record struct ChartRadar(int Rows, int Panels, int Jumps, int Holds, double Speed, double Stamina)
{
    private const double SpeedWindow = 2, StaminaGap = .5, PracticeSample = 30;

    public static ChartRadar ForPractice(int level, double bpm, double firstBeat) =>
        Measure(PracticeChart(level, bpm, firstBeat).Steps);

    private static Chart PracticeChart(int level, double bpm, double firstBeat)
    {
        firstBeat = double.IsFinite(firstBeat) ? Math.Clamp(firstBeat, -60, 60) : 0;
        var chart = Charts.Practice(Math.Clamp(level, 0, 2), bpm, firstBeat, Math.Max(0, firstBeat) + PracticeSample);
        return chart with { BeatMap = new(chart.Bpm, firstBeat) };
    }

    public static GrooveRadar GrooveForPractice(int level, double bpm, double firstBeat) =>
        GrooveForChart(PracticeChart(level, bpm, firstBeat));

    public static GrooveRadar GrooveForChart(Chart chart)
    {
        var beatMap = chart.BeatMap ?? new MascotBeat(double.IsFinite(chart.Bpm) && chart.Bpm > 0 ? chart.Bpm : 120);
        var profile = Measure(chart.Steps, out var times);
        if (profile.Rows == 0) return default;

        int offBeat = times.Count(time =>
        {
            double beat = beatMap.At(time);
            return Math.Abs(beat - Math.Round(beat)) > .001;
        });
        double span = Math.Max(2, times[^1] - times[0]);
        // Cabinet-relative scale, not a reproduction of official DDR scoring.
        static double Unit(double value) => Math.Clamp(value, 0, 1);
        return new(Unit((profile.Rows - 1) / span / 7), Unit(profile.Speed / 9),
            Unit(2d * offBeat / profile.Rows), Unit(4d * profile.Holds / profile.Panels),
            Unit(4d * profile.Jumps / profile.Rows), profile);
    }

    public static ChartRadar Measure(IEnumerable<Step> steps) => Measure(steps, out _);

    private static ChartRadar Measure(IEnumerable<Step> steps, out List<double> timestamps)
    {
        const double epsilon = .00001;
        timestamps = new List<double>();
        int panels = 0, jumps = 0, holds = 0, inRow = 0;
        foreach (var step in steps.Where(n => n.Time >= 0 && double.IsFinite(n.Time)).OrderBy(n => n.Time))
        {
            panels++;
            if (step.Tail is double tail && tail > step.Time) holds++;
            if (timestamps.Count == 0 || step.Time - timestamps[^1] > epsilon)
            {
                timestamps.Add(step.Time);
                inRow = 0;
            }
            if (++inRow == 2) jumps++;
        }
        if (timestamps.Count == 0) return default;

        int left = 0, fastest = 0, streakStart = 0;
        double longest = 0;
        for (int right = 0; right < timestamps.Count; right++)
        {
            // Half-open windows avoid counting both downbeats at exactly two seconds apart.
            while (timestamps[right] - timestamps[left] >= SpeedWindow - epsilon) left++;
            fastest = Math.Max(fastest, right - left + 1);
            if (right > 0 && timestamps[right] - timestamps[right - 1] > StaminaGap + epsilon)
                streakStart = right;
            longest = Math.Max(longest, timestamps[right] - timestamps[streakStart]);
        }
        return new(timestamps.Count, panels, jumps, holds, fastest / SpeedWindow, longest);
    }
}


// In clockwise order from the top of the five-axis chart.
internal readonly record struct GrooveRadar(double Stream, double Voltage, double Chaos, double Freeze, double Air, ChartRadar Detail)
{
    public double[] Clockwise() => [Stream, Chaos, Freeze, Air, Voltage];
}
