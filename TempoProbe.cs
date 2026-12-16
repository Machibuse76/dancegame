using System.Collections.Concurrent;
using System.IO;
using NAudio.Wave;

namespace PacDancegameDemo;

internal static class TempoProbe
{
    private static readonly ConcurrentDictionary<(string Path, long Bytes, long Modified), Lazy<Task<TempoEstimate?>>> Cache = new();
    private static readonly SemaphoreSlim Decoder = new(1);

    public static Task<TempoEstimate?> Get(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return Task.FromResult<TempoEstimate?>(null);
            var id = (info.FullName, info.Length, info.LastWriteTimeUtc.Ticks);
            if (Cache.Count >= 128)
            {
                foreach (var entry in Cache)
                    if (entry.Value.IsValueCreated && entry.Value.Value.IsCompleted)
                    { Cache.TryRemove(entry.Key, out _); if (Cache.Count < 96) break; }
                if (Cache.Count >= 128) return Task.FromResult<TempoEstimate?>(null);
            }
            return Cache.GetOrAdd(id, key => new(() => AnalyzeAsync(key.Path))).Value;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException)
        { return Task.FromResult<TempoEstimate?>(null); }
    }

    private static async Task<TempoEstimate?> AnalyzeAsync(string path)
    {
        if (!await Decoder.WaitAsync(TimeSpan.FromSeconds(6)).ConfigureAwait(false)) return null;
        try { return await Task.Run(() => Analyze(path)).ConfigureAwait(false); }
        finally { Decoder.Release(); }
    }

    private static TempoEstimate? Analyze(string path)
    {
        try
        {
            if (!OperatingSystem.IsWindows()) return null;
            using var reader = new MediaFoundationReader(path);
            var format = reader.WaveFormat;
            if (format.Encoding != WaveFormatEncoding.Pcm || format.BitsPerSample != 16 ||
                format.Channels is < 1 or > 8 || format.SampleRate is < 8000 or > 192000) return null;
            int stride = format.BlockAlign;
            int block = Math.Max(1, format.SampleRate / 100);
            var buffer = new byte[stride * block * 10];
            var envelope = new List<double>(9000);
            int frames = 0, count;
            double energy = 0;
            while (envelope.Count < 9000 && (count = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (int p = 0; p + stride <= count; p += stride)
                {
                    for (int channel = 0; channel < format.Channels; channel++)
                    {
                        int i = p + channel * 2;
                        double sample = (short)(buffer[i] | buffer[i + 1] << 8) / 32768d;
                        energy += sample * sample;
                    }
                    if (++frames < block) continue;
                    envelope.Add(Math.Sqrt(energy / (frames * format.Channels)));
                    frames = 0;
                    energy = 0;
                    if (envelope.Count >= 9000) break;
                }
            }
            return TempoEstimator.FromEnvelope(envelope.ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or
            InvalidOperationException or System.Runtime.InteropServices.ExternalException or NotSupportedException or DllNotFoundException)
        { return null; }
    }
}
