namespace PacDancegameDemo;

internal enum HitMotif { Dust, Sparks, Starburst, HoldHalo }

internal readonly record struct HitParticleFrame(HitMotif Motif, int Count, double Progress, double Opacity)
{
    public static HitParticleFrame? At(Judge judge, bool hold, double seconds, bool animated)
    {
        if (!animated || judge == Judge.Miss || !double.IsFinite(seconds) || seconds < 0) return null;
        var kind = hold ? HitMotif.HoldHalo : judge switch
        {
            Judge.Marvelous or Judge.Perfect => HitMotif.Starburst,
            Judge.Great => HitMotif.Sparks,
            _ => HitMotif.Dust
        };
        var (count, duration, brightness) = kind switch
        {
            HitMotif.Starburst => (11, .32, .70),
            HitMotif.HoldHalo => (9, .36, .68),
            HitMotif.Sparks => (7, .28, .59),
            _ => (4, .21, .44)
        };
        double p = seconds / duration;
        if (p >= 1) return null;
        return new(kind, count, 1 - (1 - p) * (1 - p), brightness * (1 - p) * (1 - .35 * p));
    }
}

/// <summary>One burst per lane, so jumps light both receptors and dense charts cannot pile up particles.</summary>
internal sealed class HitParticleBank
{
    private readonly (Judge Judge, bool Hold, double Wall)?[] active = new (Judge, bool, double)?[4];

    public void Emit(int lane, Judge judge, bool hold, double wall)
    {
        if (lane is >= 0 and < 4 && judge != Judge.Miss && double.IsFinite(wall))
            active[lane] = (judge, hold, wall);
    }

    public HitParticleFrame? At(int lane, double wall, bool animated) =>
        lane is >= 0 and < 4 && active[lane] is { } hit
            ? HitParticleFrame.At(hit.Judge, hit.Hold, wall - hit.Wall, animated) : null;

    public void Clear() => Array.Clear(active);
}
