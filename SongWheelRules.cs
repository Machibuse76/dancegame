namespace PacDancegameDemo;

internal static class SongWheelRules
{
    public static int Wrap(int index, int count) => count <= 0 ? -1 : ((index % count) + count) % count;

    // Prefer Basic when the song supplies it; imported StepMania charts often call it Easy.
    public static int DefaultChartIndex(IReadOnlyList<Chart> charts)
    {
        int easy = -1;
        for (int i = 0; i < charts.Count; i++)
        {
            string name = charts[i].Name.Trim();
            if (name.Equals("Basic", StringComparison.OrdinalIgnoreCase)) return i;
            if (easy < 0 && name.Equals("Easy", StringComparison.OrdinalIgnoreCase)) easy = i;
        }
        return easy >= 0 ? easy : charts.Count > 0 ? 0 : -1;
    }

    public const int WheelSlots = 7;
    public const double DefaultPreviewLength = 30;
    public static int VisibleSlots(double height) => height < 218 ? 5 : WheelSlots;

    public static IReadOnlyList<int> ReelSlots(int count)
    {
        int shown = Math.Clamp(count, 1, WheelSlots);
        return Enumerable.Range(-(shown - 1) / 2, shown).ToArray();
    }

    public static (double X, double Y, double Scale, double Angle, double Opacity) ReelPose(
        double slot, double width, double height)
    {
        double distance = Math.Min(4, Math.Abs(slot));
        // The ribbon bends toward the right at the ends without rotating the text.
        return (width * (.448 + .015 * distance + .006 * distance * distance),
            height * .50 + slot * (height / VisibleSlots(height)),
            1 - .022 * distance, 0, Math.Clamp(1.08 - .095 * distance, 0, 1));
    }

    public static (double Start, double End)? Hook(double duration, AttractPreview tags, AttractPreview overrides)
    {
        if (!double.IsFinite(duration) || duration < .65) return null;
        static double? Finite(double? n) => n is double v && double.IsFinite(v) ? v : null;
        double endLimit = duration - .12;
        // Keep intentional cabinet overrides. A short simfile sample is a cue
        // for where the hook begins, not a limit on the new longer loop.
        double requested = Finite(overrides.Length) ?? Math.Max(DefaultPreviewLength, Finite(tags.Length) ?? 0);
        double length = Math.Min(endLimit, Math.Clamp(requested, 3, 60));
        double start = Math.Clamp(Finite(overrides.Start) ?? Finite(tags.Start) ?? duration * .27, 0, endLimit - length);
        return (start, start + length);
    }
}

internal enum PreviewAction { KeepPlaying, Rewind, TryNextSource }

internal static class MenuPreviewLoop
{
    public static PreviewAction At(double position, double end, bool timedOut) =>
        position >= end ? PreviewAction.Rewind : timedOut ? PreviewAction.TryNextSource : PreviewAction.KeepPlaying;

    public static bool ReachedStart(double position, double start, double end) =>
        position >= Math.Max(0, start - .065) &&
        position <= Math.Min(end - .16, start + .75);

    public static double Volume(double position, double start, double end) =>
        .35 * Math.Min(Math.Clamp((position - start) / .19, 0, 1), Math.Clamp((end - position) / .37, 0, 1));
}

internal sealed class SongSelectCountdown
{
    public const int Duration = 60;
    private double timeLeft = Duration, lastTime;
    private bool wasVisible, fired;
    public bool Armed { get; private set; }
    public int Seconds => (int)Math.Ceiling(Math.Max(0, timeLeft));

    public void Reset(bool armed = false)
    {
        timeLeft = Duration;
        Armed = armed;
        wasVisible = fired = false;
    }

    public bool Tick(double now, bool visible, bool engage, bool ready)
    {
        if (!double.IsFinite(now)) return false;
        if (Armed && visible && wasVisible) timeLeft -= Math.Max(0, now - lastTime);
        if (visible && engage) Armed = true;
        lastTime = now;
        wasVisible = visible;
        if (!Armed || !visible || fired || timeLeft > 0 || !ready) return false;
        fired = true;
        return true;
    }
}

// Hotplug or a held pad must not join. A distinct second device must first be
// seen idle on an eligible song-select screen, then make a fresh press.
internal sealed class PadJoinGate
{
    private DevicePair? observed;
    private bool armed;

    public bool Update(DevicePair pair, bool eligible, bool pressed)
    {
        if (!eligible || pair.Player1 is null || pair.Player2 is null || pair.Player1 == pair.Player2)
        {
            observed = null;
            armed = false;
            return false;
        }
        if (observed != pair)
        {
            observed = pair;
            armed = !pressed;
            return false;
        }
        if (!pressed)
        {
            armed = true;
            return false;
        }
        if (!armed) return false;
        armed = false;
        return true;
    }
}
