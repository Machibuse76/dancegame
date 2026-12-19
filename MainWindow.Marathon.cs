using System.Windows;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private const int OptionEndMarathon = 28;
    private const string MarathonControls = "HOLD → START NEXT SONG  /  HOLD ↑ MODS  /  HOLD ↓ SCORES  /  HOLD ← OPTIONS";
    private readonly Random marathonRandom = new();
    private CabinetRunMode playMode = CabinetRunMode.Marathon;
    private MarathonSession? marathon;
    private bool marathonChampion, marathonFailed;
    private double marathonAdvanceAt = -1;
    private int marathonAdvanceShown = -1;

    private string CurrentMenuControls => MarathonWheelLocked ? MarathonControls : MenuControls;
    private bool arcadeOn => playMode == CabinetRunMode.ArcadeSet;
    private bool MarathonWheelLocked => marathon is { RunOver: false } && !inStage;
    private string MarathonStageTitle => marathon is not { } run ? "" :
        run.MaxDifficulty ? $"MAX ROUND {run.Cleared + 1:00}" : $"MARATHON STAGE {run.Cleared + 1:00}";

    private void CycleRunMode(int direction)
    {
        playMode = (CabinetRunMode)SongWheelRules.Wrap((int)playMode + direction, 3);
        arcade = null;
        EndMarathon(resetDifficulty: true);
        UpdateArcadeMenu();
    }

    private string RunModeLabel => playMode switch
    {
        CabinetRunMode.ArcadeSet => "3-SONG ARCADE SET",
        CabinetRunMode.SingleSong => "SINGLE SONG",
        _ => "MARATHON"
    };

    private void BeginMarathon()
    {
        marathonChampion = marathonFailed = false;
        if (marathon is not null || playMode != CabinetRunMode.Marathon || firstStepShelf || librarySongs.Count == 0) return;
        int basic = SongWheelRules.DefaultChartIndex(charts);
        marathon = duo ? new(librarySongs.Count, player1Index - basic, player2Index - basic)
            : new(librarySongs.Count, player1Index - basic);
    }

    private void ApplyMarathonChart()
    {
        if (!MarathonWheelLocked || marathon is not { } run) return;
        int basic = SongWheelRules.DefaultChartIndex(charts);
        player1Index = run.ChartIndex(basic, charts.Count, 0);
        player2Index = run.Players == 2 ? run.ChartIndex(basic, charts.Count, 1) : player1Index;
    }

    private string RecordMarathon(ArcadePlayerResult first, ArcadePlayerResult? second)
    {
        if (marathon is not { } run) return "";
        bool cleared = run.Record(songIndex, first, second);
        marathonChampion = cleared && run.LapComplete;
        marathonFailed = !cleared;

        string score = MarathonTotal(run);
        if (marathonChampion)
            return $"\nGRAND CHAMPION SCORE   /   {score}\nALL {run.Count} SONGS CLEARED   /   NEXT: MAX DIFFICULTY";
        if (marathonFailed)
            return $"\nMARATHON OVER   /   {run.Cleared}/{run.Count} CLEARED   /   {score}";
        return $"\nLAP {run.Lap}   /   {run.Cleared}/{run.Count} CLEARED   /   {score}";
    }

    private static string MarathonTotal(MarathonSession run) => run.Players == 1 ? $"TOTAL {run.Total(0):N0}"
        : $"P1 {run.Total(0):N0} ({run.Clears(0)} CLEARS)   ·   P2 {run.Total(1):N0} ({run.Clears(1)} CLEARS)";

    private void EndMarathon(bool resetDifficulty)
    {
        bool wasRunning = marathon is not null;
        marathon = null;
        marathonChampion = marathonFailed = false;
        if (!wasRunning || !resetDifficulty) return;
        player2Index = player1Index = SongWheelRules.DefaultChartIndex(charts);
        RefreshTrackDetails();
    }

    private void TickMarathonResults()
    {
        if (marathon is null || !Results.IsVisible || marathonFailed || revealStarted >= 0 ||
            !IsActive || ScoreOverlay.IsVisible || qualifyingScores.Count != 0)
        {
            marathonAdvanceAt = -1;
            marathonAdvanceShown = -1;
            if (ResultTimerBadge.Visibility == Visibility.Visible) ResultTimerBadge.Visibility = Visibility.Collapsed;
            return;
        }

        double now = interfaceClock.Elapsed.TotalSeconds;
        if (marathonAdvanceAt < 0) marathonAdvanceAt = now + (marathonChampion ? 12 : 8);
        int seconds = (int)Math.Ceiling(Math.Max(0, marathonAdvanceAt - now));
        if (seconds != marathonAdvanceShown)
        {
            marathonAdvanceShown = seconds;
            ResultTimerValue.Text = seconds.ToString("00");
            ResultTimerBadge.Visibility = Visibility.Visible;
            ResultsContinue.Content = marathonChampion ? "MAX ROUND  ›" : "RANDOM NEXT  ›";
        }
        if (seconds == 0 && (UiMask | SecondMask) == 0) AdvanceFromResults();
    }

    private bool AdvanceMarathon()
    {
        if (marathon is not { } run) return false;
        if (marathonFailed || run.RunOver)
        {
            EndMarathon(resetDifficulty: true);
            return false;
        }

        bool champion = run.StartNextLap();
        marathonChampion = marathonFailed = false;
        ToMenu(keepSet: true);
        QueueMarathonSong(champion ? "GRAND CHAMPION!  /  MAX-DIFFICULTY LAP" : "RANDOM NEXT SONG");
        return true;
    }

    private void QueueMarathonSong(string message, bool skipped = false)
    {
        if (marathon is not { } run) return;
        string? achievedWhileSkipping = null;
        while (true)
        {
            // If the final outstanding entry is unavailable, the completed playable
            // songs still count. Keep the score visible while the next lap queues.
            if (run.LapComplete)
            {
                achievedWhileSkipping = $"GRAND CHAMPION   /   {MarathonTotal(run)}";
                run.StartNextLap();
            }
            if (run.Next(marathonRandom) is not int next) break;

            songIndex = next;
            wheelDirection = 1;
            SelectTrack();
            if (SelectedChart is not null)
            {
                UpdateArcadeMenu();
                MenuHint.Text = achievedWhileSkipping ?? (skipped ? "UNPLAYABLE SONG SKIPPED  /  RANDOM NEXT SONG" : message);
                ResetPadMenus();
                ResetSongSelection(armed: true);
                return;
            }
            run.ExcludeUnavailable(next);
            skipped = true;
        }

        EndMarathon(resetDifficulty: true);
        UpdateArcadeMenu();
        ResetSongSelection();
        MenuHint.Text = "No playable songs remain in this marathon.";
    }

    private bool SkipMarathonProblem()
    {
        if (!inStage || marathon is not { } run || !run.ExcludeUnavailable(songIndex)) return false;
        ToMenu(keepSet: true);
        QueueMarathonSong("RANDOM NEXT SONG", skipped: true);
        return true;
    }

    private string WheelMarathonStatus(MarathonSession run) =>
        $"LAP {run.Lap}  /  {run.Cleared}/{run.Count} CLEARED  /  {(run.MaxDifficulty ? "MAX DIFFICULTY" : "RANDOM NEXT")}";
}
