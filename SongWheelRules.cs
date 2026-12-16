namespace PacDancegameDemo;

internal static class SongWheelRules
{
    public static int Wrap(int index, int count) => count <= 0 ? -1 : ((index % count) + count) % count;

    public static (int Previous, int Next) Neighbors(int index, int count) => count switch
    {
        < 2 => (-1, -1),
        2 => (-1, Wrap(index + 1, count)), // Each card represents a distinct song.
        _ => (Wrap(index - 1, count), Wrap(index + 1, count))
    };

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
