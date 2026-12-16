using System.IO;
using System.Text.Json;

namespace PacDancegameDemo;

internal sealed record LeaderboardRow(string Initials, int Score, string? Grade, bool FullCombo);

internal sealed class SongLeaderboard
{
    internal const int Limit = 10;
    private readonly string file;
    private readonly Dictionary<string, List<LeaderboardRow>> boards = new(StringComparer.Ordinal);
    public bool LastSaveSucceeded { get; private set; } = true;

    public SongLeaderboard(string? path = null)
    {
        file = Path.GetFullPath(path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PacDancegameDemo", "song-leaderboards.json"));
        try
        {
            if (!File.Exists(file)) return;
            var saved = JsonSerializer.Deserialize<Dictionary<string, List<LeaderboardRow?>>>(File.ReadAllText(file));
            if (saved is null) return;
            foreach (var (key, board) in saved)
            {
                if (string.IsNullOrWhiteSpace(key) || board is null) continue;
                boards[key] = board.OfType<LeaderboardRow>().Where(r => r.Score > 0)
                    .Select(r => r with { Initials = ScoreStore.NormalizeInitials(r.Initials) })
                    .OrderByDescending(r => r.Score).Take(Limit).ToList();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
    }

    // Authored charts keep separate boards when their steps change. Generated
    // practice charts use song and level, not the estimated per-run beat grid.
    public static string Key(string songPath, Chart chart) => ScoreStore.ChartKey(songPath, chart.Steps.Count == 0
        ? chart with { Bpm = 0 } : chart);

    public IReadOnlyList<LeaderboardRow> Rows(string key) =>
        boards.TryGetValue(key, out var rows) ? rows.AsReadOnly() : [];

    public void ImportBest(string key, ScoreRecord? record)
    {
        if (Rows(key).Count != 0 || record is not { Cleared: true, Score: > 0 }) return;
        boards[key] = [new(ScoreStore.NormalizeInitials(record.Initials), record.Score, record.Grade, record.FullCombo)];
        LastSaveSucceeded = Save();
    }

    // Rank both players together before handing out the cabinet's initials
    // prompts. Existing scores win ties, and P1 wins an exact new-score tie.
    public HashSet<int> Qualifying(string key, IReadOnlyList<(int Player, int Score)> candidates)
    {
        return Rows(key).Select(r => (Player: -1, r.Score))
            .Concat(candidates.Where(c => c.Score > 0).OrderBy(c => c.Player))
            .OrderByDescending(c => c.Score).Take(Limit).Where(c => c.Player >= 0)
            .Select(c => c.Player).ToHashSet();
    }

    public int Enter(string key, ArcadePlayerResult result, string initials)
    {
        if (!result.Cleared || result.Score <= 0) return 0;
        if (!boards.TryGetValue(key, out var board)) boards[key] = board = [];
        int index = board.FindIndex(r => r.Score < result.Score);
        if (index < 0) index = board.Count;
        if (index >= Limit) return 0;
        board.Insert(index, new(ScoreStore.NormalizeInitials(initials), result.Score, result.Grade, result.FullCombo));
        if (board.Count > Limit) board.RemoveAt(Limit);
        LastSaveSucceeded = Save();
        return index + 1;
    }

    private bool Save()
    {
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(boards));
            File.Move(temporary, file, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}

internal sealed class ScoreInitialEntry
{
    public const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ";
    private readonly char[] value;
    public int Cursor { get; private set; }
    public string Initials => ScoreStore.NormalizeInitials(new string(value));
    public char Character(int index) => value[index];

    public ScoreInitialEntry(string initial) => value = ScoreStore.NormalizeInitials(initial).PadRight(3).ToCharArray();

    public void Move(int direction) => Cursor = Math.Clamp(Cursor + direction, 0, 2);

    public void Rotate(int direction)
    {
        int index = Math.Max(0, Alphabet.IndexOf(value[Cursor]));
        value[Cursor] = Alphabet[(index + direction + Alphabet.Length) % Alphabet.Length];
    }
}
