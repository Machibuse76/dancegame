namespace PacDancegameDemo;

// Lane geometry comes from the field viewport, never from a moving note or the HUD.
internal readonly record struct LaneLayout(double Width, double Height)
{
    public bool Ready => Width > 0 && Height > 80;
    public double ArrowSize => Math.Clamp(Width / 4 - 18, 25, 100);
    public double Target => Math.Clamp(Height * .14, 54, 96);
    public double Center(int lane) => (lane + .5) * Width / 4;
    public double Speed(double approach) => (Height - Target + ArrowSize / 2) / approach;
    public double NoteCenter(double secondsToHit, double approach) => Target + secondsToHit * Speed(approach);
}

// Windows can repeat or slightly correct position samples between frames. Smooth only
// the visual clock; judgement and score still use the actual audio position.
internal sealed class ScrollClock
{
    private bool initialized;
    private double lastWall, anchorWall, audioAnchor;
    public double Time { get; private set; }

    public void Reset() => initialized = false;

    public double Advance(double audio, double wall)
    {
        if (!double.IsFinite(audio) || !double.IsFinite(wall)) return Time;
        if (!initialized)
        {
            initialized = true;
            lastWall = anchorWall = wall;
            audioAnchor = Time = audio;
            return Time;
        }
        double dt = Math.Max(0, wall - lastWall);
        lastWall = Math.Max(lastWall, wall);
        if (audio > audioAnchor + .0001)
        {
            audioAnchor = audio;
            anchorWall = wall;
        }
        // Estimate between samples; stop extrapolating after 40 ms if playback stalls.
        double estimated = audioAnchor + Math.Clamp(wall - anchorWall, 0, .040);
        double predicted = Time + dt;
        double adjustment = Math.Clamp((estimated - predicted) * .16, -dt * .50, dt * .70);
        Time = Math.Max(Time, Math.Min(predicted + adjustment, audioAnchor + .040));
        return Time;
    }
}

internal sealed class Streak
{
    private static readonly int[] Levels = [10, 25, 50, 100];
    public int Count { get; private set; }
    public int Tier { get; private set; }
    public int Milestone => Tier == 0 ? 0 : Levels[Tier - 1];
    public int? Next => Tier < Levels.Length ? Levels[Tier] : null;

    // The game already counts judged steps, not key presses; completed holds are
    // one step and a miss resets the chain. This is presentation state only.
    public bool Update(int combo)
    {
        int old = Tier;
        Count = Math.Max(combo, 0);
        Tier = 0;
        while (Tier < Levels.Length && Count >= Levels[Tier]) Tier++;
        return Tier > old;
    }
}
