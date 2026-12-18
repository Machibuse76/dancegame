using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace PacDancegameDemo;

internal enum CalloutPriority { Judgement = 1, Ready, Go, Combo, Streak, Break, RunWarning, Result }
internal record CalloutClip(string Key, string Path, CalloutPriority Priority);

internal sealed record RunCallout(string Key, CabinetCue Sound, int ResultRank)
{
    private static readonly RunCallout[] Definitions =
    [
        new("danger", CabinetCue.Danger, 0),
        new("comeback", CabinetCue.Comeback, 0),
        new("full-combo", CabinetCue.FullCombo, 1),
        new("great-full-combo", CabinetCue.GreatFullCombo, 2),
        new("perfect-full-combo", CabinetCue.PerfectFullCombo, 3),
        new("new-record", CabinetCue.NewRecord, 4),
        new("marvelous-full-combo", CabinetCue.MarvelousFullCombo, 5),
        new("grand-champion", CabinetCue.Extra, 6)
    ];
    public static RunCallout? Find(string key) => Array.Find(Definitions, cue => cue.Key == key);
    public static RunCallout Prefer(RunCallout? current, RunCallout next) =>
        current is null || next.ResultRank > current.ResultRank ? next : current;
}

// The catalog only knows filenames and game events; it can be tested without an audio device.
internal sealed class CalloutLibrary
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["hold"] = "hold-ok",
        ["ready"] = "stage-ready", ["get-ready"] = "stage-ready",
        ["go"] = "stage-go", ["start"] = "stage-go",
        ["success"] = "stage-clear", ["clear"] = "stage-clear",
        ["song-success"] = "stage-clear", ["song-clear"] = "stage-clear",
        ["stage-success"] = "stage-clear", ["passed"] = "stage-clear",
        ["fail"] = "stage-failed", ["failed"] = "stage-failed", ["song-fail"] = "stage-failed",
        ["song-failed"] = "stage-failed", ["stage-fail"] = "stage-failed",
        ["streak-broken"] = "combo-broken", ["combo-breaker"] = "combo-broken"
    };
    private static readonly HashSet<string> FixedKeys = new(StringComparer.Ordinal)
    {
        "marvelous", "perfect", "great", "good", "miss", "hold-ok", "combo-broken",
        "stage-ready", "stage-go", "stage-clear", "stage-failed"
    };
    private readonly Dictionary<string, string> paths = new(StringComparer.Ordinal);
    public int Count => paths.Count;

    public CalloutLibrary(IEnumerable<string> files)
    {
        foreach (string path in files)
        {
            if (!Path.GetExtension(path).Equals(".mp3", StringComparison.OrdinalIgnoreCase)) continue;
            var key = Key(Path.GetFileNameWithoutExtension(path));
            if (key is not null) paths.TryAdd(key, path);
        }
    }

    private static string? Key(string basename)
    {
        string name = Regex.Replace(basename.Trim().ToLowerInvariant(), @"[\s_-]+", "-");
        if (Aliases.TryGetValue(name, out string? alias)) return alias;
        if (FixedKeys.Contains(name) || RunCallout.Find(name) is not null) return name;
        int dash = name.IndexOf('-');
        if (dash < 1 || name[..dash] is not ("combo" or "streak") ||
            !int.TryParse(name.AsSpan(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int count) || count < 2) return null;
        return name[..dash] + "-" + count.ToString(CultureInfo.InvariantCulture);
    }

    private CalloutClip? Find(string key, CalloutPriority priority) =>
        paths.TryGetValue(key, out string? path) ? new(key, path, priority) : null;

    public CalloutClip? Step(Judge judge, bool hold, int oldCombo, int combo)
    {
        if (judge == Judge.Miss)
            return (oldCombo >= 10 ? Find("combo-broken", CalloutPriority.Break) : null)
                   ?? Find("miss", CalloutPriority.Judgement);
        if (combo > oldCombo)
        {
            string count = combo.ToString(CultureInfo.InvariantCulture);
            if ((Find("streak-" + count, CalloutPriority.Streak) ?? Find("combo-" + count, CalloutPriority.Combo)) is { } milestone)
                return milestone;
        }
        if (hold && Find("hold-ok", CalloutPriority.Judgement) is { } holdClip) return holdClip;
        return Find(judge.ToString().ToLowerInvariant(), CalloutPriority.Judgement);
    }

    public CalloutClip? Ready() => Find("stage-ready", CalloutPriority.Ready);
    public CalloutClip? Go() => Find("stage-go", CalloutPriority.Go);
    public CalloutClip? Result(bool failed) => Find(failed ? "stage-failed" : "stage-clear", CalloutPriority.Result);

    public CalloutClip? Run(RunCallout cue) =>
        Find(cue.Key, cue.ResultRank == 0 ? CalloutPriority.RunWarning : CalloutPriority.Result);

    public CalloutClip? Preview()
    {
        foreach (string key in new[] { "great", "perfect", "good", "stage-clear", "stage-ready" })
            if (Find(key, CalloutPriority.Result) is { } clip) return clip;
        return paths.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault() is { } first
            ? Find(first, CalloutPriority.Result) : null;
    }
}

internal sealed class CalloutGate
{
    internal const double JudgementCooldownSeconds = .95;
    private CalloutPriority? active;
    private double nextJudgement = double.NegativeInfinity;

    // Single channel, no catch-up queue. Bigger moments can replace chatter immediately.
    public bool TryStart(CalloutPriority priority, double now)
    {
        if (active is { } current && priority <= current) return false;
        if (priority == CalloutPriority.Judgement && now < nextJudgement) return false;
        active = priority;
        nextJudgement = now + JudgementCooldownSeconds;
        return true;
    }

    public void Complete() => active = null;
    public void Reset() { Complete(); nextJudgement = double.NegativeInfinity; }
}
