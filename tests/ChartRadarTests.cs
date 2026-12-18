using PacDancegameDemo;

internal static class ChartRadarTests
{
    public static void Run()
    {
        ChartRadar profile = ChartRadar.Measure([
            new(1, 3), new(0, 0), new(1, 0), new(2, .000001), new(3, .25, 1.25), new(2, .5),
            new(1, .75), new(0, 1), new(1, 1.25), new(0, 1.5), new(1, 1.75), new(0, 2),
            new(0, -1), new(1, double.NaN)
        ]);
        Check(profile == new ChartRadar(10, 12, 1, 1, 4, 2), "Profile counts chart rows, not individual panels, for speed and stamina.");
        Check(ChartRadar.Measure([]) == default, "Empty profile is zeroed.");
        var slow = ChartRadar.ForPractice(0, 120, 0);
        var expert = ChartRadar.ForPractice(2, 120, 0);
        Check(slow.Jumps == 0 && slow.Holds == 0, "Basic practice has no jumps or holds.");
        Check(expert.Rows > slow.Rows && expert.Jumps > 0 && expert.Holds > 0 && expert.Speed > slow.Speed && expert.Stamina > slow.Stamina,
            "Generated radar differentiates practice difficulties.");
        Check(ChartRadar.ForPractice(2, 120, 60).Rows > 0, "A late configured first beat still gets a representative sample.");
    }

    public static void GrooveAxes()
    {
        var chart = new Chart("Fixture", 7, 120, [
            new(0, 0), new(1, 0), new(2, .25, 1), new(3, .5), new(0, 1)
        ]);
        var radar = ChartRadar.GrooveForChart(chart);
        Check(radar.Clockwise().SequenceEqual(new[] { 1.5 / 7, .5, .8, 1, 2d / 9 }),
            "Each labeled axis uses independent chart data; two simultaneous panels only count as one row.");
        Check(ChartRadar.GrooveForChart(chart with { Steps = [] }) == default, "Empty charts have no radar fill.");
        Check(ChartRadar.GrooveForChart(chart with
        {
            Steps = [new(0, .2), new(0, .7), new(1, 1.2)], BeatMap = new(120, .2)
        }).Chaos == 0, "Chaos uses the chart's beat origin, not absolute audio seconds.");
        var slow = ChartRadar.GrooveForPractice(0, 120, .18);
        var fast = ChartRadar.GrooveForPractice(2, 120, .18);
        Check(slow.Chaos == 0 && slow.Air == 0 && slow.Freeze == 0, "Simple practice stays on beat without jumps or holds.");
        Check(fast.Stream > slow.Stream && fast.Voltage > slow.Voltage && fast.Chaos > 0 && fast.Air > 0 && fast.Freeze > 0,
            "Expert practice differs on every axis.");
        Check(fast.Clockwise().All(value => value is >= 0 and <= 1), "Radar never draws outside the dial.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
