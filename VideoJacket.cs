using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace PacDancegameDemo;

// Ask Windows for a real video frame (never a file icon). Its video thumbnail
// provider chooses a representative frame and may reuse the Windows cache.
internal static class VideoJacket
{
    public static Task<BitmapSource?> ExtractAsync(string path)
    {
        var completion = new TaskCompletionSource<BitmapSource?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new Thread(() =>
        {
            try { completion.TrySetResult(Extract(path)); }
            catch (Exception ex) when (ex is ExternalException or ArgumentException or InvalidOperationException
                or NotSupportedException or IOException or UnauthorizedAccessException)
            { completion.TrySetResult(null); }
        }) { IsBackground = true, Name = "Arcade Mix video jacket" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completion.Task;
    }

    private static BitmapSource? Extract(string path)
    {
        if (!File.Exists(path) || CoInitializeEx(IntPtr.Zero, 2) < 0) return null;
        IShellItemImageFactory? item = null;
        IntPtr handle = IntPtr.Zero;
        try
        {
            Guid iid = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out item) < 0 || item is null ||
                item.GetImage(new NativeSize(512, 512), 0x08 /* SIIGBF_THUMBNAILONLY */, out handle) < 0 ||
                handle == IntPtr.Zero)
                return null;

            var image = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally
        {
            if (handle != IntPtr.Zero) DeleteObject(handle);
            if (item is not null) Marshal.ReleaseComObject(item);
            CoUninitialize();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeSize(int width, int height)
    {
        public readonly int Width = width;
        public readonly int Height = height;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(NativeSize size, uint flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(IntPtr reserved, uint apartment);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoUninitialize();
}
