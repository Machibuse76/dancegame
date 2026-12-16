using System.Globalization;
using System.Text.RegularExpressions;

namespace PacDancegameDemo;

internal readonly record struct AttractPreview(double? Start, double? Length)
{
    public static AttractPreview FromSimfile(string content)
    {
        double? Tag(string name)
        {
            var tag = Regex.Match(content, @"(?mi)^\s*#" + name + @"\s*:\s*([^;\r\n]+);");
            return tag.Success && double.TryParse(tag.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                && double.IsFinite(value) ? value : null;
        }
        return new(Tag("SAMPLESTART"), Tag("SAMPLELENGTH"));
    }
}

internal sealed record AttractSegment(double Start, double End, IReadOnlyList<Step> Steps)
{
    public double Length => End - Start;

    public static AttractSegment? Select(double duration, AttractPreview preview, IReadOnlyList<Step> steps)
    {
        if (!double.IsFinite(duration) || duration < 2.4 || steps.Count == 0) return null;
        double latestEnd = duration - .18;
        double length = Math.Min(latestEnd, Math.Clamp(preview.Length is double l && double.IsFinite(l) ? l : 18, 5, 30));
        double maxStart = Math.Max(0, latestEnd - length);
        double preferred = Math.Clamp(duration * .27, 0, maxStart);
        if (preview.Start is double selected && double.IsFinite(selected))
        {
            var exact = Build(Math.Clamp(selected, 0, Math.Max(0, latestEnd - Math.Min(4, length))));
            if (exact.Steps.Count > 0) return exact;
        }
        // Prefer a musical excerpt around the first third; try surrounding sections if it is empty.
        var typical = Build(preferred);
        if (typical.Steps.Count >= 4) return typical;
        return new[] { typical }.Concat(Enumerable.Range(0, 7).Select(i => Build(maxStart * i / 6d)))
            .Where(x => x.Steps.Count > 0)
            .OrderByDescending(x => Math.Min(x.Steps.Count, 24))
            .ThenBy(x => Math.Abs(x.Start - preferred))
            .FirstOrDefault();

        AttractSegment Build(double start)
        {
            double end = Math.Min(latestEnd, start + length);
            var playable = steps.Where(n => n.Time >= start + .18 && n.Time <= end - .16)
                .Select(n => n.Tail is double tail && tail > end - .08 ? n with { Tail = null } : n)
                .OrderBy(n => n.Time).ThenBy(n => n.Lane).ToArray();
            return new(start, end, playable);
        }
    }
}

internal sealed class AttractAutoplay
{
    private readonly record struct Cue(double Time, int Lane, bool Press, bool Hold);
    private readonly Cue[] cues;
    private readonly bool[] holding = new bool[4];
    private readonly double[] lightUntil = new double[4];
    private int next;

    public Round Round { get; }

    public AttractAutoplay(AttractSegment segment)
    {
        Array.Fill(lightUntil, double.NegativeInfinity);
        Round = new Round(segment.Steps);
        var sequence = new List<Cue>();
        foreach (var step in segment.Steps)
        {
            sequence.Add(new(step.Time, step.Lane, true, step.Tail is not null));
            if (step.Tail is double tail) sequence.Add(new(tail, step.Lane, false, false));
        }
        cues = sequence.OrderBy(x => x.Time).ThenBy(x => x.Press).ThenBy(x => x.Lane).ToArray();
    }

    // Feed the intended event timestamps even when a render tick spans several notes.
    // Only this isolated demo round is advanced: not the player's round or cabinet records.
    public void Advance(double audioTime)
    {
        while (next < cues.Length && cues[next].Time <= audioTime)
        {
            var cue = cues[next++];
            if (cue.Press)
            {
                Round.Press(cue.Lane, cue.Time);
                holding[cue.Lane] = cue.Hold;
                lightUntil[cue.Lane] = cue.Time + .11;
            }
            else
            {
                Round.Release(cue.Lane, cue.Time);
                holding[cue.Lane] = false;
            }
        }
        Round.Advance(audioTime);
    }

    public bool Lit(int lane, double time) => holding[lane] || time < lightUntil[lane];
}
