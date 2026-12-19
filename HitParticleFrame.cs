namespace PacDancegameDemo;

internal enum HitMotif { Dust, Shards, Starburst, Prism, HoldHalo }

internal readonly record struct HitParticleFrame(HitMotif Motif, int Count, double Progress, double Opacity, double Precision)
{
    public static HitParticleFrame? At(Judge judge, bool hold, double seconds, bool animated, double? timingError = null)
    {
        if (!animated || judge == Judge.Miss || !double.IsFinite(seconds) || seconds < 0) return null;
        var (motif, minimum, extra, duration, brightness) = hold ? (HitMotif.HoldHalo, 10, 4, .44, .79) : judge switch
        {
            Judge.Marvelous => (HitMotif.Prism, 16, 6, .47, .88),
            Judge.Perfect => (HitMotif.Starburst, 12, 3, .39, .83),
            Judge.Great => (HitMotif.Shards, 7, 3, .32, .74),
            _ => (HitMotif.Dust, 4, 2, .24, .61)
        };
        var (inner, outer) = judge switch
        {
            Judge.Marvelous => (0d, Round.MarvelousWindow),
            Judge.Perfect => (Round.MarvelousWindow, Round.PerfectWindow),
            Judge.Great => (Round.PerfectWindow, Round.GreatWindow),
            _ => (Round.GreatWindow, Round.Window)
        };
        double precision = timingError is double error && double.IsFinite(error)
            ? 1 - Math.Clamp((Math.Abs(error) - inner) / (outer - inner), 0, 1) : .5;
        double p = seconds / duration;
        if (p >= 1) return null;
        return new(motif, minimum + (int)Math.Round(extra * precision),
            1 - (1 - p) * (1 - p), brightness * (.90 + .10 * precision) * (1 - p) * (1 - .22 * p), precision);
    }
}

/// <summary>One burst per lane, so jumps light both receptors and dense charts cannot pile up particles.</summary>
internal sealed class HitParticleBank
{
    private readonly (Judge Judge, bool Hold, double Wall, double? Error)?[] active = new (Judge, bool, double, double?)?[4];

    public void Emit(int lane, Judge judge, bool hold, double wall, double? timingError = null)
    {
        if (lane is >= 0 and < 4 && judge != Judge.Miss && double.IsFinite(wall))
            active[lane] = (judge, hold, wall, timingError);
    }

    public HitParticleFrame? At(int lane, double wall, bool animated) =>
        lane is >= 0 and < 4 && active[lane] is { } hit
            ? HitParticleFrame.At(hit.Judge, hit.Hold, wall - hit.Wall, animated, hit.Error) : null;

    public void Clear() => Array.Clear(active);
}
