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
Test("single-panel taps browse while holds select or go back without moving twice", () =>
{
    var menu = new Floor.MenuPress();
    Check(menu.Update(Floor.Up, 1) == FloorAction.None && menu.Update(0, 1.1) == FloorAction.Up);
    Check(menu.Update(Floor.Down, 2) == FloorAction.None && menu.Update(0, 2.2) == FloorAction.Down);
    Check(menu.Update(Floor.Left, 3) == FloorAction.None && menu.Update(0, 3.15) == FloorAction.Left);
    Check(menu.Update(Floor.Right, 4) == FloorAction.None && menu.Update(0, 4.25) == FloorAction.Right);
    Check(menu.Update(Floor.Right, 5) == FloorAction.None && menu.Update(Floor.Right, 5.8) == FloorAction.Select);
    Check(menu.Update(Floor.Right, 6) == FloorAction.None && menu.Update(0, 6.1) == FloorAction.None);
    Check(menu.Update(Floor.Left, 7) == FloorAction.None && menu.Update(0, 7.8) == FloorAction.Back);
});
Test("held panels don't carry over from gameplay or start an unintended menu action", () =>
{
    var menu = new Floor.MenuPress();
    menu.Reset(Floor.Right);
    Check(menu.Update(Floor.Right, 2) == FloorAction.None && menu.Update(0, 3) == FloorAction.None);
    Check(menu.Update(Floor.Up | Floor.Left, 4) == FloorAction.None);
    Check(menu.Update(Floor.Left, 5) == FloorAction.None && menu.Update(0, 6) == FloorAction.None);
    Check(menu.Update(Floor.Right, 7) == FloorAction.None && menu.Update(0, 7.15) == FloorAction.Right);
});
Test("USB hat diagonals decode as jumps and centered reports remain neutral", () =>
{
    Check(Floor.Pov(0) == Floor.Up && Floor.Pov(4500) == (Floor.Up | Floor.Right));
    Check(Floor.Pov(22500) == (Floor.Down | Floor.Left) && Floor.Pov(31500) == (Floor.Up | Floor.Left));
    Check(Floor.Pov(65535) == 0 && Floor.Pov(uint.MaxValue) == 0);
});
Test("generic USB button maps preserve opposite-panel jumps and axis defaults", () =>
{
    int[] buttons = [8, 2, 5, 32];
    Check(Floor.Map(buttons, [8, 32]) == (Floor.Left | Floor.Right));
    Check(Floor.Map(buttons, [2, 5]) == (Floor.Down | Floor.Up));
    Check(Floor.Axis(65535, 0, 65535) == 1 && Floor.Axis(0, 0, 65535) == -1 && Floor.Axis(33000, 0, 65535) == 0);
    Check(Floor.DefaultMask([Floor.AxisBase, Floor.AxisBase + 3]) == (Floor.Left | Floor.Down));
    Check(Floor.DefaultMask([Floor.PovBase + 2, Floor.AxisBase, Floor.AxisBase + 3]) == Floor.Up);
});
Test("a keyboard tap shorter than a video frame navigates once", () =>
{
    var menu = new Floor.MenuPress();
    Check(menu.Update(Floor.Up, 1.000) == FloorAction.None); // KeyDown
    Check(menu.Update(0, 1.006) == FloorAction.Up);         // KeyUp before the next frame
    Check(menu.Update(0, 1.016) == FloorAction.None);       // Render doesn't repeat the tap
    Check(menu.Update(Floor.Left, 2.000) == FloorAction.None);
    Check(menu.Update(Floor.Left, 2.800) == FloorAction.Back);
    menu.Reset(Floor.Left); // options opened while the key was still down
    Check(menu.Update(0, 2.810) == FloorAction.None);
});
Test("lane layout aligns each scroll path and hold with the same stationary target", () =>
{
    var lane = new LaneLayout(916, 632);
    Check(lane.Ready);
    Near(lane.Center(0), 114.5);
    Near(lane.Center(3), 801.5);
    Near(lane.NoteCenter(0, 1.55), lane.Target);
    Near(lane.NoteCenter(0, 2.1), lane.Target);
    Near(lane.NoteCenter(1.55, 1.55), lane.Height + lane.ArrowSize / 2);
    Near(lane.NoteCenter(.6, 1.55) - lane.NoteCenter(.2, 1.55), .4 * lane.Speed(1.55));
    Check(!new LaneLayout(916, 0).Ready);
});
Test("visual clock advances between coarse samples and never jumps backward", () =>
{
    var clock = new ScrollClock();
    Near(clock.Advance(5, 0), 5);
    Check(clock.Advance(5, .016) > 5);
    double previous = clock.Advance(5.03, .032);
    Check(clock.Advance(5.025, .048) >= previous);
    previous = clock.Advance(5.06, .064);
    Check(clock.Advance(5.04, .080) >= previous);
    for (int i = 6; i < 90; i++) clock.Advance(5.06, i * .016);
    Near(clock.Time, 5.10);
    clock.Reset();
    Near(clock.Advance(1, 2), 1);
});
Test("streak milestones trigger once per reached tier and miss resets the display", () =>
{
    var streak = new Streak();
    Check(!streak.Update(9) && streak.Tier == 0 && streak.Next == 10);
    Check(streak.Update(10) && streak.Tier == 1 && streak.Milestone == 10 && streak.Next == 25);
    Check(!streak.Update(11) && streak.Count == 11);
    Check(streak.Update(25) && streak.Tier == 2);
    Check(streak.Update(50) && streak.Tier == 3);
    Check(streak.Update(100) && streak.Tier == 4 && streak.Next is null);
    Check(!streak.Update(101) && streak.Milestone == 100);
    Check(!streak.Update(0) && streak.Tier == 0 && streak.Next == 10);
    Check(streak.Update(10));
});
Test("streak display uses judged steps, breaks on misses, and leaves the score alone", () =>
{
    var round = new Round(Enumerable.Range(1, 12).Select(i => new Step(0, i)));
    var streak = new Streak();
    int milestones = 0;
    round.Judged += (_, _) => { if (streak.Update(round.Combo)) milestones++; };
    for (int i = 1; i <= 10; i++) Check(round.Press(0, i));
    Check(milestones == 1 && streak.Count == 10);
    Check(round.Score == 833333);
    round.Advance(11.3);
    Check(streak.Count == 0 && round.BestCombo == 10 && round.Score == 833333);
});
Test("stage board is centered in the viewport with non-overlapping HUD and fixed margins", () =>
{
    foreach (double width in new[] { 860d, 1024d, 1280d, 1920d, 2560d })
    {
        var stage = new StageViewport(width, 660);
        Near(stage.BoardLeft + stage.BoardWidth / 2, width / 2);
        Near(stage.LeftHud + stage.HudWidth + StageViewport.Gap, stage.BoardLeft);
        Near(stage.RightHud, stage.BoardLeft + stage.BoardWidth + StageViewport.Gap);
        Check(stage.LeftHud >= StageViewport.MarginX && stage.RightHud + stage.HudWidth <= width - StageViewport.MarginX);
        Check(stage.BoardWidth <= StageViewport.MaxBoardWidth && stage.Lanes.Ready);
    }
});
Test("each note and its receptor share one lane anchor at any stage width", () =>
{
    foreach (double width in new[] { 860d, 1024d, 1280d, 1920d })
    {
        var stage = new StageViewport(width, 660);
        double laneWidth = stage.Lanes.Width / 4;
        for (int lane = 0; lane < 4; lane++)
        {
            Near(stage.NoteLeft(lane) + stage.Lanes.ArrowSize / 2, stage.Lanes.Center(lane));
            if (lane > 0) Near(stage.NoteLeft(lane) - stage.NoteLeft(lane - 1), laneWidth);
        }
    }
});
Test("MP3 callout names are case-insensitive, optionally spaced, and missing cues are silent", () =>
{
    var voices = new CalloutLibrary(["Great.MP3", "hold_ok.mp3", "Song Success.mp3", "song-failed.mp3",
        "unknown.mp3", "fine.wav", "perfect.wav", "stage-ready.mp3", "go.mp3", "combo-10.txt"]);
    Check(voices.Count == 6);
    Check(voices.Step(Judge.Great, false, 0, 1)?.Path == "Great.MP3");
    Check(voices.Step(Judge.Good, true, 0, 1)?.Path == "hold_ok.mp3");
    Check(voices.Step(Judge.Perfect, false, 0, 1) is null);
    Check(voices.Result(false)?.Path == "Song Success.mp3" && voices.Result(true)?.Path == "song-failed.mp3");
    Check(voices.Ready()?.Priority == CalloutPriority.Ready && voices.Go()?.Priority == CalloutPriority.Go);
    Check(voices.Preview()?.Key == "great");
});
Test("exact numbered calls override judgments and streak wins a shared count", () =>
{
    var voices = new CalloutLibrary(["great.mp3", "combo-020.mp3", "streak_20.mp3", "combo-75.mp3", "streak-1.mp3"]);
    Check(voices.Count == 4);
    Check(voices.Step(Judge.Great, false, 19, 20)?.Priority == CalloutPriority.Streak);
    Check(voices.Step(Judge.Great, false, 19, 20)?.Path == "streak_20.mp3");
    Check(voices.Step(Judge.Great, false, 20, 20)?.Key == "great");
    Check(voices.Step(Judge.Great, false, 74, 75)?.Path == "combo-75.mp3");
    Check(voices.Step(Judge.Great, false, 75, 76)?.Key == "great");
});
Test("combo-breaker only plays when the player loses a built streak", () =>
{
    var voices = new CalloutLibrary(["combo-broken.mp3", "miss.mp3", "good.mp3"]);
    Check(voices.Step(Judge.Miss, false, 9, 0)?.Key == "miss");
    Check(voices.Step(Judge.Miss, false, 10, 0)?.Priority == CalloutPriority.Break);
    Check(voices.Step(Judge.Good, true, 2, 3)?.Key == "good"); // no hold clip: underlying judgement
});
Test("announcer serializes voices, gives results priority, and throttles judgment chatter", () =>
{
    var gate = new CalloutGate();
    Check(gate.TryStart(CalloutPriority.Judgement, 0));
    Check(!gate.TryStart(CalloutPriority.Judgement, .05));
    gate.Complete();
    Check(!gate.TryStart(CalloutPriority.Judgement, .2));
    Check(gate.TryStart(CalloutPriority.Combo, .2));
    Check(!gate.TryStart(CalloutPriority.Combo, .3));
    Check(gate.TryStart(CalloutPriority.Streak, .4));
    Check(gate.TryStart(CalloutPriority.Result, .5));
    Check(!gate.TryStart(CalloutPriority.Streak, .6));
    gate.Complete();
    Check(gate.TryStart(CalloutPriority.Judgement, 1.5));
    gate.Reset();
    Check(gate.TryStart(CalloutPriority.Judgement, 1.6));
});
Test("an empty pack doesn't need a voice player", () =>
{
    var voices = new CalloutLibrary([]);
    Check(voices.Count == 0 && voices.Preview() is null && voices.Go() is null && voices.Result(true) is null);
});
Test("two native pads stay separate and auto avoids mixing duplicate APIs", () =>
{
    DeviceFrame[] frames = [
        new("x:0", DeviceKind.XInput, Floor.Up), new("x:2", DeviceKind.XInput, Floor.Left),
        new("g:0", DeviceKind.UsbGamepad, Floor.Up), new("g:1", DeviceKind.UsbGamepad, Floor.Down)];
    var pair = DuoRouting.Pick(frames, DuoInputMode.Auto, null, null, false);
    Check(pair.Read(1, frames)?.Directions == Floor.Up);
    Check(pair.Read(2, frames)?.Directions == Floor.Left);
    var remaining = frames.Where(f => f.Id != "x:0").ToArray();
    Check(pair.Read(1, remaining) is null && pair.Read(2, remaining)?.Id == "x:2");
    var generic = DuoRouting.Pick(frames, DuoInputMode.UsbGamepads, null, null, true);
    Check(generic.Player1 == "g:1" && generic.Player2 == "g:0");
    var autoGeneric = DuoRouting.Pick(remaining, DuoInputMode.Auto, null, null, false);
    Check(autoGeneric.Player1 == "g:0" && autoGeneric.Player2 == "g:1");
});
Test("keyboard-mode pads may emit the same keys without sharing a player slot", () =>
{
    DeviceFrame[] frames = [new("a", DeviceKind.KeyboardPad, Floor.Right), new("b", DeviceKind.KeyboardPad, Floor.Right)];
    var pair = DuoRouting.Pick(frames, DuoInputMode.KeyboardPads, "a", "b", false);
    Check(pair.Read(1, frames)?.Id == "a" && pair.Read(2, frames)?.Id == "b");
    var duplicate = DuoRouting.Pick(frames, DuoInputMode.KeyboardPads, "a", "a", false);
    Check(duplicate.Player2 is null);
});
Test("two rounds can independently score simultaneous pads and one failure does not poison the other", () =>
{
    var notes = Enumerable.Range(1, 16).Select(i => new Step(0, i)).ToArray();
    var p1 = new Round(notes);
    var p2 = new Round(notes);
    Check(p1.Press(0, 1) && p2.Press(0, 1.07));
    for (int i = 2; i <= 16; i++)
    {
        p1.Advance(i + .2);
        Check(p2.Press(0, i));
    }
    Check(p1.Failed && !p2.Failed && p2.BestCombo == 16 && p1.BestCombo == 1);
});
Test("calibration rejects duplicate beats and outliers, while speed affects only scrolling", () =>
{
    var cal = new TimingCalibration();
    for (int beat = 4; beat < 18; beat++)
    {
        double offset = beat < 7 ? .165 : .040;
        double tap = TimingCalibration.FirstBeat + beat * TimingCalibration.BeatSeconds + offset;
        Check(cal.AddTap(tap) && !cal.AddTap(tap + .005));
    }
    Check(cal.Result() == 40);
    var options = new TimingSettings { OffsetMs = 40, ScrollMultiplier = 2 };
    Near(options.JudgeTime(1.04), 1);
    Near(options.Approach(2), 1);
    options.ScrollMultiplier = .5;
    Near(options.JudgeTime(1.04), 1);
    Near(options.Approach(2), 4);
});
Test("result timing counts only successful early and late steps outside the HUD window", () =>
{
    var run = new Round([new(0, 1), new(1, 2), new(2, 3), new(3, 4, 5), new(0, 6)]);
    Check(run.Press(0, .969) && run.Press(1, 2.033) && run.Press(2, 3.01));
    Check(run.Press(3, 3.969));
    run.Release(3, 4.5);
    run.Advance(7);
    Check(run.EarlyHits == 1 && run.LateHits == 1 && run.BestCombo == 3);
    Check(run.Counts[(int)Judge.Miss] == 2);
});

Test("signed judgements expose early and late independently of grade", () =>
{
    var r = new Round([new(0, 1), new(1, 2), new(2, 3, 4)]);
    r.Press(0, .962); Near(r.LastTimingError!.Value, -.038);
    r.Press(1, 2.047); Near(r.LastTimingError!.Value, .047);
    r.Press(2, 3.04); r.Advance(4); Near(r.LastTimingError!.Value, .040);
});
Test("Neon Circuit has three bounded authored difficulty charts", () =>
{
    var list = Showcase.Charts;
    Check(list.Count == 3 && list[0].Steps.Count < list[1].Steps.Count && list[1].Steps.Count < list[2].Steps.Count);
    foreach (var c in list)
    {
        Check(c.Bpm == 120 && c.Steps.All(n => n.Lane is >= 0 and < 4 && n.Time >= 2 && n.Time < 34 && n.Tail is not >= 34));
        foreach (var lane in c.Steps.GroupBy(n => n.Lane))
        {
            double end = -1;
            foreach (var n in lane) { Check(n.Time > end); end = n.Tail ?? n.Time; }
        }
    }
    Check(list[2].Steps.Any(n => n.Tail is not null));
});
Test("marathon visits each song once, ramps in thirds, then loops at maximum", () =>
{
    var run = new MarathonSession(6, 0);
    var random = new Random(376);
    var clear = new ArcadePlayerResult("basic", 900000, 10, true, false);
    var seen = new HashSet<int>();
    int first = 4, last = first;
    for (int i = 0; i < 6; i++)
    {
        Check(run.ChartIndex(0, 5, 0) == i / 2);
        int song = i == 0 ? first : run.Next(random)!.Value;
        Check(seen.Add(song));
        Check(run.Record(song, clear) && !run.Record(song, clear));
        last = song;
    }
    Check(run.LapComplete && run.Next(random) is null && run.Total(0) == 5400000);
    Check(run.StartNextLap() && run.Lap == 2 && run.Total(0) == 0 && run.Cleared == 0);
    Check(!run.StartNextLap() && run.Next(random) != last && run.ChartIndex(0, 5, 0) == 4);
    Check(run.ChartIndex(0, 1, 0) == 0 && run.ChartIndex(-1, 0, 0) == -1);
});

Test("marathon versus tracks separate scores and a cabinet failure ends the run", () =>
{
    var run = new MarathonSession(3, 0, 1);
    var clear = new ArcadePlayerResult("chart", 800000, 10, true, false);
    var fail = clear with { Score = 300000, Cleared = false };
    Check(run.ChartIndex(0, 4, 0) == 0 && run.ChartIndex(0, 4, 1) == 1);
    Check(run.Record(0, fail, clear));
    Check(run.Cleared == 1 && run.Total(0) == 0 && run.Total(1) == 800000 && run.Clears(1) == 1);
    Check(run.ChartIndex(0, 4, 0) == 1 && run.ChartIndex(0, 4, 1) == 2);
    Check(!run.Record(1, fail, fail) && run.RunOver && !run.LapComplete && run.Next(new Random(3)) is null);
});

Test("marathon skips unavailable songs without credit and a one-song shelf continues", () =>
{
    var run = new MarathonSession(3, 0);
    var clear = new ArcadePlayerResult("basic", 750000, 10, true, false);
    var random = new Random(3);
    Check(run.ExcludeUnavailable(0) && !run.Record(0, clear));
    Check(run.Record(1, clear) && run.Next(random) == 2);
    Check(!run.ExcludeUnavailable(1) && run.ExcludeUnavailable(2) && run.LapComplete);
    Check(run.Cleared == 1 && run.Count == 1 && run.Total(0) == 750000);
    Check(run.StartNextLap() && run.Next(random) == 1);
    Check(run.ExcludeUnavailable(1) && !run.LapComplete && run.Next(random) is null);
});

Test("arcade sets continue after failure and keep each player's total", () =>
{
    var set = new ArcadeSession(2);
    var failed = new ArcadePlayerResult("Basic", 50, 1, false, false);
    var clear = new ArcadePlayerResult("Expert", 300, 25, true, true);
    Check(set.Record("Track 1", failed, clear).Number == 1 && set.StageNumber == 2);
    set.Record("Track 2", clear, clear);
    set.Record("Track 3", failed, clear);
    Check(set.Completed && set.Total(1) == 400 && set.Total(2) == 900);
});
Test("local records round-trip and keep the best score plus clear/full combo medals", () =>
{
    string path = Path.Combine(Path.GetTempPath(), $"arcade-scores-test-{Guid.NewGuid():N}", "scores.json");
    try
    {
        var store = new ScoreStore(path);
        string key = ScoreStore.ChartKey("/example/Assets/Songs/Neon/song.mp3", Showcase.Charts[0]);
        string different = ScoreStore.ChartKey("/example/Assets/Songs/Neon/song.mp3", Showcase.Charts[1]);
        Check(key != different);
        store.Submit(key, "Neon", new("Basic", 900000, 8, true, false, "A"), "a.b!");
        store.Submit(key, "Neon", new("Basic", 850000, 35, true, true, "AAA"), "xyz");
        var best = new ScoreStore(path).Get(key);
        Check(best is { Score: 900000, Initials: "AB", BestCombo: 35, FullCombo: true, Cleared: true, Grade: "AAA" });
    }
    finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
});
Test("attract respects sample tags and per-song overrides without playing a full track", () =>
{
    var tagged = AttractPreview.FromSimfile("#TITLE:Example;"+Environment.NewLine+"#SAMPLESTART:48.5;"+Environment.NewLine+"#SAMPLELENGTH:14;");
    Check(tagged.Start == 48.5 && tagged.Length == 14);
    var track = Enumerable.Range(0, 121).Select(x => new Step(x % 4, x)).ToArray();
    var segment = AttractSegment.Select(122, tagged, track)!;
    Near(segment.Start, 48.5);
    Near(segment.End, 62.5);
    Check(segment.Steps.All(n => n.Time >= segment.Start && n.Time < segment.End));
    var overrideCut = AttractSegment.Select(122, new(13, 9), track)!;
    Near(overrideCut.Start, 13);
    Near(overrideCut.Length, 9);
});
Test("attract skips unplayable songs and caps short media without a trailing hold", () =>
{
    Check(AttractSegment.Select(1.9, default, [new(0, .8)]) is null);
    Check(AttractSegment.Select(100, default, []) is null);
    var cut = AttractSegment.Select(6, new(20, 15), [new(0, 2.5), new(1, 4, 8)])!;
    Check(cut.End < 6 && cut.Steps.Last().Tail is null);
    var sparse = AttractSegment.Select(95, default, [new(0, 89)])!;
    Check(sparse.Steps.Count == 1);
});
Test("autoplay handles chords, holds and skipped render frames at original note timestamps", () =>
{
    var cut = new AttractSegment(10, 17, [new(0, 11), new(3, 11), new(1, 12, 14), new(2, 13), new(1, 14)]);
    var autoplay = new AttractAutoplay(cut);
    autoplay.Advance(12.4);
    Check(autoplay.Round.Combo == 2 && autoplay.Lit(1, 12.4));
    autoplay.Advance(16.5);
    Check(autoplay.Round.Score == 1_000_000 && autoplay.Round.BestCombo == 5 && autoplay.Round.Holds == 1);
    Check(!autoplay.Lit(1, 16.5));
    var untouched = new Round(cut.Steps);
    Check(untouched.Score == 0 && untouched.BestCombo == 0);
});
Test("song selection defaults to Basic, then Easy or the first available chart", () =>
{
    Chart basic = new("Basic", 3, 120, []);
    Chart difficult = new("Difficult", 6, 120, []);
    Chart beginner = new("Beginner", 1, 120, []);
    Chart easy = new("Easy", 2, 120, []);
    Check(SongWheelRules.DefaultChartIndex([basic, difficult, new("Expert", 9, 120, [])]) == 0);
    Check(SongWheelRules.DefaultChartIndex([beginner, easy, basic with { Name = " bAsIc " }, difficult]) == 2);
    Check(SongWheelRules.DefaultChartIndex([beginner, easy, difficult]) == 1);
    Check(SongWheelRules.DefaultChartIndex([beginner]) == 0);
    Check(SongWheelRules.DefaultChartIndex([difficult]) == 0);
    Check(SongWheelRules.DefaultChartIndex([]) == -1);
});

Test("song wheel wraps in both directions without duplicate jackets", () =>
{
    Check(SongWheelRules.Wrap(-1, 5) == 4 && SongWheelRules.Wrap(5, 5) == 0);
    for (int count = 1; count <= 8; count++)
    {
        var slots = SongWheelRules.ReelSlots(count);
        Check(slots.Count == Math.Min(SongWheelRules.WheelSlots, count) && slots.Contains(0));
        Check(slots.Select(slot => SongWheelRules.Wrap(slot, count)).Distinct().Count() == slots.Count);
    }
});
Test("song drum foreshortens cards and curves them away on both sides", () =>
{
    var front = SongWheelRules.ReelPose(0, 490, 220);
    var above = SongWheelRules.ReelPose(-1, 490, 220);
    var below = SongWheelRules.ReelPose(1, 490, 220);
    var far = SongWheelRules.ReelPose(2, 490, 220);
    Check(front.Scale == 1 && above.Scale == below.Scale && far.Scale < below.Scale && below.Scale < front.Scale);
    Near(above.X, below.X);
    Near(above.Y + below.Y, 2 * front.Y);
    Check(far.X > below.X && below.X > front.X && far.Y > below.Y && below.Y > front.Y);
    Check(above.Angle == 0 && below.Angle == 0 && far.Opacity < below.Opacity);
    Check(SongWheelRules.VisibleSlots(190) == 5 && SongWheelRules.VisibleSlots(300) == 7);
    var edge = SongWheelRules.ReelPose(3, 600, 300);
    Check(edge.Y < 300 && edge.X < 600);
});
Test("song select gives 60 seconds after engagement, pauses on overlays, and commits once at neutral", () =>
{
    var clock = new SongSelectCountdown();
    Check(!clock.Tick(0, true, false, true) && !clock.Tick(92, true, false, true) && clock.Seconds == 60);
    Check(!clock.Tick(93, true, true, true) && clock.Armed && clock.Seconds == 60);
    Check(!clock.Tick(143, true, false, true) && clock.Seconds == 10);
    Check(!clock.Tick(144, false, false, true) && !clock.Tick(244, false, false, true));
    Check(!clock.Tick(245, true, false, true) && clock.Seconds == 10);
    Check(!clock.Tick(255, true, false, false) && clock.Seconds == 0);
    Check(clock.Tick(255.5, true, false, true) && !clock.Tick(256, true, false, true));
    clock.Reset(armed: true);
    Check(!clock.Tick(400, true, false, true) && clock.Seconds == 60);
});

Test("song picker plays explicit hooks and clamps invalid cuts to playable audio", () =>
{
    var tags = AttractPreview.FromSimfile("#SAMPLESTART:42;\n#SAMPLELENGTH:10;");
    Check(SongWheelRules.Hook(90, tags, default) == (42, 72));
    Check(SongWheelRules.Hook(90, tags, new(15, null)) == (15, 45));
    Check(SongWheelRules.Hook(90, tags, new(double.NaN, 7)) == (42, 49));
    var typical = SongWheelRules.Hook(100, default, default)!.Value;
    Near(typical.Start, 27);
    Near(typical.End - typical.Start, 30);
    var shortTrack = SongWheelRules.Hook(2, tags, default)!.Value;
    Near(shortTrack.Start, 0);
    Check(shortTrack.End < 2 && SongWheelRules.Hook(.3, tags, default) is null);
});
Test("song-wheel preview rewinds its excerpt, fades at the seam and falls back on stalls", () =>
{
    Check(MenuPreviewLoop.At(60, 60, false) == PreviewAction.Rewind);
    Check(MenuPreviewLoop.At(60, 60, true) == PreviewAction.Rewind);
    Check(MenuPreviewLoop.At(40, 60, true) == PreviewAction.TryNextSource);
    Check(MenuPreviewLoop.At(40, 60, false) == PreviewAction.KeepPlaying);
    Check(!MenuPreviewLoop.ReachedStart(59.9, 30, 60));
    Check(MenuPreviewLoop.ReachedStart(30.25, 30, 60));
    Near(MenuPreviewLoop.Volume(30, 30, 60), 0);
    Near(MenuPreviewLoop.Volume(40, 30, 60), .35);
    Near(MenuPreviewLoop.Volume(60, 30, 60), 0);
    Check(SongWheelRules.Hook(180, new(30, 42), default) == (30, 72));
    Check(SongWheelRules.Hook(180, new(30, 42), new(40, 18)) == (40, 58));
});

Test("pad-to-join requires a distinct second pad and a fresh press", () =>
{
    var gate = new PadJoinGate();
    var pair = new DevicePair("p1", "p2");
    Check(!gate.Update(new("p1", "p1"), true, true));
    Check(!gate.Update(pair, true, true)); // plugged in held
    Check(!gate.Update(pair, true, false));
    Check(gate.Update(pair, true, true));
    Check(!gate.Update(pair, true, true));
    Check(!gate.Update(pair, false, false)); // attract/overlay/active set
    Check(!gate.Update(pair, true, true));
    Check(!gate.Update(pair, true, false));
    Check(!gate.Update(new("p2", "p1"), true, true)); // swapped while held
});
Test("hold ribbons are clipped without pinning a false cap to the edge", () =>
{
    Check(HoldTrailSlice.Clip(50, 900, 600) is { Top: 50, Bottom: 600, ShowCap: false });
    Check(HoldTrailSlice.Clip(-80, 120, 600) is { Top: 0, Bottom: 120, ShowCap: true });
    Check(HoldTrailSlice.Clip(650, 900, 600) is null && HoldTrailSlice.Clip(50, 47, 600) is null);
    Check(HoldTrailSlice.Clip(50, double.NaN, 600) is null);
});
Test("hold sparkle phase stays in range and freezes with reduced motion", () =>
{
    Check(HoldTrailSlice.SparklePhase(7, true, false) == 0);
    for (double time = -.7; time < 20; time += .057)
    {
        Check(HoldTrailSlice.SparklePhase(time, false, true) is >= 0 and < 1);
        Check(HoldTrailSlice.SparklePhase(time, true, true) is >= 0 and < 1);
    }
});
Test("soundtrack candidates favor MP4, fall back to audio, and don't revisit MP4-only files", () =>
{
    var mixed = new PacDancegameDemo.Models.SongItem { Name = "Example", FilePath = "song.mp3", VideoPath = "song.mp4" };
    Check(mixed.PlaybackFiles.SequenceEqual(new[] { "song.mp4", "song.mp3" }));
    var videoOnly = new PacDancegameDemo.Models.SongItem { Name = "Example", FilePath = "Song.mp4", VideoPath = "song.mp4" };
    Check(videoOnly.PlaybackFiles.SequenceEqual(new[] { "Song.mp4" }));
    var audioOnly = new PacDancegameDemo.Models.SongItem { Name = "Example", FilePath = "song.wav" };
    Check(audioOnly.PlaybackFiles.SequenceEqual(new[] { "song.wav" }));
});
Test("tempo analysis measures the beat grid and rejects silence", () =>
{
    Check(TempoEstimator.FromEnvelope(new double[2400]) is null);
    foreach (double bpm in new[] { 85d, 113, 120, 128, 145, 170 })
    {
        var envelope = new double[3000];
        double beat = 60 / bpm;
        for (double when = .31; when < 29.9; when += beat)
        {
            int n = (int)Math.Round(100 * when);
            envelope[n] = .7;
            envelope[n + 1] = .3;
            envelope[n + 2] = .1;
        }
        var estimate = TempoEstimator.FromEnvelope(envelope);
        Check(estimate is { } got && Math.Abs(got.Bpm - bpm) < .8);
        Check(estimate is { } phase && Math.Abs(phase.FirstBeat - .31) < .04);
    }
});
Test("song tables persist ten ranked scores and never replace earlier exact ties", () =>
{
    string path = Path.Combine(Path.GetTempPath(), $"song-table-{Guid.NewGuid():N}", "scores.json");
    try
    {
        var board = new SongLeaderboard(path);
        string key = SongLeaderboard.Key("/Assets/Songs/Neon/song.mp3", Showcase.Charts[0]);
        string expert = SongLeaderboard.Key("/Assets/Songs/Neon/song.mp3", Showcase.Charts[2]);
        Check(key != expert && SongLeaderboard.Key("/Assets/Songs/Other/song.mp3", Showcase.Charts[0]) != key);
        board.ImportBest(key, new("Neon", "Basic", "OLD", 700, 20, true, false, "AA"));
        for (int n = 1; n <= 9; n++) board.Enter(key, new("Basic", n * 90, 8, true, false, "A"), "ABC");
        var again = new SongLeaderboard(path);
        Check(again.Rows(key).Count == 10 && again.Rows(key)[0].Score == 810 && again.Rows(expert).Count == 0);
        Check(again.Rows(key).Any(r => r.Initials == "OLD" && r.Score == 700));
        Check(again.Enter(key, new("Basic", 90, 7, true, false), "NEW") == 0);
        Check(again.Enter(key, new("Basic", 999, 7, false, false), "FAIL") == 0);
        Check(again.Enter(expert, new("Expert", 125, 7, true, true, "AAA"), " p!2") == 1);
        Check(new SongLeaderboard(path).Rows(expert)[0] is { Initials: "P2", FullCombo: true });
        var practice = new Chart("Basic", 0, 90, []);
        Check(SongLeaderboard.Key("/Assets/Songs/P/song.mp3", practice) ==
            SongLeaderboard.Key("/Assets/Songs/P/song.mp3", practice with { Bpm = 120 }));
    }
    finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
});
Test("simultaneous players qualify against the same top-ten cutoff", () =>
{
    string path = Path.Combine(Path.GetTempPath(), $"song-tie-{Guid.NewGuid():N}.json");
    try
    {
        var board = new SongLeaderboard(path);
        for (int n = 0; n < 9; n++) board.Enter("chart", new("Basic", 500 + n, 1, true, false), "A");
        Check(board.Qualifying("chart", [(1, 400), (0, 400)]).SetEquals([0]));
        Check(board.Qualifying("chart", [(0, 400), (1, 900)]).SetEquals([1]));
        Check(board.Qualifying("chart", [(0, 900), (1, 800)]).SetEquals([0, 1]));
    }
    finally { File.Delete(path); }
});
Test("pad initials editor wraps letters and keeps its cursor in three slots", () =>
{
    var editor = new ScoreInitialEntry("AA9");
    editor.Move(-1);
    Check(editor.Cursor == 0);
    editor.Rotate(-1);
    Check(editor.Character(0) == ' ');
    editor.Move(1);
    editor.Rotate(1);
    editor.Move(1);
    editor.Move(1);
    editor.Rotate(1);
    Check(editor.Cursor == 2 && editor.Character(2) == ' ' && editor.Initials == "B");
});
Test("milestone side strips hug the hit line on compact and cabinet fields", () =>
{
    foreach (double height in new[] { 81d, 360d, 640d, 1080d })
    {
        var field = new LaneLayout(460, height);
        var band = MilestoneBand.At(field);
        Check(band.Top >= 0 && band.Bottom <= height && band.Height <= 165);
        Check(band.Top < field.Target && field.Target < band.Bottom);
        if (height >= 360) Check(band.Bottom < height / 2);
        var reverse = field with { Reverse = true };
        var reverseBand = MilestoneBand.At(reverse);
        Check(Math.Abs(reverseBand.Top - (height - band.Bottom)) < 1e-8);
        Check(reverseBand.Top < reverse.Target && reverse.Target < reverseBand.Bottom);
    }
});
Test("streak milestones choose distinct effects and expire without strobing", () =>
{
    Check(MilestoneFrame.At(1, .22, true, true)?.Motif == MilestoneMotif.Sparks);
    Check(MilestoneFrame.At(2, .22, true, true)?.Motif == MilestoneMotif.Lightning);
    Check(MilestoneFrame.At(3, .22, true, true)?.Motif == MilestoneMotif.Fire);
    Check(MilestoneFrame.At(4, .22, true, true)?.Motif == MilestoneMotif.Confetti);
    Check(MilestoneFrame.At(3, .3, false, true) is null &&
          MilestoneFrame.At(0, .3, true, true) is null &&
          MilestoneFrame.At(4, -.1, true, true) is null &&
          MilestoneFrame.At(4, 2, true, true) is null);
    Check(MilestoneFrame.At(3, .3, true, false) == MilestoneFrame.At(3, .8, true, false));
    var flame = MilestoneFrame.At(3, .25, true, true)!.Value;
    Check(MilestoneFrame.At(3, 0, true, true)!.Value.Opacity < flame.Opacity &&
          MilestoneFrame.At(3, 1.32, true, true)!.Value.Opacity < flame.Opacity);
    Check(MilestoneFrame.EdgeWidth(280) < 28 && MilestoneFrame.EdgeWidth(1200) == 54);
});
Test("one AA-or-better player across three rounds earns exactly one extra stage", () =>
{
    var set = new ArcadeSession(2);
    var aa = new ArcadePlayerResult("Basic", 950000, 6, true, false, "AA");
    var aaa = aa with { Score = 1_000_000, Grade = "AAA" };
    var fail = aa with { Score = 6000, Cleared = false, Grade = "E" };
    Check(CabinetShow.StageTitle(null) == "FREE PLAY");
    Check(CabinetShow.StageTitle(set) == "STAGE 01");
    set.Record("One", fail, aa);
    set.Record("Two", fail, aaa);
    Check(set.IsFinalStage && CabinetShow.StageTitle(set) == "FINAL STAGE" && !set.ExtraUnlocked);
    set.Record("Three", fail, aa);
    Check(set.ExtraUnlocked && set.IsExtraStage && !set.Completed && CabinetShow.StageTitle(set) == "EXTRA STAGE");
    Check(set.Record("Bonus", aa, aa).Number == 4);
    Check(set.Completed && set.TotalStages == 4 && set.Total(2) == 3_850_000);
    try { set.Record("No second bonus", aa, aa); throw new Exception("Completed set accepted another stage"); }
    catch (InvalidOperationException) { }
});
Test("alternating AA players or a failed AA do not earn a bonus", () =>
{
    var set = new ArcadeSession(2);
    var aa = new ArcadePlayerResult("Basic", 950000, 6, true, false, "AA");
    var a = aa with { Score = 900000, Grade = "A" };
    set.Record("One", aa, a);
    set.Record("Two", aa with { Cleared = false }, aa);
    set.Record("Three", aa, aa);
    Check(!set.ExtraUnlocked && set.Completed && set.StageNumber == 3);
});
Test("cabinet countdown and grade stamp have fixed timing", () =>
{
    Check(CabinetShow.CountIn(0) == "HERE WE GO!" && CabinetShow.CountIn(1.3) == "2");
    Check(CabinetShow.CountIn(2.1) == "1" && CabinetShow.PreRollSeconds == 3);
    Near(CabinetShow.Punch(-1, .53), 1);
    Check(CabinetShow.Punch(.18, .53) > 1);
    Near(CabinetShow.Punch(.9, .53), 1);
});
Test("mascot follows authored offset, waits through stops, and adapts to BPM changes", () =>
{
    var beat = Charts.ReadSm(sm)[0].BeatMap!;
    Near(beat.At(.25), 0);
    Near(beat.At(.75), 1);
    Near(beat.At(1.40), 2);
    Near(beat.At(1.74), 2);
    Near(beat.At(2.25), 3);
    Near(beat.At(2.75), 4);
    Near(beat.At(3.75), 5);
    Near(Charts.Practice(1, 120, .12, 5).BeatMap!.At(1.12), 2);
});
Test("cabinet sound cues are distinct bounded PCM clips", () =>
{
    var clips = Enum.GetValues<CabinetCue>().Select(CabinetAudio.Wave).ToArray();
    Check(clips.Select(clip => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(clip))).Distinct().Count() == clips.Length);
    foreach (byte[] wav in clips)
    {
        Check(wav.AsSpan(0, 4).SequenceEqual("RIFF"u8) && wav.AsSpan(8, 4).SequenceEqual("WAVE"u8));
        Check(wav.AsSpan(36, 4).SequenceEqual("data"u8));
        Check(BitConverter.ToInt32(wav, 4) == wav.Length - 8 && BitConverter.ToInt32(wav, 40) == wav.Length - 44);
        Check(BitConverter.ToInt16(wav, 22) == 1 && BitConverter.ToInt32(wav, 24) == 22050);
        Check(wav.Length < 44144 && wav.Skip(44).Any(b => b != 0));
    }
});

Test("arcade moment voice clips have safe priorities and one strongest result", () =>
{
    var clips = new CalloutLibrary(["Danger.mp3", "comeback.mp3", "New_Record.mp3", "marvelous full combo.mp3"]);
    var low = RunCallout.Find("danger")!;
    var back = RunCallout.Find("comeback")!;
    var record = RunCallout.Find("new-record")!;
    var top = RunCallout.Find("marvelous-full-combo")!;
    var perfect = RunCallout.Find("perfect-full-combo")!;
    Check(clips.Count == 4 && clips.Run(low)?.Priority == CalloutPriority.RunWarning);
    Check(clips.Run(back)?.Priority == CalloutPriority.RunWarning && clips.Run(record)?.Priority == CalloutPriority.Result);
    Check(clips.Run(top)?.Key == "marvelous-full-combo" && clips.Run(perfect) is null);
    Check(RunCallout.Prefer(perfect, record) == record && RunCallout.Prefer(top, record) == top);
    var gate = new CalloutGate();
    Check(gate.TryStart(CalloutPriority.Break, 0));
    Check(gate.TryStart(CalloutPriority.RunWarning, .1));
    Check(!gate.TryStart(CalloutPriority.Streak, .2));
    Check(gate.TryStart(CalloutPriority.Result, .3));
});

Test("hold up opens player modifiers only on the song wheel and does not browse on release", () =>
{
    var menu = new Floor.MenuPress();
    Check(menu.Update(Floor.Up, 0, true) == FloorAction.None);
    Check(menu.Update(0, .22, true) == FloorAction.Up);
    Check(menu.Update(Floor.Up, 1, true) == FloorAction.None);
    Check(menu.Update(Floor.Up, 1.75, true) == FloorAction.Modifiers);
    Check(menu.Update(0, 2, false) == FloorAction.None);
    Check(menu.Update(Floor.Up, 3, false) == FloorAction.None);
    Check(menu.Update(Floor.Up, 4, false) == FloorAction.None);
    Check(menu.Update(0, 5, false) == FloorAction.Up);
});
Test("per-player modifiers keep independent speed, reverse and contrast settings", () =>
{
    var first = new PlayerOptions(2, true, 3);
    var second = new PlayerOptions();
    Near(first.Approach(2, 1.25), 1);
    Near(second.Approach(2, 1.25), 1.6);
    Check(first.Reverse && !second.Reverse && first.BackgroundAlpha == byte.MaxValue && second.BackgroundAlpha == 0);
    Check(second.Adjust(0, -1).Speed == 3 && second.Adjust(1, 1).Reverse && second.Adjust(2, -1).Background == 3);
    var restored = System.Text.Json.JsonSerializer.Deserialize<PlayerOptions>(System.Text.Json.JsonSerializer.Serialize(first));
    Check(restored == first);
    Check(new PlayerOptions(-1, true, 90).Normalize() == new PlayerOptions(null, true, 3));
});
Test("reverse moves receptors and hold tails without changing lane x or note timing", () =>
{
    var up = new LaneLayout(580, 500);
    var down = up with { Reverse = true };
    for (int lane = 0; lane < 4; lane++) Near(up.Center(lane), down.Center(lane));
    Near(up.Target + down.Target, up.Height);
    Near(up.TargetBeam + down.TargetBeam, up.Height);
    foreach (double dt in new[] { -.4, 0, .8, 2.1 })
        Near(up.NoteCenter(dt, 2.1) + down.NoteCenter(dt, 2.1), up.Height);
    double head = down.StandardTarget, tail = down.StandardNote(.7, 2.1);
    var ribbon = HoldTrailSlice.Clip(head, tail, down.Height)!.Value;
    Check(ribbon.ShowCap && down.Present(ribbon.Bottom) < down.Present(ribbon.Top));
});
Test("chart radar profiles jumps, holds, speed and stamina without double-counting chords", ChartRadarTests.Run);
Test("groove radar plots independent chart metrics with beat offsets", ChartRadarTests.GrooveAxes);

Test("music LED rails fill the stage height with evenly spaced segments", () =>
{
    foreach (double height in new[] { 80d, 426d, 720d, 1350d, 2160d })
    {
        var rail = LedRailLayout.ForHeight(height)!.Value;
        Check(rail.Top == .5 && rail.Top + rail.Height == height - .5);
        Check(rail.LitCount(0) == 0 && rail.LitCount(LedRailLayout.LevelSteps) == rail.Count);
        Check(rail.SegmentTop(rail.Count - 1) <= 5 &&
            rail.SegmentTop(0) + rail.SegmentHeight >= height - 5);
        Check(Math.Abs(rail.SegmentTop(0) - rail.SegmentTop(1) - rail.SegmentHeight - 2) < .001);
    }
    Check(LedRailLayout.ForHeight(0) is null && LedRailLayout.ForHeight(double.NaN) is null);
});

Test("music detector separates a bass tone from a treble tone and ignores phase cancellation", () =>
{
    const int rate = 16000;
    static AudioLevel Tone(int rate, int frequency, bool inverted)
    {
        var meter = new AudioMeter(rate, 2);
        Span<byte> pcm = stackalloc byte[4];
        AudioLevel last = default;
        for (int i = 0; i < rate; i++)
        {
            short left = (short)(Math.Sin(Math.Tau * frequency * i / rate) * 10000);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm, left);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm[2..], inverted ? (short)-left : left);
            if (meter.ReadPcmFrame(pcm, false) is { } read) last = read;
        }
        return last;
    }
    var bass = Tone(rate, 70, false);
    var antiPhase = Tone(rate, 70, true);
    var treble = Tone(rate, 1500, false);
    Check(bass.Bass > .7 && treble.Bass < .14);
    Check(bass.Music > .7 && treble.Music > .7);
    Near(bass.Bass, antiPhase.Bass);
    Near(bass.Music, antiPhase.Music);
    Check(Tone(rate, 0, false) == default);
});
Test("meter reads decoded float PCM and ignores invalid samples", () =>
{
    var meter = new AudioMeter(16000, 1);
    Span<byte> bytes = stackalloc byte[4];
    for (int sample = 0; sample < 630; sample++)
    {
        System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(bytes, sample == 0 ? float.NaN : .3f);
        Check(meter.ReadPcmFrame(bytes, true) is null);
    }
    var part = meter.Flush();
    Check(part is { Music: > 0, Bass: > 0 } && meter.Flush() is null);
});
Test("music level sampling follows track time; smoothing attacks quickly and decays gently", () =>
{
    var track = new AudioLevelTrack(1);
    Check(track.At(0) == default && track.At(-.1) == default);
    Check(track.Add(new(0, .1)) && track.Add(new(.8, .5)));
    Near(track.At(.02).Bass, .4);
    Near(track.At(.02).Music, .3);
    Check(track.At(.08) == default);
    var motion = new LedResponse();
    var rise = motion.Update(new(1, 1), 1);
    var decay = motion.Update(default, 1.04);
    Check(rise.Bass > .6 && decay.Bass is > .4 and < .65 && decay.Music > decay.Bass);
    motion.Reset();
    Check(motion.Update(default, 1.05) == default);
});

Test("hold down opens scores without also changing song, preserving normal taps and initials", () =>
{
    foreach (var pad in new[] { new Floor.MenuPress(), new Floor.MenuPress() })
    {
        Check(pad.Update(Floor.Down, 1, true) == FloorAction.None);
        Check(pad.Update(0, 1.2, true) == FloorAction.Down);
        Check(pad.Update(Floor.Down, 2, true) == FloorAction.None);
        Check(pad.Update(Floor.Down, 2.71, true) == FloorAction.Scores);
        pad.Reset(Floor.Down); // Overlay opens while the panel is still held.
        Check(pad.Update(0, 2.85) == FloorAction.None);
        Check(pad.Update(Floor.Down, 3) == FloorAction.None);
        Check(pad.Update(0, 4) == FloorAction.Down); // Leaderboard editor has no wheel shortcuts.
        Check(pad.Update(Floor.Left, 5) == FloorAction.None);
        Check(pad.Update(Floor.Left, 5.7) == FloorAction.Back);
    }

    var quickRelease = new Floor.MenuPress();
    Check(quickRelease.Update(Floor.Down, 0, true) == FloorAction.None);
    Check(quickRelease.Update(0, .72, true) == FloorAction.Scores);
});

Test("a fresh left or down tap selects High Scores on results without a hold", () =>
{
    foreach (int mask in new[] { Floor.Left, Floor.Down })
    {
        var pad = new Floor.MenuPress();
        pad.Reset(mask); // The player's foot may still be down when a stage fails.
        Check(pad.Update(mask, 0) == FloorAction.None);
        Check(pad.Update(0, .2) == FloorAction.None);
        Check(pad.Update(mask, 1) == FloorAction.None);
        Check(Floor.OpensResultScores(pad.Update(0, 1.12)));
    }
    Check(!Floor.OpensResultScores(FloorAction.Up) && !Floor.OpensResultScores(FloorAction.Select));
});

Test("attract rotates playable video candidates without mixing in audio-only songs", () =>
{
    var audio = new PacDancegameDemo.Models.SongItem { Name = "Audio", FilePath = "just.mp3" };
    var v1 = new PacDancegameDemo.Models.SongItem { Name = "Video 1", FilePath = "v1.mp4", VideoPath = "v1.mp4" };
    var v2 = new PacDancegameDemo.Models.SongItem { Name = "Video 2", FilePath = "v2.mp3", VideoPath = "v2.mp4" };
    var rotation = new AttractPlaylist([audio, v1, v2]);
    Check(rotation.Next() is { Song: var one, RequiresVideo: true } && one == v1);
    Check(rotation.Next() is { Song: var two, RequiresVideo: true } && two == v2);
    rotation.Reject(new(v1, true));
    Check(rotation.Next() == new AttractCandidate(v2, true));
    Check(rotation.Next() == new AttractCandidate(v2, true));
    rotation.Reject(new(v2, true));
    Check(rotation.Next() == new AttractCandidate(audio, false));

    var audioOnly = new AttractPlaylist([audio]);
    Check(audioOnly.Next() == new AttractCandidate(audio, false));
    audioOnly.Reject(new(audio, false));
    Check(audioOnly.Next() is null);
});
Test("attract defaults to a 40-second cut without extending the song wheel hook", () =>
{
    var song = new PacDancegameDemo.Models.SongItem { Name = "Video", FilePath = "song.mp4", PreviewStart = 100, PreviewLength = 12 };
    var tags = new AttractPreview(35, 14);
    var steps = Enumerable.Range(0, 150).Select(i => new Step(i % 4, i)).ToArray();
    var choice = AttractPreview.ForDemo(song, tags);
    Check(choice == new AttractPreview(100, null));
    var full = AttractSegment.Select(120, choice, steps)!;
    Near(full.Length, 40);
    Check(full.End < 120 && full.Start < 100);
    var custom = new PacDancegameDemo.Models.SongItem { Name = "Video", FilePath = "song.mp4", AttractStart = 8, AttractLength = 99 };
    var capped = AttractSegment.Select(120, AttractPreview.ForDemo(custom, tags), steps)!;
    Near(capped.Start, 8);
    Near(capped.Length, 60);
});

Test("the attract instructions show a tap, a draining hold, a jump and a clear start cue", () =>
{
    Check(AttractLesson.At(0, true) is { Scene: 0, Lanes: Floor.Up, Approach: 1, Hit: false });
    Check(AttractLesson.At(1.5, true) is { Scene: 0, Hit: true, Approach: 0 });
    Check(AttractLesson.At(4.9, true) is { Scene: 1, Lanes: Floor.Down, Held: true, Tail: > 0 and < 1, Hit: true });
    Check(AttractLesson.At(5.6, true) is { Hit: false, Tail: 0 });
    Check(AttractLesson.At(7.5, true) is { Scene: 2, Lanes: Floor.Left | Floor.Right, Hit: true });
    Check(AttractLesson.At(9, true) is { Scene: 3, Lanes: 0 });
    Check(AttractLesson.At(3.4, false) == AttractLesson.At(5.9, false));
    Check(AttractLesson.At(.5, true).Feedback == AttractLessonFeedback.None);
    Check(AttractLesson.At(1.5, true).Feedback == AttractLessonFeedback.Perfect);
    Check(AttractLesson.At(4.9, true).Feedback == AttractLessonFeedback.Holding);
    Check(AttractLesson.At(5.6, true).Feedback == AttractLessonFeedback.HoldOk);
    Check(AttractLesson.At(7.5, true).Feedback == AttractLessonFeedback.Perfect);
    Check(AttractLesson.At(10, true).Feedback == AttractLessonFeedback.None);
    Check(AttractLesson.At(5.9, false).Feedback == AttractLessonFeedback.Holding);
    Check(AttractLesson.Duration == 11);
});
Test("the lesson repeats once each lap without altering the video-first rotation", () =>
{
    var a = new PacDancegameDemo.Models.SongItem { Name = "Video A", FilePath = "a.mp4", VideoPath = "a.mp4" };
    var b = new PacDancegameDemo.Models.SongItem { Name = "Video B", FilePath = "b.mp4", VideoPath = "b.mp4" };
    var fallback = new PacDancegameDemo.Models.SongItem { Name = "Audio", FilePath = "a.wav" };
    var playlist = new AttractPlaylist([a, fallback, b]);
    var lesson = new AttractLessonCycle();
    Check(!lesson.Before(playlist.Next()!) && !lesson.Before(playlist.Next()!));
    Check(lesson.Before(playlist.Next()!) && !lesson.Before(playlist.Next()!));
    playlist.Reject(new(a, true));
    Check(lesson.Before(playlist.Next()!) && lesson.Before(playlist.Next()!));
    lesson.Reset();
    Check(!lesson.Before(playlist.Next()!));
});
Test("First Step originals have playable beginner charts and distinct valid PCM audio", () =>
{
    var tracks = StarterPack.Tracks;
    Check(tracks.Count == 2 && tracks.Select(t => t.Slug).Distinct().Count() == tracks.Count);
    var bytes = new List<byte[]>();
    foreach (var track in tracks)
    {
        Check(track.Duration is > 28 and < 35 && track.Chart is { Meter: 1 or 2, Name: "Beginner", Steps.Count: > 15 });
        Near(track.Chart.Steps[0].Time, 4 * 60 / track.Chart.Bpm);
        Check(track.Chart.Steps.All(n => n.Lane is >= 0 and < 4 && n.Time < track.Duration && (n.Tail ?? n.Time) < track.Duration));
        foreach (var lane in track.Chart.Steps.GroupBy(s => s.Lane))
        {
            double until = -1;
            foreach (var step in lane)
            {
                Check(step.Time > until);
                until = step.Tail ?? step.Time;
            }
        }
        var wav = StarterPack.Wave(track);
        Check(wav.AsSpan(0, 4).SequenceEqual("RIFF"u8) && wav.AsSpan(8, 4).SequenceEqual("WAVE"u8));
        Check(BitConverter.ToInt32(wav, 40) == wav.Length - 44 && BitConverter.ToInt32(wav, 24) == 22050);
        Check(wav.AsSpan(44).IndexOfAnyExcept((byte)0) >= 0);
        bytes.Add(wav);
    }
    Check(!bytes[0].SequenceEqual(bytes[1]));
    Check(ChartRadar.Measure(tracks[0].Chart.Steps) is { Holds: 2, Jumps: 0 });
    Check(ChartRadar.Measure(tracks[1].Chart.Steps) is { Holds: 0, Jumps: 2 });
});

Test("combo multipliers unlock at their exact milestones and misses keep earned bonus", () =>
{
    var notes = Enumerable.Range(1, 110).Select(i => new Step(i % 4, i)).ToArray();
    var first = new Round(notes);
    var second = new Round(notes);
    for (int i = 1; i < 10; i++) Check(first.Press(i % 4, i));
    Check(first.MultiplierTag.Length == 0 && first.ComboBonus == 0);
    Check(first.Press(2, 10));
    Check(first.MultiplierTag == "×1.25" && first.ComboBonus == 2273);
    for (int i = 11; i <= 100; i++)
    {
        Check(first.Press(i % 4, i));
        string expected = i >= 100 ? "×2" : i >= 50 ? "×1.75" : i >= 25 ? "×1.5" : "×1.25";
        Check(first.MultiplierTag == expected);
    }
    Near(first.Accuracy, 100 / 110d);
    Check(first.Score == 909091 && first.ArcadeScore == first.Score + first.ComboBonus);
    int earned = first.ComboBonus;
    first.Advance(101.25);
    Check(first.Combo == 0 && first.MultiplierTag.Length == 0 && first.ComboBonus == earned);
    Check(first.Press(2, 102) && first.ComboBonus == earned);
    Check(second.ComboBonus == 0 && second.MultiplierTag.Length == 0);
});
Test("holds earn combo bonus once at the tail, with the original grade score preserved", () =>
{
    var notes = Enumerable.Range(1, 9).Select(i => new Step(0, i)).Append(new Step(0, 10, 11));
    var round = new Round(notes);
    for (int i = 1; i < 10; i++) Check(round.Press(0, i));
    Check(round.Press(0, 10));
    Check(round.Combo == 9 && round.ComboBonus == 0);
    round.Advance(11);
    Check(round.Combo == 10 && round.ComboBonus == 25_000 && round.Score == 1_000_000);
    round.Release(0, 11.1);
    Check(round.ComboBonus == 25_000 && round.FullComboBonus == 0);
    round.FinishSong();
    round.FinishSong();
    Check(round.FullComboBonus == 50_000 && round.ArcadeScore == 1_075_000 && round.Score == 1_000_000);
});
Test("a missed note removes full combo eligibility without corrupting ranked scoring", () =>
{
    var run = new Round([new(0, 1), new(1, 2)]);
    Check(run.Press(0, 1));
    run.FinishSong();
    Check(run is { Score: 500_000, ArcadeScore: 500_000, ComboBonus: 0, FullComboBonus: 0 });
    var empty = new Round([]);
    empty.FinishSong();
    Check(empty.FullComboBonus == 0);
});

Test("hit particles differ by judgment, fade quickly, and honor reduced motion", () =>
{
    Check(HitParticleFrame.At(Judge.Good, false, .03, true) is { Motif: HitMotif.Dust });
    Check(HitParticleFrame.At(Judge.Great, false, .03, true) is { Motif: HitMotif.Shards });
    var start = HitParticleFrame.At(Judge.Perfect, false, .02, true)!.Value;
    var end = HitParticleFrame.At(Judge.Perfect, false, .29, true)!.Value;
    Check(start.Motif == HitMotif.Starburst && end.Progress > start.Progress && end.Opacity < start.Opacity);
    Check(HitParticleFrame.At(Judge.Marvelous, false, .12, true, 0) is { Motif: HitMotif.Prism, Count: 22 });
    Check(HitParticleFrame.At(Judge.Marvelous, true, .34, true) is { Motif: HitMotif.HoldHalo });
    Check(HitParticleFrame.At(Judge.Marvelous, true, .44, true) is null);
    Check(HitParticleFrame.At(Judge.Marvelous, true, .1, false) is null);
    Check(HitParticleFrame.At(Judge.Miss, false, .02, true) is null);
});
Test("tighter timing gets more particles within the same grade, early or late", () =>
{
    var tight = HitParticleFrame.At(Judge.Perfect, false, .12, true, .023)!.Value;
    var loose = HitParticleFrame.At(Judge.Perfect, false, .12, true, .044)!.Value;
    Check(tight.Motif == loose.Motif && tight.Count > loose.Count && tight.Opacity > loose.Opacity);
    Check(HitParticleFrame.At(Judge.Perfect, false, .12, true, -.023) == tight);
    Check(HitParticleFrame.At(Judge.Perfect, false, .12, true, double.NaN) is { Precision: .5 });
});

Test("streak wakes grow with the combo, mirror behind reverse notes and stay lane-local", () =>
{
    Check(!StreakWakeParticle.Pattern(0, 0, false).Any());
    double intensity = -1;
    foreach (int combo in new[] { 10, 18, 25, 60, 100, 200, 400 })
    {
        double sample = StreakWakeParticle.Intensity(combo);
        Check(sample > intensity && sample <= 1);
        intensity = sample;
    }
    Check(StreakWakeParticle.Intensity(int.MaxValue) == 1);
    for (int lane = 0; lane < 4; lane++)
    {
        var small = StreakWakeParticle.Pattern(1, lane, false).ToArray();
        var large = StreakWakeParticle.Pattern(4, lane, false).ToArray();
        var reverse = StreakWakeParticle.Pattern(4, lane, true).ToArray();
        Check(small.Length == 14 && large.Length == 32 && large[^1].Y > small[^1].Y);
        Check(large.Any(p => p.Glint) && large.Any(p => !p.Glint) && large[0].Opacity > large[^1].Opacity);
        for (int j = 0; j < large.Length; j++)
        {
            var p = large[j];
            Check(p.X - p.Radius * 1.25 >= 0 && p.X + p.Radius * 1.25 <= 100);
            Check(Math.Abs(p.Y + reverse[j].Y - 100) < .00001);
            Check(p.X == reverse[j].X && p.Radius == reverse[j].Radius);
        }
    }
});

Test("lane ambience grows between milestones and past 100, with a cap", () =>
{
    Check(LaneStreakParticle.Count(0) == 0 && LaneStreakParticle.Count(9) == 0);
    int prior = 0;
    foreach (int combo in new[] { 10, 15, 21, 25, 37, 50, 75, 100, 140, 200, 400 })
    {
        int count = LaneStreakParticle.Count(combo);
        Check(count > prior && count <= 48);
        prior = count;
    }
    Check(LaneStreakParticle.Count(10) == 8 && LaneStreakParticle.Count(100) == 33);
    Check(LaneStreakParticle.Count(int.MaxValue) == 48);
});

Test("ambient particles stay lane-local, don't jump at a milestone, and mirror in reverse", () =>
{
    for (int tier = 1; tier <= 4; tier++)
    for (int lane = 0; lane < 4; lane++)
    for (int slot = 0; slot < 48; slot++)
    {
        var p = LaneStreakParticle.At(tier, lane, slot, 3.5, false);
        var reverse = LaneStreakParticle.At(tier, lane, slot, 3.5, true);
        Check(p.X is > .08 and < .92 && Math.Abs(p.X - .5) > .24);
        Check(p.Radius is > 0 and < 4 && p.Opacity is >= 0 and <= .41);
        Check(p.Y is >= .06 and <= .95 && Math.Abs(p.Y + reverse.Y - 1) < .00001);
        Check(p.X == reverse.X && p.Angle == -reverse.Angle);
        Check(p.Y == LaneStreakParticle.At(1, lane, slot, 3.5, false).Y);
    }
    Check(LaneStreakParticle.At(0, 0, 0, 0, false) == default);
    Check(LaneStreakParticle.At(4, 0, 0, 2, false) != LaneStreakParticle.At(4, 0, 0, 3, false));
});

Test("streak lane tint grows with the combo but stays transparent", () =>
{
    Check(LaneStreakParticle.TintOpacity(0) == 0 && LaneStreakParticle.TintOpacity(5) == 0);
    double previous = 0;
    for (int tier = 1; tier <= 4; tier++)
    {
        double opacity = LaneStreakParticle.TintOpacity(tier);
        Check(opacity > previous && opacity < .25);
        previous = opacity;
    }
});

Test("cabinet rail lamps climb once, stay bounded, and hold still on reduced motion", () =>
{
    var early = MilestoneFrame.At(4, .35, true, true)!.Value;
    var late = MilestoneFrame.At(4, 1.12, true, true)!.Value;
    Check(early.LampCount == 11 && early.LampLevel(0) > early.LampLevel(10));
    Check(late.LampLevel(10) > early.LampLevel(10) && late.LampLevel(0) == 1 && late.LampLevel(11) == 0);
    var still = MilestoneFrame.At(4, .35, true, false)!.Value;
    Check(still.LampLevel(0) == still.LampLevel(10));
    Check(Streak.MilestoneTier(99) == 0 && Streak.MilestoneTier(100) == 4 && Streak.MilestoneTier(101) == 0);
});

Test("simultaneous panels and hold releases report the exact hit lanes without scoring changes", () =>
{
    var round = new Round([new(0, 1), new(3, 1), new(1, 2, 3)]);
    var bank = new HitParticleBank();
    var otherPlayer = new HitParticleBank();
    double wall = 1;
    round.Judged += (judge, hold) => bank.Emit(round.LastJudgedLane, judge, hold, wall, round.LastTimingError);
    Check(round.Press(0, 1) && round.Press(3, 1));
    Check(bank.At(0, 1.03, true) is { Motif: HitMotif.Prism, Count: 22 } && bank.At(3, 1.03, true) is { Motif: HitMotif.Prism, Count: 22 });
    Check(bank.At(1, 1.03, true) is null && otherPlayer.At(0, 1.03, true) is null);
    wall = 2;
    Check(round.Press(1, 2) && bank.At(1, 2.02, true) is null);
    wall = 3;
    round.Advance(3);
    Check(bank.At(1, 3.02, true) is { Motif: HitMotif.HoldHalo } && round.Score == 1_000_000);
    bank.Clear();
    Check(bank.At(1, 3.02, true) is null);
});

Test("the visible multiplier is independent for each live player and disappears on a miss", () =>
{
    var notes = Enumerable.Range(1, 27).Select(i => new Step(0, i)).ToArray();
    var first = new Round(notes);
    var second = new Round(notes);
    for (int i = 1; i <= 25; i++)
    {
        Check(first.Press(0, i));
        if (i <= 10) Check(second.Press(0, i));
        if (i == 9) Check(MultiplierPresentation.Tag(first, true) == "");
    }
    Check(MultiplierPresentation.Tag(first, true) == "×1.5");
    Check(MultiplierPresentation.Tag(second, true) == "×1.25");
    Check(MultiplierPresentation.Tag(first, false) == "");
    first.Advance(26.2);
    Check(MultiplierPresentation.Tag(first, true) == "" && MultiplierPresentation.Tag(second, true) == "×1.25");
});

Test("Groove warning and comeback use per-player hysteresis and one cue per transition", () =>
{
    var p1 = new GrooveReaction();
    var p2 = new GrooveReaction();
    Check(p1.Update(.30, 1, true, true) == GrooveFrame.Normal);
    Check(p1.Update(.25, 2, true, true) is { Moment: GrooveMoment.Danger, Cue: GrooveMoment.Danger });
    Check(p2.Update(.65, 2, true, true) == GrooveFrame.Normal);
    Check(p1.Update(.29, 2.5, true, true) is { Moment: GrooveMoment.Danger, Cue: GrooveMoment.Normal, Opacity: < 1 });
    Check(p1.Update(.29, 2.5, true, false) is { Moment: GrooveMoment.Danger, Opacity: 1 });
    Check(p1.Update(.42, 3, true, true) is { Moment: GrooveMoment.Comeback, Cue: GrooveMoment.Comeback });
    Check(p1.Update(.44, 3.5, true, true) is { Moment: GrooveMoment.Comeback, Cue: GrooveMoment.Normal });
    Check(p1.Update(.50, 5, true, true) == GrooveFrame.Normal);
    Check(p1.Update(0, 6, false, true) == GrooveFrame.Normal);
    p1.Reset();
    Check(p1.Update(.26, 0, true, true) == GrooveFrame.Normal);
});

Test("full combo tiers use the lowest successful step judgment, including hold heads", () =>
{
    foreach (var (error, expected) in new[]
    {
        (.111, FullComboTier.Good), (.071, FullComboTier.Great),
        (.037, FullComboTier.Perfect), (.013, FullComboTier.Marvelous)
    })
    {
        var round = new Round([new Step(0, 1), new Step(1, 2, 3)]);
        Check(round.Press(0, 1) && round.Press(1, 2 + error));
        round.Advance(3);
        Check(FullComboAward.Classify(round, false) == FullComboTier.None);
        round.FinishSong();
        Check(FullComboAward.Classify(round, false) == expected);
        Check(round.FullComboBonus == 50_000 && round.Holds == 1);
    }
    var tiers = Enum.GetValues<FullComboTier>().Skip(1).ToArray();
    Check(tiers.Select(FullComboAward.Label).Distinct().Count() == tiers.Length);
    Check(tiers.Select(FullComboAward.Callout).Distinct().Count() == tiers.Length);
});
Test("full combo rejects early hold releases, partial songs, failed runs and empty charts", () =>
{
    var drop = new Round([new Step(0, 1, 2)]);
    Check(drop.Press(0, 1));
    drop.Release(0, 1.5);
    drop.FinishSong();
    Check(FullComboAward.Classify(drop, false) == FullComboTier.None);

    var cleared = new Round([new Step(0, 1)]);
    cleared.Press(0, 1);
    Check(FullComboAward.Classify(cleared, false) == FullComboTier.None);
    cleared.FinishSong();
    Check(FullComboAward.Classify(cleared, true) == FullComboTier.None);
    var empty = new Round([]);
    empty.FinishSong();
    Check(FullComboAward.Classify(empty, false) == FullComboTier.None);
});

Test("personal best pace follows judged notes, including the final ranked total", () =>
{
    Check(PersonalBestPace.Difference(800_000, 0, 0, 20) is null);
    Check(PersonalBestPace.Difference(null, 100_000, 2, 20) is null);
    Check(PersonalBestPace.Difference(800_000, 100_000, 2, 20) == 20_000);
    Check(PersonalBestPace.Difference(800_000, 132_000, 4, 20) == -28_000);
    Check(PersonalBestPace.Difference(800_000, 840_000, 20, 20) == 40_000);
    Check(PersonalBestPace.Clear(null, 840_000, true) == PersonalBestClear.First);
    Check(PersonalBestPace.Clear(800_000, 840_000, false) == PersonalBestClear.None);
    Check(PersonalBestPace.Clear(800_000, 800_000, true) == PersonalBestClear.None);
    Check(PersonalBestPace.Clear(800_000, 840_000, true) == PersonalBestClear.Improved);
});
Test("personal bests persist separately for exact charts and player initials, only on clears", () =>
{
    string path = Path.Combine(Path.GetTempPath(), $"arcade-pb-{Guid.NewGuid():N}.json");
    try
    {
        var book = new PersonalBestBook(path);
        Check(book.Profiles.SequenceEqual(new[] { "P1", "P2" }));
        book.SetProfile(0, "ABC");
        book.SaveClear("song-chart-1", "ABC", 810_000, true);
        book.SaveClear("song-chart-1", "P2", 640_000, true);
        book.SaveClear("song-chart-1", "ABC", 930_000, false);
        book.SaveClear("song-chart-1", "ABC", 700_000, true);
        book.SaveClear("song-chart-2", "ABC", 540_000, true);
        book = new PersonalBestBook(path);
        Check(book.Profiles.SequenceEqual(new[] { "ABC", "P2" }));
        Check(book.Get("song-chart-1", "abc") == 810_000);
        Check(book.Get("song-chart-1", "P2") == 640_000);
        Check(book.Get("song-chart-2", "ABC") == 540_000);
        Check(book.Get("song-chart-2", "P2") == 0);
    }
    finally { File.Delete(path); }
});
Test("extra pad buttons are isolated from arrow lanes and each player gets separate press edges", () =>
{
    int[] map = [1, 8, 0, 10];
    Check(PadShortcutMap.Valid(map));
    Check(!PadShortcutMap.Valid([1, 8, 1, 10]) && !PadShortcutMap.Valid([1, 8, 101, 10]));
    Check(PadShortcutMap.Valid([0, 0, 0, 0]));
    Check(PadShortcutMap.Read(map, [1, 8, 10, Floor.PovBase], [1, 2, 3, 4]) ==
          (PadShortcut.Back | PadShortcut.Scores));
    var p1 = new DeviceFrame("g:0", DeviceKind.UsbGamepad, Floor.Left, Extra: PadShortcut.Scores);
    var p2 = new DeviceFrame("g:1", DeviceKind.UsbGamepad, Floor.Right, Extra: PadShortcut.Mods);
    var swapped = DuoRouting.Pick([p1, p2], DuoInputMode.UsbGamepads, null, null, true);
    Check(swapped.Read(1, [p1, p2])!.Buttons == PadShortcut.Mods &&
          swapped.Read(2, [p1, p2])!.Buttons == PadShortcut.Scores);
    Check(new DeviceFrame("x:0", DeviceKind.XInput, 0, Start: true, Back: true).Buttons ==
          (PadShortcut.Start | PadShortcut.Back));
    PadShortcut first = PadShortcut.None, second = PadShortcut.None;
    Check(PadShortcutMap.Edges(p1.Buttons, ref first) == PadShortcut.Scores);
    Check(PadShortcutMap.Edges(p1.Buttons, ref first) == PadShortcut.None);
    Check(PadShortcutMap.Edges(p2.Buttons, ref second) == PadShortcut.Mods);
    Check(PadShortcutMap.Edges(PadShortcut.None, ref first) == PadShortcut.None);
    Check(PadShortcutMap.Edges(p1.Buttons, ref first) == PadShortcut.Scores);
});

Test("hold arrows stay attached to the true tail as viewport clips and reverse mirroring never changes timing", () =>
{
    var pattern = HoldArrowPattern.Create(95, 550, 92);
    var clipped = HoldTrailSlice.Clip(95, 550, 400)!.Value;
    var bigger = HoldTrailSlice.Clip(95, 550, 500)!.Value;
    Check(pattern.Size > 60 && pattern.Stride < pattern.Size);
    double first = pattern.FirstVisible(clipped);
    Check(first > 0 && first > pattern.FirstVisible(bigger));
    Check(pattern.Center(first) - pattern.Size / 2 <= clipped.Bottom);
    Check(pattern.Center(first - 1) - pattern.Size / 2 >= clipped.Bottom);
    Near(HoldArrowPattern.Present(pattern.Center(first), 400, true) + pattern.Center(first), 400);
    var shortHold = HoldArrowPattern.Create(31, 36, 92);
    Near(shortHold.Size, 5);
    Near(shortHold.Center(0), 33.5);
    Check(shortHold.FirstVisible(HoldTrailSlice.Clip(31, 36, 400)!.Value) == 0);
});

Test("arcade HUD puts combo after judgment and score below the lane field at all cabinet sizes", () =>
{
    foreach (double height in new[] { 290d, 420d, 670d, 1000d })
    {
        var viewport = new StageViewport(1024, height);
        foreach (bool reverse in new[] { false, true })
        {
            var field = viewport.Lanes with { Reverse = reverse };
            var places = PlayfieldReadouts.At(field);
            Check(places.Combo - places.Judgment >= 52 && places.Timing - places.Combo >= 64 &&
                  places.Timing < places.Milestone && places.Milestone + PlayfieldReadouts.MilestoneHeight <= field.Height);
        }
        Near(viewport.ScoreTop, StageViewport.MarginY + viewport.BoardHeight);
        Check(viewport.ScoreTop + StageViewport.ScoreRailHeight <= height);
    }
});

Test("cabinet block lettering covers arcade captions with distinct, fixed-width score digits", () =>
{
    var glyphs = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ!/-+. ";
    Check(glyphs.All(c => CabinetGlyphs.RowsFor(c).Length == CabinetGlyphs.Rows * 2));
    Check("0123456789".Select(CabinetGlyphs.RowsFor).Distinct().Count() == 10);
    Check(CabinetGlyphs.Width("00010000") == CabinetGlyphs.Width("11111111"));
    Check(CabinetGlyphs.Width("MARVELOUS") > CabinetGlyphs.Width("GOOD"));
    Check(CabinetGlyphs.RowsFor(' ') == new string('0', CabinetGlyphs.Rows * 2));
    foreach (char c in glyphs.Where(c => c != ' '))
        Check(CabinetGlyphs.RowsFor(c).Any(d => d != '0'));
});

Console.WriteLine($"{passed} rhythm-game and arcade tests passed.");
