using System.Runtime.InteropServices;

namespace PacDancegameDemo;

// Controller one only; arrows also work with pads that send keyboard input.
internal static class Pad
{
    private static bool available = true;

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint index, out State state);

    public static ushort Buttons()
    {
        if (!available) return 0;
        try { return XInputGetState(0, out var state) == 0 ? state.Buttons : (ushort)0; }
        catch (DllNotFoundException) { available = false; }
        catch (EntryPointNotFoundException) { available = false; }
        return 0;
    }
}
