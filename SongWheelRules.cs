namespace PacDancegameDemo;

internal static class SongWheelRules
{
    public static int Wrap(int index, int count) => count <= 0 ? -1 : ((index % count) + count) % count;

    public static IReadOnlyList<int> ReelSlots(int count) => count switch
    {
        <= 1 => [0], // Zero songs still gets a centered placeholder.
        2 => [0, 1],
        3 => [-1, 0, 1],
        4 => [-1, 0, 1, 2],
        _ => [-2, -1, 0, 1, 2]
    };

    public static (double X, double Y, double Scale, double Angle, double Opacity) ReelPose(
        double slot, double width, double height)
    {
        double arc = Math.Clamp(slot, -2.82, 2.82) * Math.PI / 6;
        double depth = Math.Cos(arc);
        return (width * (.54 + .36 * (1 - depth)),
            height * (.50 + .54 * Math.Sin(arc)),
            .45 + .55 * depth, slot * 5.5,
            Math.Clamp(1.31 - Math.Abs(slot) * .34, 0, 1));
    }

    public static (double Start, double End)? Hook(double duration, AttractPreview tags, AttractPreview overrides)
    {
        if (!double.IsFinite(duration) || duration < .65) return null;
        static double? Finite(double? n) => n is double v && double.IsFinite(v) ? v : null;
        double endLimit = duration - .12;
        double length = Math.Min(endLimit, Math.Clamp(Finite(overrides.Length) ?? Finite(tags.Length) ?? 12, 3, 25));
        double start = Math.Clamp(Finite(overrides.Start) ?? Finite(tags.Start) ?? duration * .27, 0, endLimit - length);
        return (start, start + length);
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
