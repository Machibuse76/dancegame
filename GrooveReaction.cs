namespace PacDancegameDemo;

internal enum GrooveMoment { Normal, Danger, Comeback }

internal readonly record struct GrooveFrame(GrooveMoment Moment, GrooveMoment Cue, double Opacity)
{
    public static GrooveFrame Normal => new(GrooveMoment.Normal, GrooveMoment.Normal, 1);
}

// Separate enter and recover thresholds prevent grazing one threshold from
// repeatedly toggling the warning. All presentation is independent of scoring.
internal sealed class GrooveReaction
{
    internal const double DangerAt = .25;
    internal const double RecoverAt = .42;
    private const double ComebackSeconds = 1.8;

    private GrooveMoment moment;
    private double enteredAt;

    public GrooveFrame Update(double life, double seconds, bool alive, bool animate)
    {
        if (!alive) { Reset(); return GrooveFrame.Normal; }

        var next = moment switch
        {
            GrooveMoment.Danger when life >= RecoverAt => GrooveMoment.Comeback,
            GrooveMoment.Danger => GrooveMoment.Danger,
            _ when life <= DangerAt => GrooveMoment.Danger,
            GrooveMoment.Comeback when seconds - enteredAt < ComebackSeconds => GrooveMoment.Comeback,
            _ => GrooveMoment.Normal
        };
        GrooveMoment cue = GrooveMoment.Normal;
        if (next != moment)
        {
            moment = cue = next;
            enteredAt = seconds;
        }
        // A gentle 0.9 Hz fade of the small meter, never a full-screen flash.
        double opacity = moment == GrooveMoment.Danger && animate
            ? .85 + .15 * Math.Cos(2 * Math.PI * .9 * Math.Max(0, seconds - enteredAt)) : 1;
        return new(moment, cue, opacity);
    }

    public void Reset()
    {
        moment = GrooveMoment.Normal;
        enteredAt = 0;
    }
}
