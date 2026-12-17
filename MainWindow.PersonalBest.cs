using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private sealed record Chase(string Chart, string Profile, int? Target);
    private readonly PersonalBestBook personalBest = new();
    private readonly Chase?[] personalChase = new Chase?[2];
    private readonly bool[] improvedBest = new bool[2];
    private readonly (int? Target, int? Delta)[] lastPace = new (int?, int?)[2];

    private void SetCabinetInitials(int player, string value)
    {
        initials[player] = ScoreStore.NormalizeInitials(value);
        personalBest.SetProfile(player, initials[player]);
    }

    private void BeginPersonalBestChase()
    {
        personalChase[0] = TargetFor(0, player1Index, chartKey1);
        personalChase[1] = duoRound && secondRound is not null ? TargetFor(1, player2Index, chartKey2) : null;
    }

    private Chase? TargetFor(int player, int chartIndex, string? playableKey)
    {
        if (selectedSong is null || playableKey is null || ChartAt(chartIndex) is not { } chart) return null;
        string profile = ScoreStore.NormalizeInitials(initials[player]);
        // Use the exact resolved chart for new data. The legacy practice board
        // mixes tempos/offsets, so its rows cannot be used as a pace target.
        int best = personalBest.Get(playableKey, profile);
        if (!practice)
        {
            string board = BoardFor(chart);
            if (board == playableKey)
                best = Math.Max(best, leaderboard.Rows(board).Where(row => row.Initials == profile)
                    .Select(row => row.Score).DefaultIfEmpty().Max());
        }
        return new Chase(playableKey, profile, best > 0 ? best : null);
    }

    private void UpdatePersonalBestPace()
    {
        bool show = inStage && started && !confirmingExit && !settlingResults;
        Paint(P1PaceBadge, P1PaceText, show ? round : null, personalChase[0], 0);
        Paint(P2PaceBadge, P2PaceText, show && duoRound ? secondRound : null, personalChase[1], 1);

        void Paint(Border badge, TextBlock text, Round? run, Chase? chase, int player)
        {
            if (run is not { Failed: false } || chase?.Target is not > 0)
            {
                if (badge.Visibility != Visibility.Collapsed) badge.Visibility = Visibility.Collapsed;
                return;
            }
            int? delta = PersonalBestPace.Difference(chase.Target, run.Score, run.Counts.Sum(), run.Steps.Count);
            if (badge.Visibility == Visibility.Visible && lastPace[player] == (chase.Target, delta)) return;
            lastPace[player] = (chase.Target, delta);
            int side = player + 1;
            string caption = delta switch
            {
                > 0 => $"P{side}  PB  +{delta:N0}",
                < 0 => $"P{side}  PB  −{-(long)delta.Value:N0}",
                0 => $"P{side}  ON PB PACE",
                _ => $"P{side}  PB  {chase.Target:N0}"
            };
            if (text.Text != caption) text.Text = caption;
            text.Foreground = delta > 0 ? Brushes.PaleGreen : delta < 0 ? Brushes.LightPink : Brushes.Lavender;
            badge.Visibility = Visibility.Visible;
        }
    }

    private void RecordPersonalBest(ArcadePlayerResult first, ArcadePlayerResult? second)
    {
        P1RecordStamp.Visibility = P2RecordStamp.Visibility = Visibility.Collapsed;
        Finish(0, first);
        Finish(1, second);

        void Finish(int player, ArcadePlayerResult? result)
        {
            improvedBest[player] = false;
            if (result is null || personalChase[player] is not { } chase) return;
            var earned = PersonalBestPace.Clear(chase.Target, result.Score, result.Cleared);
            improvedBest[player] = earned == PersonalBestClear.Improved;
            personalBest.SaveClear(chase.Chart, chase.Profile, result.Score, result.Cleared);
        }
    }

    private void RevealPersonalBest()
    {
        P1RecordStamp.Visibility = improvedBest[0] ? Visibility.Visible : Visibility.Collapsed;
        P2RecordStamp.Visibility = improvedBest[1] ? Visibility.Visible : Visibility.Collapsed;
        if (improvedBest[0] || improvedBest[1]) PlayRunCallout("new-record");
    }
}
