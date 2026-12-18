namespace PacDancegameDemo;

internal enum DuoInputMode { Auto, XInput, UsbGamepads, KeyboardPads }
internal enum DeviceKind { XInput, UsbGamepad, KeyboardPad }

internal record DeviceFrame(string Id, DeviceKind Kind, int Directions, bool Start = false, bool Back = false,
    PadShortcut Extra = PadShortcut.None)
{
    public PadShortcut Buttons => Extra | (Start ? PadShortcut.Start : PadShortcut.None) |
        (Back ? PadShortcut.Back : PadShortcut.None);
}
internal record DevicePair(string? Player1, string? Player2)
{
    public DeviceFrame? Read(int player, IEnumerable<DeviceFrame> frames) =>
        (player == 1 ? Player1 : Player2) is { } id ? frames.FirstOrDefault(f => f.Id == id) : null;
}

internal static class DuoRouting
{
    public static DevicePair Pick(IReadOnlyList<DeviceFrame> frames, DuoInputMode mode, string? firstKeyboard, string? secondKeyboard, bool swap)
    {
        string? first, second;
        if (mode == DuoInputMode.KeyboardPads)
        {
            first = firstKeyboard;
            second = firstKeyboard != secondKeyboard ? secondKeyboard : null;
        }
        else
        {
            int xbox = frames.Count(x => x.Kind == DeviceKind.XInput);
            int usb = frames.Count(x => x.Kind == DeviceKind.UsbGamepad);
            var kind = mode == DuoInputMode.XInput || (mode == DuoInputMode.Auto && (xbox >= 2 || (xbox > 0 && usb < 2)))
                ? DeviceKind.XInput : DeviceKind.UsbGamepad;
            var matches = frames.Where(x => x.Kind == kind).Select(x => x.Id).Distinct().Take(2).ToArray();
            first = matches.FirstOrDefault();
            second = matches.Skip(1).FirstOrDefault();
        }
        return swap ? new(second, first) : new(first, second);
    }
}
