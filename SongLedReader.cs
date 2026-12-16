using System.IO;
using NAudio.Wave;

namespace PacDancegameDemo;

/// <summary>Analyze the actual playback file off the UI thread. Never changes playback or timing.</summary>
internal sealed class SongLedReader : IDisposable
{
    // An abandoned decode can finish its current read, but cannot pile up concurrent readers.
    private static readonly SemaphoreSlim Decoder = new(1);
    private CancellationTokenSource? stop;
    private AudioLevelTrack? track;

    public void Begin(string path, double seconds)
    {
        Dispose();
        if (!OperatingSystem.IsWindows() || !double.IsFinite(seconds) || seconds <= 0) return;
        var output = new AudioLevelTrack(seconds);
        track = output;
        stop = new CancellationTokenSource();
        var token = stop.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Decoder.WaitAsync(token).ConfigureAwait(false);
                try { Read(path, output, token); }
                finally { Decoder.Release(); }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or
                InvalidOperationException or System.Runtime.InteropServices.ExternalException or NotSupportedException or DllNotFoundException)
            {
                // A song can still be playable when this optional decode isn't supported.
            }
        });
    }

    public AudioLevel At(double seconds) => track?.At(seconds) ?? default;

    public void Dispose()
    {
        track = null;
        var previous = stop;
        stop = null;
        if (previous is null) return;
        previous.Cancel();
        previous.Dispose();
    }

    private static void Read(string path, AudioLevelTrack output, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var reader = new MediaFoundationReader(path);
        var format = reader.WaveFormat;
        bool floating = format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32;
        bool pcm = format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 16;
        if ((!pcm && !floating) || format.Channels is < 1 or > 8 || format.SampleRate is < 8000 or > 192000) return;
        int stride = format.BlockAlign;
        if (stride != format.Channels * (floating ? 4 : 2)) return;
        var meter = new AudioMeter(format.SampleRate, format.Channels);
        int block = stride * 4096;
        var bytes = new byte[block + stride];
        int carry = 0;
        while (!token.IsCancellationRequested)
        {
            int read = reader.Read(bytes, carry, block);
            if (read <= 0) break;
            int total = read + carry, offset = 0;
            for (; offset + stride <= total; offset += stride)
            {
                if (meter.ReadPcmFrame(bytes.AsSpan(offset, stride), floating) is { } level && !output.Add(level)) return;
            }
            carry = total - offset;
            if (carry != 0) bytes.AsSpan(offset, carry).CopyTo(bytes);
        }
        if (!token.IsCancellationRequested && meter.Flush() is { } tail) output.Add(tail);
    }
}
