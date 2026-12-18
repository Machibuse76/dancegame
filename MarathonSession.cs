namespace PacDancegameDemo;

internal enum CabinetRunMode { Marathon, ArcadeSet, SingleSong }

/// <summary>A shuffled, no-repeat lap through the playable song shelf. Only clears advance the run.</summary>
internal sealed class MarathonSession
{
    private readonly HashSet<int> eligible;
    private readonly HashSet<int> cleared = new();
    private readonly long[] totals;
    private readonly int[] playerClears;
    private readonly int[] startingBoosts;
    private int? lastSong;

    public MarathonSession(int songCount, params int[] startingBoosts)
    {
        if (songCount < 1) throw new ArgumentOutOfRangeException(nameof(songCount));
        if (startingBoosts.Length is < 1 or > 2) throw new ArgumentException("A run needs one or two players.", nameof(startingBoosts));
        eligible = Enumerable.Range(0, songCount).ToHashSet();
        this.startingBoosts = startingBoosts.Select(i => Math.Max(0, i)).ToArray();
        totals = new long[startingBoosts.Length];
        playerClears = new int[startingBoosts.Length];
    }

    public int Players => totals.Length;
    public int Lap { get; private set; } = 1;
    public bool MaxDifficulty => Lap > 1;
    public int Cleared => cleared.Count;
    public int Count => eligible.Count;
    public bool LapComplete => Count > 0 && Cleared == Count;
    public bool RunOver { get; private set; }
    public long Total(int player) => totals[player];
    public int Clears(int player) => playerClears[player];

    public int ChartIndex(int basic, int chartCount, int player)
    {
        if (chartCount <= 0) return -1;
        if (MaxDifficulty) return chartCount - 1;
        int growth = Count == 0 ? 0 : (int)Math.Min(2, 3L * Cleared / Count);
        return (int)Math.Clamp((long)basic + growth + startingBoosts[player], 0, chartCount - 1);
    }

    public bool Record(int song, ArcadePlayerResult first, ArcadePlayerResult? second = null)
    {
        if (RunOver || LapComplete || !eligible.Contains(song) || cleared.Contains(song) || (Players == 2) != (second is not null))
            return false;
        lastSong = song;
        if (!first.Cleared && second?.Cleared != true)
        {
            RunOver = true;
            return false;
        }

        cleared.Add(song);
        Add(first, 0);
        if (second is not null) Add(second, 1);
        return true;

        void Add(ArcadePlayerResult result, int player)
        {
            if (!result.Cleared) return;
            totals[player] += Math.Max(0, result.Score);
            playerClears[player]++;
        }
    }

    public bool ExcludeUnavailable(int song) => !cleared.Contains(song) && eligible.Remove(song);

    public int? Next(Random random)
    {
        if (RunOver || LapComplete) return null;
        var choices = eligible.Where(song => !cleared.Contains(song)).Order().ToArray();
        if (choices.Length == 0) return null;
        if (choices.Length > 1 && lastSong is int previous)
            choices = choices.Where(song => song != previous).ToArray();
        return choices[random.Next(choices.Length)];
    }

    public bool StartNextLap()
    {
        if (!LapComplete || RunOver) return false;
        if (Lap < int.MaxValue) Lap++;
        cleared.Clear();
        Array.Clear(totals);
        Array.Clear(playerClears);
        return true;
    }
}
