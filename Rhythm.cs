using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace PacDancegameDemo;

internal record Step(int Lane, double Time, double? Tail = null);
internal record Chart(string Name, int Meter, double Bpm, IReadOnlyList<Step> Steps)
{
    internal MascotBeat? BeatMap { get; init; }
    public string Label => Meter > 0 ? $"{Name.ToUpperInvariant()}   •   {Meter:00}" : Name.ToUpperInvariant();
}

internal static class Charts
{
    public static IReadOnlyList<Chart> ReadSm(string text)
    {
        text = Regex.Replace(text, @"(?m)//[^\r\n]*", "");
        var tags = Regex.Matches(text, @"#(\w+)\s*:(.*?);", RegexOptions.Singleline);
        string? Tag(string key) => tags.Cast<Match>().FirstOrDefault(t =>
            t.Groups[1].Value.Equals(key, StringComparison.OrdinalIgnoreCase))?.Groups[2].Value;
        var bpm = Pairs(Tag("BPMS"));
        var stops = Pairs(Tag("STOPS"));
        var offset = Tag("OFFSET") is { } value ? Number(value) : 0;
        if (bpm.Length == 0 || bpm[0].Beat != 0 || bpm.Any(p => p.Value <= 0 || p.Beat < 0)
            || stops.Any(p => p.Value < 0 || p.Beat < 0))
            throw new FormatException("The chart needs positive BPMs starting at beat zero and nonnegative stops.");

        double At(double beat)
        {
            double elapsed = -offset;
            for (int i = 0; i < bpm.Length && bpm[i].Beat < beat; i++)
                elapsed += (Math.Min(beat, i + 1 == bpm.Length ? beat : bpm[i + 1].Beat) - bpm[i].Beat) * 60 / bpm[i].Value;
            return elapsed + stops.Where(p => p.Beat + 1e-8 < beat).Sum(p => p.Value);
        }

        var beatMap = new MascotBeat(bpm, stops, -offset);
        var charts = new List<Chart>();
        foreach (Match tag in tags)
        {
            if (!tag.Groups[1].Value.Equals("NOTES", StringComparison.OrdinalIgnoreCase)) continue;
            var data = tag.Groups[2].Value.Split(':', 6);
            if (data.Length != 6 || !data[0].Trim().Equals("dance-single", StringComparison.OrdinalIgnoreCase)) continue;

            var chart = new List<Step>();
            var pending = new double?[4];
            var measures = data[5].Split(',');
            for (int measure = 0; measure < measures.Length; measure++)
            {
                var rows = measures[measure].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                for (int row = 0; row < rows.Length; row++)
                {
                    if (rows[row].Length != 4) throw new FormatException("Expected four columns in a dance-single note row.");
                    var t = At(4d * (measure + (double)row / rows.Length));
                    for (int lane = 0; lane < 4; lane++)
                    {
                        switch (rows[row][lane])
                        {
                            case '1':
                                if (pending[lane] is not null) throw new FormatException("Tap overlaps a hold.");
                                chart.Add(new(lane, t));
                                break;
                            case '2':
                                if (pending[lane] is not null) throw new FormatException("Overlapping hold notes.");
                                pending[lane] = t;
                                break;
                            case '3':
                                if (pending[lane] is not { } head) throw new FormatException("Hold tail has no head.");
                                chart.Add(new(lane, head, t));
                                pending[lane] = null;
                                break;
                            case '4':
                                throw new FormatException("Roll notes aren't supported in this version.");
                        }
                    }
                }
            }
            if (pending.Any(x => x is not null)) throw new FormatException("Unfinished hold in chart.");
            if (chart.Count > 0)
                charts.Add(new(data[2].Trim(), int.TryParse(data[3].Trim(), out int meter) ? meter : 0,
                    bpm[0].Value, chart.OrderBy(n => n.Time).ThenBy(n => n.Lane).ToArray()) { BeatMap = beatMap });
        }
        if (charts.Count == 0) throw new FormatException("No playable dance-single charts found.");
        return charts.OrderBy(c => c.Meter).ToArray();
    }

    private static (double Beat, double Value)[] Pairs(string? text) => (text ?? "")
        .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split('=', 2))
        .Select(p => p.Length == 2 ? (Beat: Number(p[0]), Value: Number(p[1])) : throw new FormatException("Invalid timing pair."))
        .OrderBy(p => p.Beat).ToArray();

    private static double Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value)
            ? value : throw new FormatException("Invalid timing number.");

    public static Chart Practice(int level, double bpm, double start, double seconds)
    {
        bpm = double.IsFinite(bpm) ? Math.Clamp(bpm, 40, 300) : 120;
        double beat = 60 / bpm;
        int[] pattern = [0, 1, 2, 3, 2, 1, 0, 3, 1, 2, 3, 0, 2, 3, 1, 0];
        var steps = new List<Step>();
        for (int i = 0; i < 20000; i++)
        {
            double t = start + i * beat;
            if (t >= seconds - .15) break;
            if (t < 0 || (level == 0 && i % 2 != 0)) continue;
            int lane = pattern[i % pattern.Length];
            if (level > 0 && i % 16 == 8 && t + 2 * beat < seconds - .10)
                steps.Add(new(lane, t, t + 2 * beat));
            else
                steps.Add(new(lane, t));
            if (level > 0 && i % 8 == 6)
                steps.Add(new((lane + 2) % 4, t));
            if (level == 2 && i % 4 is 1 or 2 && t + beat / 2 < seconds - .15)
                steps.Add(new((lane + 2) % 4, t + beat / 2));
        }
        // Generated charts never require a second press on a lane that's already held.
        var heldThrough = new double[4];
        Array.Fill(heldThrough, double.NegativeInfinity);
        var playable = new List<Step>();
        foreach (var step in steps.OrderBy(n => n.Time).ThenBy(n => n.Lane))
        {
            if (step.Time <= heldThrough[step.Lane]) continue;
            heldThrough[step.Lane] = step.Tail ?? step.Time;
            playable.Add(step);
        }
        return new(new[] { "Basic", "Difficult", "Expert" }[level], 0, bpm, playable) { BeatMap = new(bpm, start) };
    }
}

internal enum Judge { Marvelous, Perfect, Great, Good, Miss }
internal enum StepState { Ready, Holding, Done }

internal sealed class PlayStep(Step step)
{
    public Step Note { get; } = step;
    public StepState State { get; set; }
    public Judge Head { get; set; }
    public double? TimingError { get; set; }
}

internal sealed class Round
{
    internal const double MarvelousWindow = .0225, PerfectWindow = .045, GreatWindow = .090, Window = .140, TimingReadoutWindow = .025;
    public List<PlayStep> Steps { get; }
    public int[] Counts { get; } = new int[5];
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public int Holds { get; private set; }
    public int EarlyHits { get; private set; }
    public int LateHits { get; private set; }
    public double? LastTimingError { get; private set; }
    public int LastJudgedLane { get; private set; } = -1;
    public double Life { get; private set; } = .65;
    public double Accuracy => Steps.Count == 0 ? 0 : Points / (double)(5 * Steps.Count);
    public int Score => (int)Math.Round(Accuracy * 1_000_000);
    // Bonuses decorate the cabinet score; Score and Accuracy remain the ranking inputs.
    public string MultiplierTag => BonusQuarters(Combo) switch
    {
        5 => "×1.25", 6 => "×1.5", 7 => "×1.75", 8 => "×2", _ => ""
    };
    public int ComboBonus => Steps.Count == 0 ? 0 : (int)Math.Round(bonusQuarterPoints * 1_000_000d / (20d * Steps.Count));
    public bool CompletedFullCombo => finishedSong && !Failed && Steps.Count > 0 && Combo == Steps.Count;
    public int FullComboBonus => CompletedFullCombo ? 50_000 : 0;
    public int ArcadeScore => Score + ComboBonus + FullComboBonus;
    public bool Failed => Life <= 0;
    public event Action<Judge, bool>? Judged;
    private int Points;
    private long bonusQuarterPoints;
    private bool finishedSong;
    private int nextExpiry;
    private readonly PlayStep?[] holding = new PlayStep?[4];
    private readonly List<PlayStep>[] lanes;

    public Round(IEnumerable<Step> steps)
    {
        Steps = steps.OrderBy(n => n.Time).ThenBy(n => n.Lane).Select(n => new PlayStep(n)).ToList();
        lanes = Enumerable.Range(0, 4).Select(i => Steps.Where(s => s.Note.Lane == i).ToList()).ToArray();
    }

    public static Judge Timing(double absoluteError) => absoluteError switch
    {
        <= MarvelousWindow => Judge.Marvelous, <= PerfectWindow => Judge.Perfect, <= GreatWindow => Judge.Great,
        <= Window => Judge.Good, _ => Judge.Miss
    };

    public void Advance(double now)
    {
        for (int i = 0; i < 4; i++)
            if (holding[i] is { } held && now >= held.Note.Tail!.Value)
                Finish(held, held.Head, true);
        while (nextExpiry < Steps.Count && Steps[nextExpiry].Note.Time + Window < now && !Failed)
        {
            var note = Steps[nextExpiry++];
            if (note.State == StepState.Ready) Finish(note, Judge.Miss, false);
        }
    }

    public bool Press(int lane, double now)
    {
        Advance(now);
        if (Failed || holding[lane] is not null) return false;
        PlayStep? best = null;
        var list = lanes[lane];
        int lo = 0, hi = list.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (list[mid].Note.Time < now - Window) lo = mid + 1; else hi = mid;
        }
        double error = double.PositiveInfinity;
        for (int i = lo; i < list.Count && list[i].Note.Time <= now + Window; i++)
        {
            double delta = Math.Abs(list[i].Note.Time - now);
            if (list[i].State != StepState.Ready || delta >= error || Timing(delta) == Judge.Miss) continue;
            best = list[i]; error = delta;
        }
        if (best is null) return false;
        var judge = Timing(error);
        best.TimingError = now - best.Note.Time;
        if (best.Note.Tail is not null)
        {
            best.State = StepState.Holding;
            best.Head = judge;
            holding[lane] = best;
        }
        else Finish(best, judge, false);
        return true;
    }

    public void Release(int lane, double now)
    {
        Advance(now);
        if (holding[lane] is { } held)
        {
            bool success = now >= held.Note.Tail!.Value - .045;
            Finish(held, success ? held.Head : Judge.Miss, success);
        }
    }

    public void FinishSong()
    {
        foreach (var note in Steps)
            if (note.State != StepState.Done) Finish(note, Judge.Miss, false);
        finishedSong = true;
    }

    private void Finish(PlayStep step, Judge judge, bool hold)
    {
        if (step.State == StepState.Holding) holding[step.Note.Lane] = null;
        step.State = StepState.Done;
        LastTimingError = judge == Judge.Miss ? null : step.TimingError;
        if (LastTimingError <= -TimingReadoutWindow) EarlyHits++;
        else if (LastTimingError >= TimingReadoutWindow) LateHits++;
        LastJudgedLane = step.Note.Lane;
        Counts[(int)judge]++;
        int points = judge switch { Judge.Marvelous or Judge.Perfect => 5, Judge.Great => 4, Judge.Good => 2, _ => 0 };
        Points += points;
        if (judge == Judge.Miss) Combo = 0;
        else
        {
            BestCombo = Math.Max(BestCombo, ++Combo);
            bonusQuarterPoints += points * (BonusQuarters(Combo) - 4);
        }
        if (hold) Holds++;
        Life = Math.Clamp(Life + (judge switch { Judge.Miss => -.055, Judge.Good => .004, _ => .018 }), 0, 1);
        Judged?.Invoke(judge, hold);
    }

    private static int BonusQuarters(int combo) => combo switch
    {
        >= 100 => 8, >= 50 => 7, >= 25 => 6, >= 10 => 5, _ => 4
    };
}
