namespace PacDancegameDemo;

/// <summary>Original authored charts for the included 34-second, 120 BPM Neon Circuit.</summary>
internal static class Showcase
{
    // One row per musical measure, eight eighth-note slots. L/D/U/R are the
    // four panels, e.g. LR is a jump, D4 is a two-beat hold, and . is a rest.
    // The audio's opening measure is a count-in. The 16 charted measures form
    // four phrases against the recurring bass progression and eighth-note lead.
    public static IReadOnlyList<Chart> Charts { get; } = Array.AsReadOnly(new[]
    {
        Read("Basic", 3, """
            L . . . R . . .
            D . . . U . . .
            L . . . D . . .
            U . . . R . . .

            L . . . R . . .
            U . . . D . . .
            L . D . . . R .
            U . . . . . . .

            R . . . L . . .
            D . . . U . . .
            L . . . R . . .
            D . . . . . . .

            L . D . U . R .
            R . U . D . L .
            D . . . U . . .
            L . . . R . . .
            """),
        Read("Difficult", 6, """
            L . D . U . R .
            R . U . D . L .
            L . D . U . D .
            R . . . LR . . .

            D4 . L . . . U .
            R . U . D . L .
            L . D U R . U .
            D . . . DU . . .

            U4 . R . . . D .
            L . D . U . R .
            R . U D L . D .
            U . . . LR . . .

            L . D U R . U D
            R . U D L . D U
            D . . . U . . .
            LR . . . LR . . .
            """),
        Read("Expert", 9, """
            L . D U R . U D
            R . U D L . D U
            L D U R U . D L
            DU . L R DU . . .

            D4 . L R . U L R
            R U D L D . U R
            L D U R L D U R
            LR . D U DU . . .

            U4 . L D . R D L
            R U D L R U D L
            L . D U R . U D
            LR . U D DU . . .

            L D U R U D L D
            R U D L D U R U
            LR . DU . L D U R
            LR . . . DU . . .
            """)
    });

    private static Chart Read(string name, int meter, string notation)
    {
        const double firstBeat = 2, subdivision = .25;
        int slot = 0;
        var steps = new List<Step>();
        var heldThrough = new[] { -1, -1, -1, -1 };
        foreach (var line in notation.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var measure = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (measure.Length != 8)
                throw new InvalidOperationException($"Invalid showcase measure in {name}.");
            foreach (var token in measure)
            {
                if (token != ".")
                {
                    int last = token.Length - 1;
                    int length = char.IsAsciiDigit(token[last]) ? token[last] - '0' : 0;
                    var panels = length == 0 ? token : token[..last];
                    if (panels.Distinct().Count() != panels.Length || (length != 0 && panels.Length != 1))
                        throw new InvalidOperationException($"Invalid showcase token {token}.");
                    foreach (char panel in panels)
                    {
                        int lane = "LDUR".IndexOf(panel);
                        if (lane < 0 || slot <= heldThrough[lane] || slot + length >= 128)
                            throw new InvalidOperationException($"Invalid showcase step in {name}, slot {slot} ({token}).");
                        heldThrough[lane] = slot + length;
                        steps.Add(new Step(lane, firstBeat + slot * subdivision,
                            length > 0 ? firstBeat + (slot + length) * subdivision : null));
                    }
                }
                slot++;
            }
        }
        if (slot != 128)
            throw new InvalidOperationException($"Unexpected showcase duration in {name}.");
        return new Chart(name, meter, 120, steps.AsReadOnly());
    }
}
