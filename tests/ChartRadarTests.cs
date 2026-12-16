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

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
