using System.IO;
using System.Windows;
using System.Windows.Media;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

internal static class SongSoundtrack
{
    public static bool Open(MediaPlayer player, string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            player.Open(new Uri(path, UriKind.Absolute));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or NotSupportedException) { return false; }
    }

    public static bool Usable(MediaPlayer player) => player.HasAudio && player.NaturalDuration.HasTimeSpan &&
        player.NaturalDuration.TimeSpan.TotalSeconds >= .65;

    public static ImageSource? Picture(MediaPlayer player)
    {
        if (!player.HasVideo || player.NaturalVideoWidth <= 0 || player.NaturalVideoHeight <= 0) return null;
        return new DrawingImage(new VideoDrawing
        {
            Player = player, Rect = new Rect(0, 0, player.NaturalVideoWidth, player.NaturalVideoHeight)
        });
    }

    public static async Task<TempoEstimate?> TempoFor(SongItem song, string source, double waitSeconds)
    {
        if (song.IsDemo || song.ChartPath is not null || (song.ConfiguredBpm && song.ConfiguredFirstBeat)) return null;
        try { return await TempoProbe.Get(source).WaitAsync(TimeSpan.FromSeconds(waitSeconds)); }
        catch (TimeoutException) { return null; }
    }
}
