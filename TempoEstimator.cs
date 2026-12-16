namespace PacDancegameDemo;

internal readonly record struct TempoEstimate(double Bpm, double FirstBeat);

internal static class TempoEstimator
{
    // Input is a broadband RMS envelope at 100 Hz. The positive difference
    // estimates percussive onsets without rewarding sustained loudness.
    public static TempoEstimate? FromEnvelope(ReadOnlySpan<double> rms)
    {
        if (rms.Length < 600) return null;
        var onset = new double[rms.Length];
        double peak = 0, sum = 0;
        for (int i = 2; i < rms.Length; i++)
        {
            onset[i] = Math.Max(0, Math.Log(1 + 80 * rms[i]) - Math.Log(1 + 80 * rms[i - 2]));
            peak = Math.Max(peak, rms[i]);
            sum += onset[i];
        }
        if (peak < .003 || sum < 1) return null;
        double floor = sum / onset.Length * 1.2;
        int strong = 0;
        for (int i = 0; i < onset.Length; i++)
        {
            onset[i] = Math.Max(0, onset[i] - floor);
            if (onset[i] > floor) strong++;
        }
        if (strong < 8) return null;
        var corr = new double[202];
        for (int lag = 26; lag < corr.Length; lag++)
        {
            double xy = 0, xx = 0, yy = 0;
            for (int i = lag; i < onset.Length; i++)
            {
                double a = onset[i], b = onset[i - lag];
                xy += a * b; xx += a * a; yy += b * b;
            }
            corr[lag] = xx > 0 && yy > 0 ? xy / Math.Sqrt(xx * yy) : 0;
        }
        double best = 0;
        int winner = 0;
        var scores = new double[100];
        for (int lag = 30; lag <= 98; lag++)
        {
            double bpm = 6000d / lag;
            double prior = Math.Exp(-Math.Pow(Math.Log(bpm / 126) / .53, 2));
            double score = .75 * corr[lag] + .25 * corr[2 * lag] + .075 * prior;
            scores[lag] = score;
            if (score > best) { best = score; winner = lag; }
        }
        if (winner == 0 || corr[winner] < .27 || best < .35) return null;
        if (winner >= 80)
        {
            int half = (int)Math.Round(winner / 2d);
            int nearby = Enumerable.Range(half - 1, 3).MaxBy(lag => corr[lag]);
            if (corr[nearby] >= corr[winner] * .74) winner = nearby;
        }
        double result = winner;
        double left = scores[winner - 1], middle = scores[winner], right = scores[winner + 1];
        if (winner is > 30 and < 98 && left + right - 2 * middle < -1e-8)
            result += Math.Clamp(.5 * (left - right) / (left + right - 2 * middle), -.5, .5);

        // Interpolation is noisy for sharp kick drums. Refine the period with
        // the median of observed beat-aligned inter-onset intervals instead.
        var peaks = new List<int>();
        for (int i = 0; i < onset.Length; i++)
        {
            if (onset[i] < floor * 2) continue;
            if (peaks.Count == 0 || i - peaks[^1] > 7) peaks.Add(i);
            else if (onset[i] > onset[peaks[^1]]) peaks[^1] = i;
        }
        var distances = new List<(int Steps, int Frames)>();
        for (int i = 0; i < peaks.Count; i++)
        for (int j = i + 1; j < peaks.Count && peaks[j] - peaks[i] < result * 8.25; j++)
        {
            int frames = peaks[j] - peaks[i];
            int steps = (int)Math.Round(frames / result);
            if (steps is >= 1 and <= 8 && Math.Abs(frames - steps * result) <= 5)
                distances.Add((steps, frames));
        }
        if (distances.Count >= 8)
        {
            double weightedFrames = distances.Sum(p => (double)p.Frames * p.Steps);
            double weightedSteps = distances.Sum(p => (double)p.Steps * p.Steps);
            result = weightedFrames / weightedSteps;
        }

        double phase = 0, phaseEnergy = 0;
        for (int p = 0; p < result; p++)
        {
            double energy = 0;
            for (double beat = p; beat < onset.Length - 3; beat += result)
            {
                int i = (int)Math.Round(beat);
                double exact = onset[i];
                double before = i > 0 ? onset[i - 1] : 0;
                energy += .65 * exact + .2 * before + .15 * onset[i + 1];
            }
            if (energy > phaseEnergy) { phaseEnergy = energy; phase = p; }
        }
        return new TempoEstimate(Math.Round(6000 / result, 2), phase / 100);
    }
}
