namespace PacDancegameDemo;

internal sealed record PlayerOptions(double? Speed = null, bool Reverse = false, int Background = 0)
{
    public static readonly double?[] Speeds = [null, .5, .75, 1, 1.25, 1.5, 1.75, 2, 2.5, 3];
    public static readonly string[] Backdrops = ["CABINET", "DIM", "DARK", "BLACK"];
    public const int Rows = 3;

    public PlayerOptions Normalize() => new(Speeds.Contains(Speed) ? Speed : null, Reverse,
        Math.Clamp(Background, 0, Backdrops.Length - 1));

    public double Approach(double baseSeconds, double cabinet) =>
        baseSeconds / (Speed ?? (double.IsFinite(cabinet) ? Math.Clamp(cabinet, .5, 3) : 1));

    public byte BackgroundAlpha => Background switch { 1 => 86, 2 => 168, 3 => 255, _ => 0 };

    public PlayerOptions Adjust(int row, int move) => row switch
    {
        0 => this with { Speed = Speeds[Wrap(Array.IndexOf(Speeds, Speed) + move, Speeds.Length)] },
        1 => this with { Reverse = !Reverse },
        2 => this with { Background = Wrap(Background + move, Backdrops.Length) },
        _ => this
    };

    public static int Wrap(int index, int count) => (index % count + count) % count;
}
