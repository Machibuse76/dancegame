using PacDancegameDemo;

int passed = 0;
void Test(string name, Action run)
{
    run();
    Console.WriteLine($"PASS  {name}");
    passed++;
}
static void Check(bool condition)
{
    if (!condition) throw new Exception("Assertion failed");
}
static void Near(double actual, double expected) => Check(Math.Abs(actual - expected) < .000001);

const string sm = """
    #TITLE:Testing;
    #OFFSET:-0.25;
    #BPMS:0=120,4=60;
    #STOPS:2=0.5;
    #NOTES:
      dance-single:
      :
      Easy:
      3:
      0,0,0,0,0:
    1001
    0200
    0000 // stop
    0000
    ,
    0300
    0010
    ;
    #NOTES:
      dance-double:
      :
      Hard:
      9:
      0,0,0,0,0:
    10000001
    ;
    """;
Test("SM timing, stops, offset, positions, simultaneous arrows and holds", () =>
{
    var chart = Charts.ReadSm(sm).Single();
    Check(chart.Name == "Easy" && chart.Meter == 3 && chart.Steps.Count == 4);
    Check(chart.Steps.Take(2).Select(n => n.Lane).SequenceEqual(new[] { 0, 3 }));
    Near(chart.Steps[0].Time, .25);
    Near(chart.Steps[2].Time, .75);
    Near(chart.Steps[2].Tail!.Value, 2.75);
    Near(chart.Steps[3].Time, 4.75);
});
Test("stop begins after notes at its exact beat", () =>
{
    var chart = Charts.ReadSm(sm.Replace("0000 // stop", "0010 // stop")).Single();
    Near(chart.Steps[3].Time, 1.25);
});
Test("invalid and unsupported chart data isn't silently played", () =>
{
    foreach (string content in new[] { sm.Replace("0300", "0000"), sm.Replace("0=120", "0=0"), sm.Replace("0200", "0400") })
    {
        bool rejected = false;
        try { Charts.ReadSm(content); } catch (FormatException) { rejected = true; }
        Check(rejected);
    }
});
Test("practice charts are repeatable, denser by level, and preserve tempo", () =>
{
    var basic = Charts.Practice(0, 120, 2, 34);
    var difficult = Charts.Practice(1, 120, 2, 34);
    var expert = Charts.Practice(2, 120, 2, 34);
    Check(basic.Steps.Count < difficult.Steps.Count && difficult.Steps.Count < expert.Steps.Count);
    Check(expert.Steps.SequenceEqual(Charts.Practice(2, 120, 2, 34).Steps));
    Check(basic.Bpm == difficult.Bpm && difficult.Bpm == expert.Bpm);
    Check(expert.Steps.All(n => n.Time < 34 && !(n.Tail >= 34)));
    Check(expert.Steps.Any(n => n.Tail is not null));
    Check(expert.Steps.GroupBy(n => n.Time).Any(g => g.Count() > 1));
    foreach (var lane in expert.Steps.GroupBy(n => n.Lane))
    {
        double end = double.NegativeInfinity;
        foreach (var n in lane) { Check(n.Time > end); end = n.Tail ?? n.Time; }
    }
});
Test("timestamp windows aren't tied to scroll speed", () =>
{
    Check(Round.Timing(.0225) == Judge.Marvelous && Round.Timing(.045) == Judge.Perfect);
    Check(Round.Timing(.090) == Judge.Great && Round.Timing(.140) == Judge.Good && Round.Timing(.141) == Judge.Miss);
});
Test("chooses nearest pending note within the correct lane", () =>
{
    var round = new Round([new(0, 1), new(0, 1.16), new(1, 1.16)]);
    Check(!round.Press(3, 1.09));
    Check(round.Press(0, 1.10));
    Check(round.Steps[0].State == StepState.Ready && round.Steps[1].State == StepState.Done);
    Check(round.Steps[2].State == StepState.Ready);
});
Test("two arrows in a jump score independently", () =>
{
    var round = new Round([new(0, 1), new(3, 1)]);
    Check(round.Press(0, 1) && round.Press(3, 1));
    Check(round.Combo == 2 && round.Counts[(int)Judge.Marvelous] == 2 && round.Score == 1_000_000);
    Check(!round.Press(3, 1.01));
});
Test("holding through a tail clears once without requiring release", () =>
{
    var round = new Round([new(1, 1, 2)]);
    Check(round.Press(1, .99));
    Check(round.Steps.Single().State == StepState.Holding);
    round.Advance(2);
    round.Release(1, 2.2);
    Check(round.Holds == 1 && round.Score == 1_000_000);
});
Test("early release drops hold; 45 ms tail grace permits a near release", () =>
{
    var round = new Round([new(1, 1, 2), new(2, 3, 4)]);
    round.Press(1, 1);
    round.Release(1, 1.7);
    round.Press(2, 3);
    round.Release(2, 3.97);
    Check(round.Holds == 1 && round.Counts[(int)Judge.Miss] == 1 && round.Score == 500_000);
});
Test("miss is consumed once, breaks combo, and lower accuracy isn't floored", () =>
{
    var round = new Round([new(0, 1), new(0, 2)]);
    Check(round.Press(0, 1.12));
    round.Advance(2.15);
    round.Advance(3);
    Check(round.Combo == 0 && round.BestCombo == 1 && round.Counts[(int)Judge.Miss] == 1);
    Near(round.Accuracy, .2);
});
Test("groove failure is bounded, and song end accounts for pending steps", () =>
{
    var round = new Round(Enumerable.Range(1, 15).Select(i => new Step(0, i)));
    round.Advance(13);
    Check(round.Failed && round.Life == 0);
    round.FinishSong();
    Check(round.Counts[(int)Judge.Miss] == 15 && round.Score == 0);
});
Console.WriteLine($"{passed} timing and scoring tests passed.");
