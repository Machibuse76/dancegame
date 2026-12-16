using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PacDancegameDemo;

internal readonly record struct KeyboardPadRead(nint Device, int Directions);

// Legacy WPF keyboard events merge all devices. Listening to WM_INPUT in parallel
// lets a cabinet assign each physical keyboard-mode dance pad to its own player.
internal sealed class RawKeyboardPads : IDisposable
{
    private const int WmInput = 0x00ff, WmDeviceChange = 0x00fe;
    private const uint Input = 0x10000003, DeviceNotify = 0x2000, Remove = 1;
    private const int DeviceRemoval = 2;
    private const uint KeyboardType = 1;
    private const ushort Break = 1;
    private readonly Window window;
    private HwndSource? source;
    private bool disposed;
    private readonly Dictionary<nint, int> directions = new();
    public event Action? Changed;
    public bool IsAvailable => source is not null;

    public RawKeyboardPads(Window window)
    {
        this.window = window;
        window.SourceInitialized += Attach;
        window.Deactivated += Clear;
        window.Closed += OnClosed;
        Attach(window, EventArgs.Empty);
    }

    public IReadOnlyList<KeyboardPadRead> Read() =>
        directions.OrderBy(pair => pair.Key.ToInt64()).Select(pair => new KeyboardPadRead(pair.Key, pair.Value)).ToArray();

    private void Attach(object? sender, EventArgs e)
    {
        if (disposed || source is not null) return;
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0 || HwndSource.FromHwnd(handle) is not { } target) return;
        if (!RegisterRawInputDevices([new RawInputDevice { Page = 1, Usage = 6, Flags = DeviceNotify, Target = handle }],
                1, (uint)Marshal.SizeOf<RawInputDevice>())) return;
        source = target;
        source.AddHook(ProcessMessage);
    }

    private nint ProcessMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WmDeviceChange && wParam == DeviceRemoval && directions.Remove(lParam)) Changed?.Invoke();
        if (message == WmInput && window.IsActive)
        {
            // RAWINPUT is variable length. Request its size first, then read only the keyboard case.
            uint headerBytes = (uint)Marshal.SizeOf<RawHeader>();
            uint bytes = 0;
            if (GetRawInputData(lParam, Input, 0, ref bytes, headerBytes) != 0 ||
                bytes < headerBytes + Marshal.SizeOf<RawKeyboard>() || bytes > 65536) return 0;
            nint buffer = Marshal.AllocHGlobal((int)bytes);
            try
            {
                uint read = GetRawInputData(lParam, Input, buffer, ref bytes, headerBytes);
                if (read == uint.MaxValue || read < headerBytes + Marshal.SizeOf<RawKeyboard>()) return 0;
                var header = Marshal.PtrToStructure<RawHeader>(buffer);
                if (header.Type != KeyboardType || header.Device == 0) return 0;
                var key = Marshal.PtrToStructure<RawKeyboard>(buffer + (int)headerBytes);
                int bit = key.Key switch
                {
                    0x25 => Floor.Left, 0x28 => Floor.Down, 0x26 => Floor.Up, 0x27 => Floor.Right, _ => 0
                };
                if (bit == 0) return 0;
                if (!directions.TryGetValue(header.Device, out int previous) && (key.Flags & Break) != 0) return 0;
                int next = (key.Flags & Break) != 0 ? previous & ~bit : previous | bit;
                if (next != previous)
                {
                    directions[header.Device] = next;
                    Changed?.Invoke();
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        // Not handled: traditional keyboard events and native input cleanup still run.
        return 0;
    }

    private void Clear(object? sender, EventArgs e)
    {
        bool anyPressed = directions.Values.Any(mask => mask != 0);
        foreach (var device in directions.Keys.ToArray()) directions[device] = 0;
        if (anyPressed) Changed?.Invoke();
    }

    private void OnClosed(object? sender, EventArgs e) => Dispose();

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        window.SourceInitialized -= Attach;
        window.Deactivated -= Clear;
        window.Closed -= OnClosed;
        if (source is { } target)
        {
            if (!target.IsDisposed) target.RemoveHook(ProcessMessage);
            RegisterRawInputDevices([new RawInputDevice { Page = 1, Usage = 6, Flags = Remove }],
                1, (uint)Marshal.SizeOf<RawInputDevice>());
        }
        source = null;
        directions.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort Page, Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawHeader
    {
        public uint Type, Size;
        public nint Device, WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboard
    {
        public ushort MakeCode, Flags, Reserved, Key;
        public uint Message, ExtraInformation;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(nint raw, uint command, nint data, ref uint size, uint headerSize);
}
