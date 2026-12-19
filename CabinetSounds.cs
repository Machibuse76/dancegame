using System.IO;
using System.Windows.Media;

namespace PacDancegameDemo;

internal sealed class CabinetSounds : IDisposable
{
    private readonly Dictionary<CabinetCue, MediaPlayer> players = new();
    private readonly HashSet<CabinetCue> ready = [];
    private readonly string temporary = Path.Combine(Path.GetTempPath(), "PacDancegame-" + Guid.NewGuid().ToString("N"));
    private static string Profile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacDancegameDemo", "cabinet-volume.txt");
    public int Volume { get; private set; } = 35;

    public void Load()
    {
        try
        {
            if (File.Exists(Profile) && int.TryParse(File.ReadAllText(Profile), out int saved))
                Volume = Math.Clamp(saved, 0, 100);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        try
        {
            Directory.CreateDirectory(temporary);
            foreach (var cue in Enum.GetValues<CabinetCue>())
            {
                string path = Path.Combine(temporary, cue + ".wav");
                File.WriteAllBytes(path, CabinetAudio.Wave(cue));
                var player = new MediaPlayer { Volume = Volume / 100d };
                players.Add(cue, player);
                player.MediaOpened += (_, _) => ready.Add(cue);
                player.MediaFailed += (_, _) => ready.Remove(cue);
                player.Open(new Uri(path));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { }
    }

    public void SetVolume(int value)
    {
        Volume = Math.Clamp(value, 0, 100);
        foreach (var player in players.Values) player.Volume = Volume / 100d;
        if (Volume == 0) Stop();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Profile)!);
            File.WriteAllText(Profile, Volume.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Play(CabinetCue cue)
    {
        if (Volume == 0 || !ready.Contains(cue) || !players.TryGetValue(cue, out var player)) return;
        player.Position = TimeSpan.Zero;
        player.Play();
    }

    public void Stop(CabinetCue cue)
    {
        if (ready.Contains(cue) && players.TryGetValue(cue, out var player)) player.Stop();
    }

    public void Stop()
    {
        foreach (var (cue, player) in players)
            if (ready.Contains(cue)) player.Stop();
    }

    public void Dispose()
    {
        foreach (var player in players.Values) player.Close();
        players.Clear();
        ready.Clear();
        try { if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
