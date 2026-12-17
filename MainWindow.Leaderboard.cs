using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private sealed record ResultEntry(int Player, int ChartIndex, string Board, string? LegacyKey, ArcadePlayerResult Result);
    private readonly SongLeaderboard leaderboard = new();
    private readonly Queue<ResultEntry> qualifyingScores = new();
    private ResultEntry? scoreEntry;
    private ScoreInitialEntry? scoreLetters;
    private int boardChart;
    private string boardMessage = "";

    private string BoardFor(Chart chart) => SongLeaderboard.Key(selectedSong!.FilePath, chart);

    private void QueueLeaderboard(ArcadePlayerResult first, ArcadePlayerResult? second)
    {
        qualifyingScores.Clear();
        if (selectedSong is null) return;
        var eligible = new List<ResultEntry>();
        Put(0, player1Index, chartKey1, first);
        if (second is not null) Put(1, player2Index, chartKey2, second);
        var players = eligible.GroupBy(x => x.Board)
            .SelectMany(group => leaderboard.Qualifying(group.Key, group.Select(x => (x.Player, x.Result.Score)).ToArray()))
            .ToHashSet();
        foreach (var entry in eligible.OrderBy(e => e.Player))
        {
            if (players.Contains(entry.Player)) qualifyingScores.Enqueue(entry);
            else if (entry.LegacyKey is { } key) records.Submit(key, selectedSong.Name, entry.Result, initials[entry.Player]);
        }

        void Put(int player, int index, string? legacy, ArcadePlayerResult result)
        {
            if (ChartAt(index) is not { } chart) return;
            string key = BoardFor(chart);
            leaderboard.ImportBest(key, legacy is null ? null : records.Get(legacy));
            if (result.Cleared && result.Score > 0)
                eligible.Add(new(player, index, key, legacy, result));
            else if (legacy is not null)
                records.Submit(legacy, selectedSong.Name, result, initials[player]);
        }
    }

    private void StartHighScorePrompts()
    {
        if (qualifyingScores.Count == 0) return;
        boardMessage = "";
        ScoreOverlay.Visibility = Visibility.Visible;
        NextInitialEntry();
    }

    private void NextInitialEntry()
    {
        if (qualifyingScores.TryDequeue(out var next))
        {
            scoreEntry = next;
            scoreLetters = new ScoreInitialEntry(initials[next.Player]);
            boardChart = next.ChartIndex;
        }
        else
        {
            scoreEntry = null;
            scoreLetters = null;
        }
        ResetScoreControls();
        RefreshScoreScreen();
    }

    private void OpenSongScores(int player = 1)
    {
        // A deliberate step just after failure should not vanish behind the grade animation.
        if (Results.IsVisible && ResultRevealPending)
        {
            if (pendingResultScoresPlayer == 0) pendingResultScoresPlayer = player;
            return;
        }
        if (RequireGradePrompts()) return;
        if (ModifiersOpen || selectedSong is null || SelectedChart is null || inStage || Attract.IsVisible ||
            pairing || calibrating || calibratingTiming || initialsPlayer >= 0 || ScoreOverlay.IsVisible) return;
        if (!Menu.IsVisible && !Results.IsVisible) return;
        CloseOptions();
        preview.Stop();
        scoreEntry = null;
        scoreLetters = null;
        boardMessage = "";
        boardChart = player == 2 && duo && ChartAt(player2Index) is not null ? player2Index : player1Index;
        ScoreOverlay.Visibility = Visibility.Visible;
        ResetScoreControls();
        RefreshScoreScreen();
    }

    private void RefreshScoreScreen()
    {
        if (selectedSong is null || ChartAt(boardChart) is not { } chart) return;
        string board = BoardFor(chart);
        // Migrate the previous single best only before the first ranked entry.
        if (!practice) leaderboard.ImportBest(board, records.Get(ScoreStore.ChartKey(selectedSong.FilePath, chart)));
        BoardSong.Text = selectedSong.Name;
        BoardChart.Text = $"{(practice ? "PRACTICE  /  " : "")}{chart.Label}    •    {boardChart + 1}/{charts.Count}";
        BoardRows.Children.Clear();
        int rank = 0;
        foreach (var row in leaderboard.Rows(board))
        {
            rank++;
            var line = new TextBlock
            {
                Text = $"{rank:00}    {row.Initials,-3}    {row.Score:0000000}    {row.Grade ?? "—"}{(row.FullCombo ? "  FC" : "")}",
                FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 17,
                Foreground = rank == 1 ? Brushes.Gold : Brushes.Lavender,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            BoardRows.Children.Add(line);
        }
        if (rank == 0)
            BoardRows.Children.Add(new TextBlock { Text = "No scores yet. Clear this chart to take the top spot.", FontSize = 15, TextWrapping = TextWrapping.Wrap });
        bool entering = scoreEntry is not null;
        BoardTitle.Text = entering ? "NEW HIGH SCORE!" : "SONG HIGH SCORES";
        BoardRows.Visibility = entering ? Visibility.Collapsed : Visibility.Visible;
        InitialsEditor.Visibility = entering ? Visibility.Visible : Visibility.Collapsed;
        BoardAccept.Content = entering ? "SAVE SCORE" : "BACK";
        BoardSkip.Visibility = entering ? Visibility.Visible : Visibility.Collapsed;
        if (scoreEntry is { } entry && scoreLetters is not null)
        {
            BoardStatus.Text = $"PLAYER {entry.Player + 1}   •   {entry.Result.Score:0000000}";
            PaintScoreInitials();
        }
        else BoardStatus.Text = boardMessage;
        BoardHelp.Text = entering ? "↑ ↓ LETTER   •   ← → SLOT   •   HOLD → SAVE   •   HOLD ← SKIP"
            : "TAP ← / → CHANGE CHART   •   HOLD ← / → BACK";
    }

    private void PaintScoreInitials()
    {
        if (scoreLetters is not { } editor) return;
        var text = new[] { BoardLetter1, BoardLetter2, BoardLetter3 };
        for (int i = 0; i < text.Length; i++)
        {
            text[i].Text = editor.Character(i) == ' ' ? "·" : editor.Character(i).ToString();
            text[i].Foreground = i == editor.Cursor ? Brushes.Gold : Brushes.Lavender;
            text[i].Background = i == editor.Cursor ? Brushes.DarkMagenta : Brushes.Transparent;
        }
    }

    private void NavigateScoreScreen(int lane)
    {
        if (scoreLetters is { } editor)
        {
            if (lane is 0 or 3) editor.Move(lane == 0 ? -1 : 1);
            else editor.Rotate(lane == 2 ? 1 : -1);
            PaintScoreInitials();
        }
        else if (lane is 0 or 3)
        {
            boardChart = Math.Clamp(boardChart + (lane == 0 ? -1 : 1), 0, charts.Count - 1);
            boardMessage = "";
            RefreshScoreScreen();
        }
    }

    private void CloseScoreScreen(bool save)
    {
        if (scoreEntry is { } entry && scoreLetters is { } editor && selectedSong is { } song)
        {
            if (save)
            {
                int rank = leaderboard.Enter(entry.Board, entry.Result, editor.Initials);
                if (rank > 0)
                {
                    SetCabinetInitials(entry.Player, editor.Initials);
                    if (personalChase[entry.Player] is { } chase)
                        personalBest.SaveClear(chase.Chart, editor.Initials, entry.Result.Score, entry.Result.Cleared);
                    if (entry.LegacyKey is { } key) records.Submit(key, song.Name, entry.Result, editor.Initials);
                    boardMessage = leaderboard.LastSaveSucceeded ? $"{editor.Initials}   /   RANK {rank:00}" :
                        "Score recorded for this session. The file couldn't be saved.";
                }
            }
            if (!save) boardMessage = "Score skipped.";
            NextInitialEntry();
            return;
        }
        ScoreOverlay.Visibility = Visibility.Collapsed;
        ResetScoreControls();
        if (Menu.IsVisible)
        {
            lastActivity = interfaceClock.Elapsed.TotalSeconds;
            UpdateArcadeMenu();
            PreviewSong();
        }
    }

    private void ResetScoreControls()
    {
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
    }

    private void OnSongScoresClick(object sender, RoutedEventArgs e) => OpenSongScores();
    private void OnScoreAccept(object sender, RoutedEventArgs e) => CloseScoreScreen(save: true);
    private void OnScoreSkip(object sender, RoutedEventArgs e) => CloseScoreScreen(save: false);
    private void OnScorePrevious(object sender, RoutedEventArgs e) => NavigateScoreScreen(0);
    private void OnScoreNext(object sender, RoutedEventArgs e) => NavigateScoreScreen(3);
    private void OnScoreUp(object sender, RoutedEventArgs e) => NavigateScoreScreen(2);
    private void OnScoreDown(object sender, RoutedEventArgs e) => NavigateScoreScreen(1);
}
