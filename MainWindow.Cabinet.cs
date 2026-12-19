using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private const int OptionCabinetSound = 23;
    private static readonly Brush ResultGold = ResultGradeInk("#FFF9CD", "#FFE26F", "#D99526");
    private static readonly Brush ResultPink = ResultGradeInk("#FFF1FA", "#FF8AAF", "#DC4276");
    private readonly CabinetSounds cabinetSounds = new();
    private readonly ScaleTransform gradeStamp1 = new(1, 1), gradeStamp2 = new(1, 1);
    private CabinetMascot stageMascot = null!, resultMascot = null!;
    private MascotBeat? stageBeat;
    private MascotPose resultPose;
    private double revealStarted = -1;
    private double lastStreakChime = double.NegativeInfinity;
    private CabinetCue? playingStreakChime;
    private bool revealHasLanded, resultFailed, extraEarned;
    private int pendingResultScoresPlayer;
    private const double PromptAfter = 2.25;

    private bool ResultRevealPending => revealStarted >= 0 && !revealHasLanded;

    private bool HitEffectsRunning => started && !settlingResults && !confirmingExit && IsActive;

    private void PlayStreakChime(Round run, Judge judge, double wall)
    {
        if (!streakEffects || !HitEffectsRunning || judge == Judge.Miss || run.Failed) return;
        int tier = Streak.MilestoneTier(run.Combo);
        if (tier == 0) return;
        var next = tier == 4 ? CabinetCue.ComboFever : CabinetCue.StreakRise;
        if (wall - lastStreakChime < .55 && (next != CabinetCue.ComboFever || playingStreakChime == next)) return;
        if (next == CabinetCue.ComboFever && playingStreakChime == CabinetCue.StreakRise)
            cabinetSounds.Stop(CabinetCue.StreakRise);
        lastStreakChime = wall;
        playingStreakChime = next;
        cabinetSounds.Play(next);
    }

    private void SetHitParticles(bool on)
    {
        timing.HitParticles = on;
        timing.Save();
    }

    private void ClearHitEffects()
    {
        hitParticles.Clear();
        firstDeck.ClearHitParticles();
        secondDeck.ClearHitParticles();
    }

    private void InitializeCabinetShow()
    {
        var art = (ImageSource)FindResource("KickMascot");
        stageMascot = new(art, 162, 124);
        stageMascot.View.VerticalAlignment = VerticalAlignment.Bottom;
        stageMascot.View.HorizontalAlignment = HorizontalAlignment.Left;
        stageMascot.View.Margin = new(12, 0, 0, 12);
        stageMascot.View.Opacity = .78;
        stageMascot.View.Visibility = Visibility.Collapsed;
        // Behind the gameplay surfaces: neither artwork nor animation can reflow the lanes.
        Stage.Children.Insert(1, stageMascot.View);
        resultMascot = new(art, 82, 53);
        ResultMascotHost.Children.Add(resultMascot.View);
        GradeSeal1.RenderTransform = gradeStamp1;
        GradeSeal2.RenderTransform = gradeStamp2;
        InitializeFullComboShow();
        Loaded += (_, _) => cabinetSounds.Load();
        Closed += (_, _) => cabinetSounds.Dispose();
    }

    private void UpdateStageShow(double seconds)
    {
        if (!started)
        {
            double elapsed = preRoll.Elapsed.TotalSeconds;
            bool intro = elapsed < CabinetShow.IntroSeconds;
            StageIntro.Visibility = intro ? Visibility.Visible : Visibility.Collapsed;
            if (intro)
                StageIntroLine.Text = CabinetShow.CountIn(elapsed);
            Countdown.Text = intro ? "" : CabinetShow.CountIn(elapsed);
        }

        bool hasVideo = StageSoundtrackVideo.Source is not null ||
            (selectedSong?.VideoPath is not null && !videoFailed);
        stageMascot.View.Visibility = started && !hasVideo && Stage.ActualWidth >= 480
            ? Visibility.Visible : Visibility.Collapsed;
        if (stageMascot.View.Visibility == Visibility.Visible)
            stageMascot.Draw(stageBeat?.At(seconds) ?? seconds * 2);
    }

    private static Brush ResultGradeInk(string top, string middle, string bottom)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top),
            (Color)ColorConverter.ConvertFromString(bottom), 90);
        brush.GradientStops.Insert(1, new GradientStop((Color)ColorConverter.ConvertFromString(middle), .50));
        brush.Freeze();
        return brush;
    }

    private void SetResultsTrack(bool failed, bool versus, string stage)
    {
        ResultStageLabel.Text = stage;
        ResultTrackTitle.Text = selectedSong?.Name ?? "";
        ResultTrackMeta.Text = $"{(versus ? "VERSUS" : "SINGLE")}   •   {(practice ? settings.Bpm : SelectedChart?.Bpm ?? 120):0.##} BPM";
        ResultJacket.Source = selectedSong is { } song
            ? Cover.Source ?? Thumbnail(song) : (ImageSource)FindResource("KickMascot");
        ResultCircuit.Stroke = failed ? Brushes.HotPink : Brushes.Aquamarine;
        ResultBackdropGlow.Color = failed ? Color.FromRgb(77, 28, 65) : Color.FromRgb(21, 68, 78);
        ResultSongColumn.Width = new GridLength(versus ? 2 : 2.5, GridUnitType.Star);
    }

    private void SetGradeCard(Round run, bool failed, bool first, string chart)
    {
        var grade = first ? Grade : Grade2;
        grade.Text = GradeFor(run, failed);
        grade.Foreground = failed ? ResultPink : ResultGold;
        string player = first ? "PLAYER 1" : "PLAYER 2";
        string profile = initials[first ? 0 : 1];
        (first ? ResultPlayerName1 : ResultPlayerName2).Text = $"{player}  /  {profile}";
        (first ? ResultChart1 : ResultChart2).Text = chart;
        (first ? ResultsScore : ResultsScore2).Text = run.Score.ToString("N0", CultureInfo.CurrentCulture);
        (first ? ResultAccuracy1 : ResultAccuracy2).Text = $"{run.Accuracy:P1} ACCURACY";
        var arcadeLine = first ? ResultArcade1 : ResultArcade2;
        var bonusLine = first ? ResultBonus1 : ResultBonus2;
        arcadeLine.Text = $"ARCADE {run.ArcadeScore:0000000}";
        bonusLine.Text = (run.ComboBonus, run.FullComboBonus) switch
        {
            (> 0, > 0) => $"COMBO +{run.ComboBonus:N0}   ·   FULL COMBO +{run.FullComboBonus:N0}",
            (> 0, _) => $"COMBO BONUS +{run.ComboBonus:N0}",
            (_, > 0) => $"FULL COMBO BONUS +{run.FullComboBonus:N0}",
            _ => "NO BONUS POINTS"
        };
        SetFullComboAward(run, failed, first);
        (first ? ResultBreakdown1 : ResultBreakdown2).Paint(run);
    }

    private void BeginGradeReveal(bool failed, bool fullCombo, bool unlockedExtra)
    {
        revealStarted = interfaceClock.Elapsed.TotalSeconds;
        revealHasLanded = false;
        pendingResultScoresPlayer = 0;
        resultFailed = failed;
        extraEarned = unlockedExtra;
        resultPose = failed ? MascotPose.Failed : fullCombo ? MascotPose.FullCombo : MascotPose.Clear;
        ResultsTitle.Text = "RESULTS";
        ResultsTitle.Foreground = Brushes.White;
        ResultTimerBadge.Visibility = Visibility.Collapsed;
        RevealCaption.Text = "CHECKING YOUR STEPS…";
        ResultsAwards.Opacity = 0;
        ResultsBadges.Visibility = Visibility.Collapsed;
        ResultControls.IsEnabled = false;
        ResultMascotHost.Opacity = 0;
        cabinetSounds.Play(CabinetCue.Drumroll);
    }

    private void TickGradeReveal()
    {
        if (revealStarted < 0 || !Results.IsVisible) return;
        double elapsed = interfaceClock.Elapsed.TotalSeconds - revealStarted;
        if (elapsed < CabinetShow.GradeDelay) return;
        double hit = elapsed - CabinetShow.GradeDelay;
        if (!revealHasLanded)
        {
            revealHasLanded = true;
            ResultsTitle.Text = marathonChampion ? "GRAND CHAMPION!" : resultFailed ? "STAGE FAILED"
                : GradeCard2.Visibility == Visibility.Visible ? "VERSUS RESULTS" : "STAGE CLEAR!";
            ResultsTitle.Foreground = resultFailed ? Brushes.LightPink : Brushes.LemonChiffon;
            RevealCaption.Text = marathonChampion ? (marathon?.MaxDifficulty == true ? "MAX-DIFFICULTY LAP CLEARED" : "MAX DIFFICULTY UNLOCKED")
                : marathonFailed ? "MARATHON OVER"
                : extraEarned ? "EXTRA STAGE UNLOCKED!" : resultPose == MascotPose.FullCombo ? "FULL COMBO!" : "";
            ResultsAwards.Opacity = ResultMascotHost.Opacity = 1;
            ResultsBadges.Visibility = Visibility.Visible;
            ModeBadge.Text = resultFailed ? "FAILED" : "CLEAR";
            ResultControls.IsEnabled = true;
            Footer.Text = ResultsControls;
            var bestComboTier = StrongestComboTier;
            if (bestComboTier != FullComboTier.None) PlayRunCallout(FullComboAward.Callout(bestComboTier));
            RevealPersonalBest();
            if (marathonChampion) PlayRunCallout("grand-champion");
            PlayResultsAudio();
            if (pendingResultScoresPlayer != 0)
            {
                int player = pendingResultScoresPlayer;
                pendingResultScoresPlayer = 0;
                OpenSongScores(player);
            }
        }
        double s1 = SystemParameters.ClientAreaAnimation ? CabinetShow.Punch(hit, .53) : 1;
        double s2 = SystemParameters.ClientAreaAnimation ? CabinetShow.Punch(hit - .10, .53) : 1;
        gradeStamp1.ScaleX = gradeStamp1.ScaleY = s1;
        gradeStamp2.ScaleX = gradeStamp2.ScaleY = s2;
        resultMascot.Draw(Math.Min(hit, 1.5) * 2, resultPose);
        PaintFullComboShow(hit);
        // If the result earned initials, show a beat of the grade first, then keep the pad flow.
        // Navigation may bring this same prompt up sooner, but can never skip it.
        if (elapsed >= PromptAfter)
        {
            revealStarted = -1;
            PaintFullComboShow(double.PositiveInfinity);
            StartHighScorePrompts();
        }
    }

    private bool RequireGradePrompts()
    {
        if (ResultRevealPending) return true;
        if (!Results.IsVisible || qualifyingScores.Count == 0) return false;
        revealStarted = -1;
        PaintFullComboShow(double.PositiveInfinity);
        if (!ScoreOverlay.IsVisible) StartHighScorePrompts();
        return true;
    }
}
