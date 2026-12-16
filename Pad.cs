using System.Runtime.InteropServices;

namespace PacDancegameDemo;

internal readonly record struct XboxPadRead(int Slot, int Directions, bool Start, bool Back);

internal record PadRead(int Slot, string Key, int[] Down);

internal sealed class Pad
{
    private bool xinput = true, legacy = true;
    private readonly Dictionary<uint, JoyCaps> caps = new();

    [StructLayout(LayoutKind.Sequential)]
    private struct XState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JoyState
    {
        public uint Size, Flags, X, Y, Z, R, U, V, Buttons, ButtonNumber, Pov, Reserved1, Reserved2;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct JoyCaps
    {
        public ushort Vendor, Product;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public uint XMin, XMax, YMin, YMax, ZMin, ZMax, Buttons, PeriodMin, PeriodMax;
        public uint RMin, RMax, UMin, UMax, VMin, VMax, Flags, MaxAxes, Axes, MaxButtons;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Registry;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Driver;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint index, out XState state);

    [DllImport("winmm.dll")]
    private static extern uint joyGetNumDevs();

    [DllImport("winmm.dll", EntryPoint = "joyGetDevCapsW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint joyGetDevCaps(UIntPtr id, out JoyCaps caps, uint size);

    [DllImport("winmm.dll")]
    private static extern uint joyGetPosEx(uint id, ref JoyState state);

    public (int Directions, bool Start, bool Back) Xbox()
    {
        foreach (var pad in XboxAll())
            if (pad.Directions != 0 || pad.Start || pad.Back) return (pad.Directions, pad.Start, pad.Back);
        return default;
    }

    public IReadOnlyList<XboxPadRead> XboxAll()
    {
        var reads = new List<XboxPadRead>(4);
        if (!xinput) return reads;
        try
        {
            // Keep neutral connected slots so assigning P1 and P2 does not depend on current motion.
            for (uint i = 0; i < 4; i++)
            {
                if (XInputGetState(i, out var state) != 0) continue;
                int mask = 0;
                if ((state.Buttons & 0x4004) != 0) mask |= Floor.Left;
                if ((state.Buttons & 0x1002) != 0) mask |= Floor.Down;
                if ((state.Buttons & 0x8001) != 0) mask |= Floor.Up;
                if ((state.Buttons & 0x2008) != 0) mask |= Floor.Right;
                bool start = (state.Buttons & 0x0010) != 0, back = (state.Buttons & 0x0020) != 0;
                reads.Add(new((int)i, mask, start, back));
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { xinput = false; }
        return reads;
    }

    public List<PadRead> Generic()
    {
        var reads = new List<PadRead>();
        if (!legacy) return reads;
        try
        {
            uint maxSlots = Math.Min(joyGetNumDevs(), 16u);
            for (uint slot = 0; slot < maxSlots; slot++)
            {
                // JOY_RETURNALL: position axes, buttons and POV, with discrete POV values.
                var raw = new JoyState { Size = (uint)Marshal.SizeOf<JoyState>(), Flags = 0xff };
                if (joyGetPosEx(slot, ref raw) != 0) { caps.Remove(slot); continue; }
                if (!caps.TryGetValue(slot, out var cap))
                {
                    if (joyGetDevCaps(new UIntPtr(slot), out cap, (uint)Marshal.SizeOf<JoyCaps>()) != 0) continue;
                    caps[slot] = cap;
                }
                var down = new List<int>();
                for (int bit = 0; bit < 32; bit++)
                    if ((raw.Buttons & (1u << bit)) != 0) down.Add(bit + 1);
                if ((cap.Flags & 0x10) != 0) // JOYCAPS_HASPOV
                {
                    int pov = Floor.Pov(raw.Pov);
                    for (int i = 0; i < 4; i++)
                        if ((pov & (1 << i)) != 0) down.Add(Floor.PovBase + i);
                }
                AddAxis(raw.X, cap.XMin, cap.XMax, 0);
                AddAxis(raw.Y, cap.YMin, cap.YMax, 1);
                reads.Add(new((int)slot, $"{cap.Vendor:X4}:{cap.Product:X4}:{cap.Name}:{cap.Registry}", down.ToArray()));
                void AddAxis(uint value, uint min, uint max, int axis)
                {
                    int direction = Floor.Axis(value, min, max);
                    if (direction != 0) down.Add(Floor.AxisBase + axis * 2 + (direction > 0 ? 1 : 0));
                }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { legacy = false; }
        return reads;
    }
}
