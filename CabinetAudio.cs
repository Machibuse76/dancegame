using System.IO;
using System.Text;

namespace PacDancegameDemo;

internal enum CabinetCue
{
    Wheel, Join, Starting, Finale, Drumroll, Clear, Fail, Extra,
    Danger, Comeback, FullCombo, GreatFullCombo, PerfectFullCombo, MarvelousFullCombo, NewRecord, StreakRise, ComboFever
}

internal static class CabinetAudio
{
    private const int Rate = 22050;

    public static byte[] Wave(CabinetCue cue)
    {
        (double At, double Length, double Pitch, double Strength)[] notes = cue switch
        {
            CabinetCue.Wheel => [(0, .054, 780, .55), (.009, .031, 1760, .19)],
            CabinetCue.Join => [(0, .13, 392, .48), (.084, .14, 523.25, .54), (.17, .23, 784, .58)],
            CabinetCue.Starting => [(0, .16, 261.63, .52), (.135, .15, 329.63, .54),
                (.27, .17, 392, .56), (.41, .29, 523.25, .62)],
            CabinetCue.Finale => [(0, .22, 196, .57), (.16, .23, 293.66, .59), (.32, .22, 392, .59),
                (.47, .4, 587.33, .62), (.47, .38, 293.66, .23)],
            CabinetCue.Drumroll => Enumerable.Range(0, 8).Select(i =>
                (i * .089, .086, 0d, .18 + i * .053)).ToArray(),
            CabinetCue.Clear => [(0, .18, 523.25, .55), (.09, .2, 659.25, .54),
                (.18, .33, 783.99, .55), (.18, .28, 392, .22)],
            CabinetCue.StreakRise => [(0, .12, 784, .40), (.066, .14, 1046.50, .39), (.14, .19, 1318.51, .32)],
            CabinetCue.ComboFever => [(0, .10, 523.25, .40), (.06, .11, 659.25, .42), (.12, .12, 783.99, .41),
                (.19, .12, 1046.50, .44), (.27, .29, 1567.98, .36), (.27, .26, 1046.50, .24), (.27, .24, 523.25, .27)],
            CabinetCue.Danger => [(0, .14, 196, .37), (.19, .17, 174.61, .4)],
            CabinetCue.Comeback => [(0, .12, 329.63, .46), (.09, .16, 493.88, .45), (.18, .25, 659.25, .46)],
            CabinetCue.FullCombo => [(0, .14, 440, .51), (.12, .16, 554.37, .53), (.24, .26, 659.25, .55)],
            CabinetCue.GreatFullCombo => [(0, .14, 392, .47), (.10, .14, 523.25, .49), (.20, .14, 659.25, .51),
                (.30, .28, 783.99, .55)],
            CabinetCue.PerfectFullCombo => [(0, .16, 523.25, .50), (.10, .16, 659.25, .53), (.20, .20, 783.99, .55),
                (.33, .29, 1046.50, .55), (.33, .28, 523.25, .27)],
            CabinetCue.MarvelousFullCombo => [(0, .13, 587.33, .48), (.08, .13, 739.99, .52), (.16, .13, 880, .52),
                (.24, .13, 1174.66, .55), (.34, .15, 1479.98, .45), (.44, .38, 1760, .44), (.44, .36, 587.33, .34)],
            CabinetCue.NewRecord => [(0, .15, 523.25, .54), (.09, .15, 523.25, .56), (.19, .19, 698.46, .56),
                (.30, .18, 880, .55), (.42, .31, 1046.50, .56), (.42, .26, 349.23, .27)],
            CabinetCue.Fail => [(0, .19, 311.13, .48), (.12, .22, 233.08, .5), (.26, .26, 155.56, .5)],
            _ => [(0, .17, 440, .54), (.12, .19, 554.37, .54), (.24, .19, 659.25, .54),
                (.36, .36, 880, .56), (.36, .31, 440, .26)]
        };
        int count = (int)Math.Ceiling((notes.Max(n => n.At + n.Length) + .015) * Rate);
        using var wave = new MemoryStream(44 + 2 * count);
        using var bytes = new BinaryWriter(wave, Encoding.ASCII, leaveOpen: true);
        bytes.Write("RIFF"u8); bytes.Write(36 + 2 * count); bytes.Write("WAVEfmt "u8);
        bytes.Write(16); bytes.Write((short)1); bytes.Write((short)1); bytes.Write(Rate);
        bytes.Write(Rate * 2); bytes.Write((short)2); bytes.Write((short)16);
        bytes.Write("data"u8); bytes.Write(2 * count);
        var random = new Random(72);
        double lastNoise = 0;
        for (int i = 0; i < count; i++)
        {
            double now = i / (double)Rate, sample = 0;
            double noise = random.NextDouble() * 2 - 1;
            foreach (var note in notes)
            {
                double t = now - note.At;
                if (t < 0 || t >= note.Length) continue;
                double envelope = Math.Min(1, t / .006) * Math.Pow(1 - t / note.Length, 1.7);
                double phase = Math.Tau * note.Pitch * t;
                double voice = note.Pitch == 0 ? .45 * (noise - lastNoise) + .28 * Math.Sin(Math.Tau * 153 * t)
                    : .73 * Math.Sin(phase) + .18 * Math.Sin(phase * 2) + .09 * Math.Sin(phase * 3);
                sample += voice * envelope * note.Strength;
            }
            lastNoise = noise;
            bytes.Write((short)(Math.Clamp(sample * .82, -.95, .95) * short.MaxValue));
        }
        return wave.ToArray();
    }
}
