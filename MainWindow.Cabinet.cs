using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private const int OptionCabinetSound = 23;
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
        resultMascot = new(art, 118, 86);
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

    private void SetGradeCard(Round run, bool failed, bool first, string chart)
    {
        var grade = first ? Grade : Grade2;
        grade.Text = GradeFor(run, failed);
        grade.Foreground = failed ? Brushes.HotPink : first ? Brushes.GreenYellow : Brushes.Aqua;
        (first ? ResultChart1 : ResultChart2).Text = chart;
        (first ? ResultsScore : ResultsScore2).Text = $"RANKED {run.Score:0000000}  ·  {run.Accuracy:P1}";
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
        int[] c = run.Counts;
        (first ? ResultBreakdown1 : ResultBreakdown2).Text =
            $"MARV {c[0]}  ·  PERF {c[1]}  ·  GREAT {c[2]}\nGOOD {c[3]}  ·  MISS {c[4]}  ·  HOLD OK {run.Holds}";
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
