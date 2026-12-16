using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PacDancegameDemo;

internal sealed record ArcadePlayerResult(string Chart, int Score, int BestCombo, bool Cleared, bool FullCombo, string? Grade = null);
internal sealed record ArcadeStageResult(int Number, string Song, IReadOnlyList<ArcadePlayerResult> Players);

/// <summary>A set of player-selected stages. A failed song still uses one stage.</summary>
internal sealed class ArcadeSession
{
    private readonly List<ArcadeStageResult> stages = new();

    public ArcadeSession(int players, int stageCount = 3)
    {
        if (players is < 1 or > 2) throw new ArgumentOutOfRangeException(nameof(players));
        if (stageCount is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(stageCount));
        Players = players;
        StageCount = stageCount;
        Stages = stages.AsReadOnly();
    }

    public int Players { get; }
    public int StageCount { get; }
    public const string ExtraStageRule = "ONE PLAYER · AA OR BETTER ON ALL 3 STAGES";
    public bool ExtraUnlocked => StageCount == 3 && stages.Count >= StageCount &&
        Enumerable.Range(0, Players).Any(player => stages.Take(StageCount).All(stage =>
            stage.Players[player] is { Cleared: true, Grade: "AA" or "AAA" }));
    public int TotalStages => StageCount + (ExtraUnlocked ? 1 : 0);
    public int StageNumber => Math.Min(stages.Count + 1, TotalStages);
    public bool Completed => stages.Count >= TotalStages;
    public bool IsExtraStage => StageNumber > StageCount;
    public bool IsFinalStage => StageNumber == StageCount;
    public IReadOnlyList<ArcadeStageResult> Stages { get; }

    public ArcadeStageResult Record(string song, params ArcadePlayerResult[] players)
    {
        if (Completed) throw new InvalidOperationException("This set already ended.");
        ArgumentException.ThrowIfNullOrWhiteSpace(song);
        ArgumentNullException.ThrowIfNull(players);
        if (players.Length != Players || players.Any(result => result is null))
            throw new ArgumentException("Supply a result for every player in order.", nameof(players));

        var stage = new ArcadeStageResult(StageNumber, song, Array.AsReadOnly(players.ToArray()));
        stages.Add(stage);
        return stage;
    }

    public int Total(int player)
    {
        if (player < 1 || player > Players) throw new ArgumentOutOfRangeException(nameof(player));
        return (int)Math.Clamp(stages.Sum(s => (long)s.Players[player - 1].Score), 0, int.MaxValue);
    }
}

/// <summary>The initials of the best score, and the best combo/awards achieved on any run.</summary>
internal sealed record ScoreRecord(
    string Song, string Chart, string Initials, int Score, int BestCombo, bool Cleared, bool FullCombo, string? Grade = null);

internal sealed class ScoreStore
{
    private readonly string path;
    private readonly Dictionary<string, ScoreRecord> records = new(StringComparer.Ordinal);

    public ScoreStore(string? path = null)
    {
        this.path = Path.GetFullPath(path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PacDancegameDemo", "local-scores.json"));
        Load();
    }

    public bool LastSaveSucceeded { get; private set; } = true;

    public static string NormalizeInitials(string? initials)
    {
        string trimmed = new((initials ?? "").ToUpperInvariant().Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9').Take(3).ToArray());
        return trimmed.Length == 0 ? "YOU" : trimmed;
    }

    /// <summary>Keys by song identity and the exact playable chart, not just its difficulty label.</summary>
    public static string ChartKey(string songPath, Chart chart)
    {
        string identity = Path.GetFullPath(songPath).Replace('\\', '/');
        // Portable song folders keep their records when the project is rebuilt or moved.
        const string songs = "/Assets/Songs/";
        int assetIndex = identity.LastIndexOf(songs, StringComparison.OrdinalIgnoreCase);
        if (assetIndex >= 0) identity = identity[(assetIndex + 1)..];

        using var bytes = new MemoryStream();
        using (var encoded = new BinaryWriter(bytes, Encoding.UTF8, leaveOpen: true))
        {
            encoded.Write("arcade-score-v1");
            encoded.Write(identity.ToUpperInvariant());
            encoded.Write(chart.Name.ToUpperInvariant());
            encoded.Write(chart.Meter);
            encoded.Write(chart.Bpm);
            encoded.Write(chart.Steps.Count);
            foreach (var step in chart.Steps.OrderBy(n => n.Time).ThenBy(n => n.Lane).ThenBy(n => n.Tail))
            {
                encoded.Write(step.Lane);
                encoded.Write(step.Time);
                encoded.Write(step.Tail.HasValue);
                if (step.Tail is double tail) encoded.Write(tail);
            }
        }

        return Convert.ToHexString(SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length)));
    }

    private static readonly string[] Grades = ["E", "D", "C", "B", "A", "AA", "AAA"];
    private static string? BestGrade(string? prior, string? latest)
    {
        int rank = Math.Max(Array.IndexOf(Grades, prior), Array.IndexOf(Grades, latest));
        return rank < 0 ? null : Grades[rank];
    }

    public ScoreRecord? Get(string key) => records.GetValueOrDefault(key);

    public ScoreRecord Submit(string key, string song, ArcadePlayerResult result, string? initials)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(song);
        ArgumentNullException.ThrowIfNull(result);

        var prior = Get(key);
        bool newHigh = prior is null || result.Score > prior.Score;
        var next = new ScoreRecord(song, result.Chart,
            newHigh ? NormalizeInitials(initials) : prior!.Initials,
            Math.Max(Math.Max(0, result.Score), prior?.Score ?? 0),
            Math.Max(Math.Max(0, result.BestCombo), prior?.BestCombo ?? 0),
            result.Cleared || prior?.Cleared == true,
            (result.Cleared && result.FullCombo) || prior?.FullCombo == true,
            BestGrade(prior?.Grade, result.Grade));

        if (prior != next || !LastSaveSucceeded)
        {
            records[key] = next;
            LastSaveSucceeded = Save();
        }
        return next;
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(path)) return;
            using var input = File.OpenRead(path);
            var stored = JsonSerializer.Deserialize<Dictionary<string, ScoreRecord?>>(input);
            if (stored is null) return;
            foreach (var (key, record) in stored)
                if (!string.IsNullOrWhiteSpace(key) && record is { Score: >= 0, BestCombo: >= 0 }
                    && !string.IsNullOrWhiteSpace(record.Song) && !string.IsNullOrWhiteSpace(record.Chart))
                    records[key] = record with { Initials = NormalizeInitials(record.Initials) };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A missing/corrupt or unwritable profile must not prevent playing.
        }
    }

    private bool Save()
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, records);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
