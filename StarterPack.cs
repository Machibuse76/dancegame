using System.IO;
using System.Text;

namespace PacDancegameDemo;

internal sealed record StarterTrack(string Name, string Slug, Chart Chart, double Duration);

internal static class StarterPack
{
    public static IReadOnlyList<StarterTrack> Tracks { get; } = Array.AsReadOnly(new[]
    {
        Author("Bubble Boulevard", "bubble-boulevard-v1", 96, 1,
            "L . R . | D . U . | L . R . | D . . . | L . D . | U~ . . . | R . L . | D . . . | U . D . | L . R . | D~ . . . | U . R ."),
        Author("Skate Parade", "skate-parade-v1", 108, 2,
            "L . R . | D . U . | L . D . | R . U . | D . L . | U . R . | L . D . | U . R . | L . R . | D . U . | LR . . . | D . U . | DU . . .")
    });

    // 4/4, four authored quarter-note tokens per bar after a one-bar count-in.
    // A trailing ~ is a two-beat hold; two letters mark a simultaneous jump.
    private static StarterTrack Author(string name, string slug, int bpm, int meter, string chart)
    {
        double beat = 60d / bpm;
        var steps = new List<Step>();
        int i = 4;
        foreach (string token in chart.Replace("|", "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token != ".")
                foreach (char lane in token.TrimEnd('~'))
                    steps.Add(new("LDUR".IndexOf(lane), i * beat, token.EndsWith('~') ? (i + 2) * beat : null));
            i++;
        }
        return new(name, slug, new Chart("Beginner", meter, bpm,
            steps.OrderBy(n => n.Time).ThenBy(n => n.Lane).ToArray()) { BeatMap = new(bpm) }, i * beat);
    }

    public static byte[] Wave(StarterTrack track)
    {
        const int rate = 22050;
        int frames = (int)Math.Ceiling(track.Duration * rate);
        bool skate = track.Chart.Bpm == 108;
        double beat = 60d / track.Chart.Bpm;
        int[] bass = skate ? [36, 43, 41, 46] : [45, 41, 48, 43];
        int[] melody = skate ? [72, -1, 75, 79, -1, 77, 75, -1, 70, 72, -1, 77, 75, -1, 70, -1]
            : [69, -1, 72, 76, 74, -1, 72, -1, 67, 72, -1, 74, 76, -1, 79, -1];
        static double Hz(int midi) => 440 * Math.Pow(2, (midi - 69) / 12d);
        double[] pitches = melody.Select(Hz).ToArray(), roots = bass.Select(Hz).ToArray();
        using var stream = new MemoryStream(44 + 2 * frames);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write("RIFF"u8); writer.Write(36 + 2 * frames); writer.Write("WAVEfmt "u8);
        writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(rate);
        writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(2 * frames);
        uint random = 0x12345678;
        for (int i = 0; i < frames; i++)
        {
            double time = i / (double)rate;
            int pulse = (int)Math.Floor(time / beat + 1e-9), eighth = (int)Math.Floor(2 * time / beat + 1e-9);
            double t = Math.Max(0, time - pulse * beat), off = Math.Max(0, time - eighth * beat / 2);
            random ^= random << 13; random ^= random >> 17; random ^= random << 5;
            double noise = 2 * (random / (double)uint.MaxValue) - 1;
            double attack = Math.Min(1, t * 180);
            double kick = .52 * attack * Math.Sin(Math.Tau * (48 * t + 1.35 * (1 - Math.Exp(-t * 43)))) * Math.Exp(-t * 16);
            double mix = kick * (skate && pulse % 2 != 0 ? .69 : 1);
            mix += pulse % 2 == 1 ? .18 * noise * attack * Math.Exp(-t * 34) : 0;
            mix += .059 * noise * Math.Min(1, off * 280) * Math.Exp(-off * 53);
            if (pulse >= 4)
            {
                double root = roots[(pulse / 4 - 1) % roots.Length];
                if (skate && pulse % 4 == 3) root *= 2;
                double bp = Math.Tau * root * t;
                mix += .20 * (Math.Sin(bp) + (skate ? .35 : .11) * Math.Sin(2 * bp)) * attack * Math.Exp(-t * (skate ? 7 : 4));
                int note = Math.Max(0, eighth - 8) % melody.Length;
                if (melody[note] >= 0)
                {
                    double lp = Math.Tau * pitches[note] * off;
                    mix += .16 * (Math.Sin(lp) + (skate ? .46 : .13) * Math.Sin(lp * (skate ? 3 : 2))) *
                        Math.Min(1, off * 145) * Math.Exp(-off * (skate ? 14 : 8));
                }
            }
            mix *= Math.Clamp((track.Duration - time) / .32, 0, 1);
            writer.Write((short)Math.Round(Math.Clamp(mix, -.98, .98) * short.MaxValue));
        }
        return stream.ToArray();
    }
}
