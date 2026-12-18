namespace PacDancegameDemo;

internal enum FloorAction { None, Left, Down, Up, Right, Back, Select, Modifiers, Scores }
internal static class Floor
{
    public const int Left = 1, Down = 2, Up = 4, Right = 8;
    private const double Hold = .68;

    // Results use a direct pad choice rather than relying on WPF button focus.
    public static bool OpensResultScores(FloorAction action) => action is FloorAction.Left or FloorAction.Down;

    // Taps navigate on release; holds confirm/back without also moving selection.
    internal sealed class MenuPress
    {
        private int current;
        private double since;
        private bool suppress;

        public void Reset(int mask)
        {
            current = 0;
            suppress = mask != 0;
        }

        public FloorAction Update(int mask, double now, bool wheelShortcuts = false)
        {
            if (suppress)
            {
                if (mask == 0) suppress = false;
                return FloorAction.None;
            }
            if (current == 0)
            {
                if (mask == 0) return FloorAction.None;
                if ((mask & (mask - 1)) != 0) { suppress = true; return FloorAction.None; }
                current = mask;
                since = now;
                return FloorAction.None;
            }

            int active = current;
            bool isHold = now - since >= Hold && (active is Left or Right || (wheelShortcuts && (active is Up or Down)));
            if (mask == active && !isHold) return FloorAction.None;
            current = 0;
            if (isHold && (mask == active || mask == 0))
            {
                suppress = mask != 0;
                return active switch
                {
                    Left => FloorAction.Back,
                    Up => FloorAction.Modifiers,
                    Down => FloorAction.Scores,
                    _ => FloorAction.Select
                };
            }
            if (mask != 0)
            {
                suppress = true;
                return FloorAction.None;
            }
            return active switch { Left => FloorAction.Left, Down => FloorAction.Down, Up => FloorAction.Up, _ => FloorAction.Right };
        }
    }

    // POV is reported in hundredths of a degree. Diagonals are two panels.
    public static int Pov(uint pov)
    {
        if (pov >= 36000) return 0;
        return ((pov + 2250) / 4500 % 8) switch
        {
            0 => Up, 1 => Up | Right, 2 => Right, 3 => Right | Down,
            4 => Down, 5 => Down | Left, 6 => Left, _ => Left | Up
        };
    }

    public static int Axis(uint value, uint min, uint max)
    {
        if (max <= min) return 0;
        var fraction = ((double)value - min) / (max - min);
        return fraction < .22 ? -1 : fraction > .78 ? 1 : 0;
    }

    public static int Map(int[] bindings, IReadOnlyList<int> down)
    {
        int mask = 0;
        for (int lane = 0; lane < 4; lane++)
            if (down.Contains(bindings[lane])) mask |= 1 << lane;
        return mask;
    }

    // Buttons are IDs 1..32; these selectable codes cover axes and POV separately.
    public const int PovBase = 101, AxisBase = 201;
    public static int DefaultMask(IReadOnlyList<int> down)
    {
        int pov = Map([PovBase, PovBase + 1, PovBase + 2, PovBase + 3], down);
        return pov != 0 ? pov : Map([AxisBase, AxisBase + 3, AxisBase + 2, AxisBase + 1], down);
    }
}

[Flags]
internal enum PadShortcut { None = 0, Start = 1, Back = 2, Mods = 4, Scores = 8 }

// 0 means skipped. Only independently reported buttons are accepted.
internal static class PadShortcutMap
{
    public static bool Valid(int[]? codes) => codes is { Length: 4 } &&
        codes.All(code => code is >= 0 and <= 32) &&
        codes.Where(code => code != 0).Distinct().Count() == codes.Count(code => code != 0);

    public static PadShortcut Read(int[]? codes, IReadOnlyList<int> down, IReadOnlyList<int>? panels)
    {
        if (codes is not { Length: 4 }) return PadShortcut.None;
        PadShortcut result = PadShortcut.None;
        for (int i = 0; i < codes.Length; i++)
            if (codes[i] is > 0 and <= 32 && panels?.Contains(codes[i]) != true && down.Contains(codes[i]))
                result |= (PadShortcut)(1 << i);
        return result;
    }

    public static PadShortcut Edges(PadShortcut current, ref PadShortcut previous)
    {
        var edges = current & ~previous;
        previous = current;
        return edges;
    }
}
