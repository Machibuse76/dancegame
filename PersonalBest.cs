using System.IO;
using System.Text.Json;

namespace PacDancegameDemo;

internal enum PersonalBestClear { None, First, Improved }

internal static class PersonalBestPace
{
    // Compare the score earned so far against the average required across
    // judged notes, not elapsed song time (breaks and hold tails can be uneven).
    public static int? Difference(int? target, int score, int judged, int total)
    {
        if (target is not > 0 || judged <= 0 || total <= 0) return null;
        int paced = (int)Math.Round(target.Value * ((double)Math.Min(judged, total) / total));
        return score - paced;
    }

    public static PersonalBestClear Clear(int? target, int score, bool cleared) =>
        !cleared || score <= 0 ? PersonalBestClear.None :
        target is not > 0 ? PersonalBestClear.First :
        score > target ? PersonalBestClear.Improved : PersonalBestClear.None;
}

internal sealed class PersonalBestBook
{
    public sealed class State
    {
        public Dictionary<string, int>? Scores { get; set; }
        public string[]? Profiles { get; set; }
    }

    private readonly string file;
    private readonly Dictionary<string, int> scores = new(StringComparer.Ordinal);
    private readonly string[] profiles = ["P1", "P2"];
    public IReadOnlyList<string> Profiles => profiles;
    public bool LastSaveSucceeded { get; private set; } = true;

    public PersonalBestBook(string? path = null)
    {
        file = Path.GetFullPath(path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PacDancegameDemo", "personal-bests.json"));
        try
        {
            if (!File.Exists(file) || JsonSerializer.Deserialize<State>(File.ReadAllText(file)) is not { } state) return;
            if (state.Scores is { } saved)
                foreach (var (key, score) in saved)
                    if (!string.IsNullOrWhiteSpace(key) && score is > 0 and <= 1_000_000) scores[key] = score;
            if (state.Profiles is [var first, var second])
            {
                profiles[0] = ScoreStore.NormalizeInitials(first);
                profiles[1] = ScoreStore.NormalizeInitials(second);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private static string Key(string chart, string profile) => chart + ":" + ScoreStore.NormalizeInitials(profile);
    public int Get(string chart, string profile) => scores.GetValueOrDefault(Key(chart, profile));

    public void SetProfile(int player, string initials)
    {
        string name = ScoreStore.NormalizeInitials(initials);
        if (profiles[player] == name && LastSaveSucceeded) return;
        profiles[player] = name;
        Save();
    }

    public void SaveClear(string chart, string profile, int score, bool cleared)
    {
        if (!cleared || score is <= 0 or > 1_000_000) return;
        string key = Key(chart, profile);
        int previous = scores.GetValueOrDefault(key);
        if (score <= previous && LastSaveSucceeded) return;
        scores[key] = Math.Max(score, previous);
        Save();
    }

    private void Save()
    {
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(new State { Scores = scores, Profiles = profiles }));
            File.Move(temporary, file, overwrite: true);
            LastSaveSucceeded = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { LastSaveSucceeded = false; }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
