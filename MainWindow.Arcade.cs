using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private const int OptionPlayers = 9, OptionInput = 10, OptionSwap = 11, OptionPair = 12,
        OptionCalibrate = 13, OptionOffset = 14, OptionSpeed = 15, OptionSet = 16,
        OptionP1Initials = 17, OptionP2Initials = 18, OptionShowAttract = 19, OptionAttractEnabled = 20,
        OptionAttractVolume = 21, OptionQuit = 22, OptionLeaderboard = 26;
    private readonly TimingSettings timing = TimingSettings.Load();
    private readonly CalibrationPanel calibration = new();
    private RawKeyboardPads? rawKeyboardPads;
    private readonly DuoDeck firstDeck = new(1), secondDeck = new(2);
    private readonly Floor.MenuPress secondMenu = new();
    private readonly HashSet<Key> secondKeys = new();
    private readonly ScoreStore records = new();
    private readonly AttractSettings attractSettings = AttractSettings.Load();
    private AttractPresentation attractDemo = null!;
    private bool attractArmed, awaitAttractNeutral;
    private readonly string[] initials = ["P1", "P2"];
    private readonly string[] inputs = ["AUTO", "XINPUT", "USB GAME CONTROLLERS", "MAPPED USB KEYBOARDS"];
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ";
    private ArcadeSession? arcade;
    private bool duo, duoRound, swapped, calibratingTiming, pairing, arcadeClosing;
    private int player2Index, secondPhysical, lastActivityMask, initialsPlayer = -1, initialsIndex;
    private int pairingStep;
    private bool secondStageLock, p1Marked, p2Marked, rawWasNeutral;
    private double lastActivity, pairingDeadline, calibrationBackSince = -1, secondApproach;
    private string? rawFirst, rawSecond;
    private char[] entry = [' ', ' ', ' '];
    private string? chartKey1, chartKey2;
    private DuoInputMode inputMode;
    private DevicePair currentPair = new(null, null), roundPair = new(null, null);
    private Round? secondRound;
    private int secondOldCombo;
    private int SecondMask => secondPhysical | SecondKeyboardMask();
    private bool RawMapped => duo && inputMode == DuoInputMode.KeyboardPads && rawFirst is not null && rawSecond is not null;

    private void InitializeArcade()
    {
        for (int i = 0; i < initials.Length; i++) initials[i] = personalBest.Profiles[i];
        attractDemo = new AttractPresentation(attractSettings, (System.Windows.Media.ImageSource)FindResource("KickMascot"));
        Attract.Children.Add(attractDemo.View);
        Deactivated += (_, _) => { if (Attract.IsVisible) EndAttract(preview: false); };
        DuoSurface.Children.Add(firstDeck.View);
        DuoSurface.Children.Add(secondDeck.View);
        TimingOverlay.Children.Add(calibration);
        calibration.HorizontalAlignment = HorizontalAlignment.Center;
        calibration.VerticalAlignment = VerticalAlignment.Center;
        calibration.Completed += offset =>
        {
            calibratingTiming = false;
            TimingOverlay.Visibility = Visibility.Collapsed;
            if (arcadeClosing) return;
            if (offset is int value)
            {
                timing.OffsetMs = value;
                timing.Save();
            }
            OpenOptions();
            UpdateOptions(OptionCalibrate);
            PadHelp.Text = offset is int ms ? $"Saved timing correction: {ms:+0;-0;0} ms." : "Timing calibration canceled.";
            floorMenu.Reset(UiMask);
            secondMenu.Reset(SecondMask);
            PreviewSong();
        };
        rawKeyboardPads = new RawKeyboardPads(this);
        rawKeyboardPads.Changed += OnRawPadsChanged;
        Closed += (_, _) =>
        {
            arcadeClosing = true;
            attractDemo.Stop();
            rawKeyboardPads.Dispose();
            if (calibratingTiming)
            {
                calibratingTiming = false;
                // Detach via the panel's close path: it stops media and timers before raising completion.
                calibration.Cancel();
                preview.Stop();
            }
        };
    }

    private void ToggleDuo()
    {
        if (inStage || MarathonWheelLocked) return;
        duo = !duo;
        arcade = null;
        secondKeys.Clear();
        secondPhysical = 0;
        floorMenu.Reset(UiMask);
        secondMenu.Reset(Floor.Right); // Require a neutral frame after switching pad assignments.
        if (duo) cabinetSounds.Play(CabinetCue.Join);
        player2Index = Math.Max(0, player1Index);
        UpdateArcadeMenu();
    }

    private void UpdateArcadeMenu()
    {
        if (!Menu.IsVisible) return;
        RefreshChartCards();
        RefreshChartRadar();
        FirstStepButton.IsEnabled = !MarathonWheelLocked && allSongShelf.Any(song => song.IsDemo);
        StartButton.Content = MarathonWheelLocked ? "NEXT SONG  ▶" : "START  ▶";
        if (!ModifiersOpen && !PadOptions.IsVisible && !ScoreOverlay.IsVisible && !Attract.IsVisible)
            Footer.Text = CurrentMenuControls;
        if (MarathonWheelLocked)
            Player2ChartText.Text = duo ? "VERSUS  /  BOTH CHARTS SET FOR THIS STAGE" : "SOLO  /  CHART SET FOR THIS STAGE";
        else if (duo)
        {
            string controllers = $"{(currentPair.Player1 is null ? "—" : "P1")} / {(currentPair.Player2 is null ? "—" : "P2")}";
            Player2ChartText.Text = $"← → CHANGE YOUR CHART    /    PADS  {controllers}";
        }
        else Player2ChartText.Text = arcade is not null ? "P2 CAN JOIN BETWEEN SETS" :
            currentPair is { Player1: not null, Player2: not null } ? "P2  /  STEP ON SECOND PAD TO JOIN" : "P2  /  CONNECT SECOND PAD OR PRESS J, K, I, L";
        ScreenSub.Text = marathon is { } run ? WheelMarathonStatus(run)
            : firstStepShelf ? "FIRST STEP   /   BEGINNER SONGS"
            : arcadeOn ? $"{(duo ? "2 PLAYERS" : "SOLO")}   /   ARCADE SET   /   {(arcade is null ? "STAGE 01" : CabinetShow.StageTitle(arcade))}"
            : playMode == CabinetRunMode.Marathon ? $"{(duo ? "2 PLAYER VERSUS" : "SOLO")}   /   MARATHON"
            : duo ? "2 PLAYER VERSUS   /   SAME SONG" : "SINGLE PLAY   /   4 PANEL";
        ModeBadge.Text = duo ? "LOCAL 2P" : "FREE PLAY";
        RefreshRecord();
    }

    private void RefreshRecord()
    {
        if (selectedSong is null || SelectedChart is not Chart current)
        {
            BestOnMenu.Text = "";
            return;
        }
        if (leaderboard.Rows(BoardFor(current)).FirstOrDefault() is { } ranked)
        {
            BestOnMenu.Text = $"TOP SCORE  {ranked.Initials}  {ranked.Score:0000000}" +
                (ranked.Grade is { } rankGrade ? $"  /  {rankGrade}" : "") + (ranked.FullCombo ? "  /  FULL COMBO" : "");
            return;
        }
        var best = practice ? null : records.Get(ScoreStore.ChartKey(selectedSong.FilePath, current));
        BestOnMenu.Text = best is null ? "" : $"LOCAL BEST  {best.Initials}  {best.Score:0000000}" +
            (best.Grade is { } grade ? $"  /  {grade}" : "") +
            (best.FullCombo ? "  /  FULL COMBO" : best.Cleared ? "  /  CLEAR" : "");
    }

    private void StartArcadeStage()
    {
        WakeAttract();
        BeginMarathon();
        lastStreakChime = double.NegativeInfinity;
        playingStreakChime = null;
        if (arcadeOn && (arcade is null || arcade.Completed || arcade.Players != (duo ? 2 : 1))) arcade = new(duo ? 2 : 1);
        if (!arcadeOn) arcade = null;
        duoRound = duo;
        roundPair = currentPair;
        secondStageLock = SecondMask != 0;
        p1Marked = p2Marked = false;
        chartKey1 = chartKey2 = null;
        secondRound = null;
        firstDeck.Clear();
        secondDeck.Clear();
        secondOldCombo = 0;
        StageSurface.Visibility = duoRound ? Visibility.Collapsed : Visibility.Visible;
        DuoOverlay.Visibility = duoRound ? Visibility.Visible : Visibility.Collapsed;
        secondMenu.Reset(SecondMask);
    }

    private void ResizeDuo(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0) return;
        const double max = 1440, gap = 12, margin = StageLedBars.RequiredDuoMargin;
        double total = Math.Max(0, Math.Min(max, size.Width - 2 * margin));
        double width = Math.Max(0, (total - gap) / 2);
        double left = (size.Width - total) / 2, height = Math.Max(0, size.Height - 14);
        firstDeck.Resize(width, height);
        secondDeck.Resize(width, height);
        Canvas.SetLeft(firstDeck.View, left);
        Canvas.SetLeft(secondDeck.View, left + width + gap);
        Canvas.SetTop(firstDeck.View, 7);
        Canvas.SetTop(secondDeck.View, 7);
    }

    private Chart ResolveChart(Chart chart, int difficulty, double trackLength)
    {
        if (practice)
            chart = Charts.Practice(difficulty, settings.Bpm, settings.FirstBeatSeconds, trackLength);
        var playable = chart.Steps.Where(n => n.Time >= 0 && n.Time < trackLength && (n.Tail is null || n.Tail <= trackLength)).ToArray();
        return chart with { Steps = playable };
    }

    private double ScrollApproach(int index, PlayerOptions options) =>
        options.Approach(index switch { 0 => 2.1, 1 => 1.75, _ => 1.55 }, timing.ScrollMultiplier);
    private double JudgeNow() => timing.JudgeTime(Clock());

    private void SetupDuoRound()
    {
        if (!duoRound || selectedSong is null || round is null || charts.Count == 0) return;
        int index = Math.Clamp(player2Index, 0, charts.Count - 1);
        var p2 = ResolveChart(charts[index], index, duration);
        if (p2.Steps.Count == 0)
        {
            // Do not start two-player with an empty chart; choose a valid chart explicitly.
            ShowProblem("Player 2’s chart has no notes within the audio. Pick a different chart.");
            return;
        }
        secondRound = new Round(p2.Steps);
        secondApproach = ScrollApproach(index, playerOptions[1]);
        chartKey2 = ScoreStore.ChartKey(selectedSong.FilePath, p2);
        firstDeck.HitParticles = secondDeck.HitParticles = timing.HitParticles;
        firstDeck.Begin(round, PlayingChart.Text, soloOptions);
        secondDeck.Begin(secondRound, p2.Label, playerOptions[1]);
        secondRound.Judged += (judge, hold) =>
        {
            double wall = interfaceClock.Elapsed.TotalSeconds;
            secondDeck.Judged(judge, hold, streakEffects, wall, HitEffectsRunning);
            if (secondRound is not { } r2) return;
            PlayStreakChime(r2, judge, wall);
            if (!settlingResults && !confirmingExit && !r2.Failed && IsActive &&
                callouts.Step(judge, hold, secondOldCombo, r2.Combo) is { Priority: > CalloutPriority.Judgement } cue)
                announcer.Play(cue);
            secondOldCombo = r2.Combo;
        };
        ResizeDuo(Stage.RenderSize);
    }

    private void DrawArcadeDecks(double visualTime)
    {
        double wall = interfaceClock.Elapsed.TotalSeconds;
        if (duoRound)
        {
            firstDeck.Render(visualTime, approach, wall);
            secondDeck.Render(visualTime, secondApproach, wall);
        }
        else
        {
            DrawNotes(visualTime);
            DrawStreak(wall);
            hitParticles.Tick(lanes, wall, timing.HitParticles);
        }
    }

    private bool AdvancePlayers(double now)
    {
        if (round is null) return false;
        if (!round.Failed) round.Advance(timing.JudgeTime(now));
        var p2 = secondRound;
        if (!duoRound || p2 is null) return round.Failed;
        if (!p2.Failed) p2.Advance(timing.JudgeTime(now));
        if (round.Failed && !p1Marked) { firstDeck.MarkFailed(); p1Marked = true; }
        if (p2.Failed && !p2Marked) { secondDeck.MarkFailed(); p2Marked = true; }
        return round.Failed && p2.Failed;
    }

    private void EndArcadeDecks()
    {
        firstDeck.Clear();
        secondDeck.Clear();
        DuoOverlay.Visibility = Visibility.Collapsed;
        StageSurface.Visibility = Visibility.Visible;
        duoRound = false;
        secondRound = null;
    }

    private static int SecondKeyLane(Key key) => key switch { Key.J => 0, Key.K => 1, Key.I => 2, Key.L => 3, _ => -1 };
    private int SecondKeyboardMask()
    {
        int mask = 0;
        foreach (Key key in secondKeys)
            if (SecondKeyLane(key) is int lane && lane >= 0) mask |= 1 << lane;
        return mask;
    }

    private void CaptureSecondTransition(int before)
    {
        int after = SecondMask;
        if (calibratingTiming) TapCalibration(before, after);
        if (inStage && duoRound)
        {
            for (int lane = 0; lane < 4; lane++)
            {
                int bit = 1 << lane;
                if ((before & bit) == (after & bit)) continue;
                bool pressed = (after & bit) != 0;
                secondDeck.SetPressed(lane, pressed);
                if (!started || confirmingExit || secondStageLock || secondRound is not { Failed: false } run) continue;
                if (pressed) run.Press(lane, JudgeNow());
                else run.Release(lane, JudgeNow());
            }
            if (after == 0) secondStageLock = false;
        }
        RouteSecondMenu();
    }

    private void SetSecondPhysical(int mask)
    {
        if (secondPhysical == mask) return;
        int before = SecondMask;
        secondPhysical = mask;
        CaptureSecondTransition(before);
    }

    private bool RouteSecondKey(Key key, bool down, bool repeat)
    {
        if (SecondKeyLane(key) < 0) return false;
        if (!duo)
        {
            if (!down || repeat || !CanJoin) return false;
            ToggleDuo();
            secondKeys.Add(key);
            secondMenu.Reset(SecondMask);
            return true;
        }
        int before = SecondMask;
        if (down && !repeat) secondKeys.Add(key);
        else if (!down) secondKeys.Remove(key);
        if (before != SecondMask) CaptureSecondTransition(before);
        return true;
    }

    private void RouteSecondMenu()
    {
        if (!duo || !IsActive || pairing || Attract.IsVisible || awaitAttractNeutral || calibrating || calibratingTiming || mappingShortcuts || (inStage && !confirmingExit)) return;
        FloorAction action = secondMenu.Update(SecondMask, interfaceClock.Elapsed.TotalSeconds, TrackSelectOpen);
        if (action == FloorAction.Modifiers) OpenModifiers();
        else if (action == FloorAction.Scores) OpenSongScores(player: 2);
        else if (action == FloorAction.Select) ActivateSelection();
        else if (action == FloorAction.Back) BackSelection(player: 2);
        else if (action != FloorAction.None)
        {
            int lane = (int)action - (int)FloorAction.Left;
            if (ScoreOverlay.IsVisible) NavigateScoreScreen(lane);
            else if (confirmingExit)
            {
                if (lane == 0) ResumeStage();
                else if (lane == 3) ToMenu();
            }
            else if (Results.IsVisible && Floor.OpensResultScores(action)) OpenSongScores(player: 2);
            else if (ModifiersOpen) NavigateModifiers(1, lane);
            else if (PadOptions.IsVisible) NavigateOptions(lane);
            else if (Menu.IsVisible && lane is 0 or 3) MoveChart(2, lane == 0 ? -1 : 1);
            else if (Menu.IsVisible && lane is 1 or 2) Navigate(lane);
        }
    }

    private static string KeyboardId(nint handle) => $"keyboard:{handle}";
    private void OnRawPadsChanged()
    {
        if (!IsActive) return;
        var raw = rawKeyboardPads?.Read() ?? [];
        if (pairing) { ReadPairing(raw); return; }
        if (!RawMapped) return;
        var pair = inStage ? roundPair : DuoRouting.Pick([], inputMode, rawFirst, rawSecond, swapped);
        int p1 = raw.FirstOrDefault(d => KeyboardId(d.Device) == pair.Player1).Directions;
        int p2 = raw.FirstOrDefault(d => KeyboardId(d.Device) == pair.Player2).Directions;
        if ((p1 | p2) != 0 && attractArmed && Attract.IsVisible)
        {
            WakeAttract();
            floorMenu.Reset(p1);
            secondMenu.Reset(p2);
        }
        ApplyControllerMask(p1);
        SetSecondPhysical(p2);
        RouteMenuPanels();
    }

    private DeviceFrame? ReadDuoPads(IReadOnlyList<XboxPadRead> xbox, List<PadRead> usb, out PadShortcut secondButtons)
    {
        var frames = PadFrames(xbox, usb, rawKeyboardPads?.Read() ?? []);
        if (!inStage)
        {
            var discovered = DuoRouting.Pick(frames, inputMode, rawFirst, rawSecond, swapped);
            if (discovered != currentPair)
            {
                currentPair = discovered;
                UpdateArcadeMenu();
            }
        }
        var pair = inStage ? roundPair : currentPair;
        var second = pair.Read(2, frames);
        SetSecondPhysical(IsActive ? second?.Directions ?? 0 : 0);
        secondButtons = second?.Buttons ?? PadShortcut.None;
        return pair.Read(1, frames);
    }

    private List<DeviceFrame> PadFrames(IReadOnlyList<XboxPadRead> xbox, List<PadRead> usb, IReadOnlyList<KeyboardPadRead> raw)
    {
        var frames = new List<DeviceFrame>();
        frames.AddRange(xbox.OrderBy(x => x.Slot).Select(x => new DeviceFrame($"x:{x.Slot}", DeviceKind.XInput, x.Directions, x.Start, x.Back)));
        frames.AddRange(usb.OrderBy(d => d.Slot).Select(d => new DeviceFrame($"g:{d.Slot}", DeviceKind.UsbGamepad, GenericMask(d), Extra: GenericButtons(d))));
        frames.AddRange(raw.Select(d => new DeviceFrame(KeyboardId(d.Device), DeviceKind.KeyboardPad, d.Directions)));
        return frames;
    }

    private int[]? GenericPanelCodes(PadRead read) =>
        bindings.GetValueOrDefault(SlotKey(read)) ?? bindings.GetValueOrDefault(read.Key);

    private int GenericMask(PadRead read) => GenericPanelCodes(read) is { } map
        ? Floor.Map(map, read.Down) : Floor.DefaultMask(read.Down);
    private static string SlotKey(PadRead read) => $"{read.Key} / USB SLOT {read.Slot}";
    private bool GenericMapped(PadRead read) => bindings.ContainsKey(SlotKey(read)) || bindings.ContainsKey(read.Key);

    private void BeginPairing()
    {
        if (rawKeyboardPads?.IsAvailable != true) { PadHelp.Text = "Windows Raw Input is unavailable. Use game-controller mode."; return; }
        pairing = true;
        pairingStep = 0;
        pairingDeadline = interfaceClock.Elapsed.TotalSeconds + 25;
        rawWasNeutral = false;
        PadOptionsTitle.Text = "ASSIGN TWO KEYBOARD PADS";
        PadOptionList.Visibility = Visibility.Collapsed;
        PadHelp.Text = "Step off both pads, then tap any arrow on Player 1’s pad. ESC / BACK cancels.";
        floorMenu.Reset(UiMask);
    }
    private string? pendingRawFirst, pendingRawSecond;
    private void ReadPairing(IReadOnlyList<KeyboardPadRead> reads)
    {
        if (!pairing) return;
        if (interfaceClock.Elapsed.TotalSeconds >= pairingDeadline) { EndPairing(false); return; }
        var active = reads.Where(d => d.Directions != 0).ToArray();
        if (active.Length == 0)
        {
            rawWasNeutral = true;
            if (pairingStep == 2) EndPairing(true);
            return;
        }
        if (!rawWasNeutral || active.Length != 1) return;
        rawWasNeutral = false;
        pairingDeadline = interfaceClock.Elapsed.TotalSeconds + 25;
        string id = KeyboardId(active[0].Device);
        if (pairingStep == 0)
        {
            pendingRawFirst = id;
            pairingStep++;
            PadHelp.Text = "P1 assigned. Step off, then tap any arrow on Player 2’s pad.";
        }
        else if (pairingStep == 1 && id != pendingRawFirst)
        {
            pendingRawSecond = id;
            pairingStep++;
            PadHelp.Text = "Both pads assigned. Step off to confirm.";
        }
        else if (pairingStep == 1) PadHelp.Text = "That was Player 1’s pad. Step off and use the other pad.";
    }
    private void EndPairing(bool save)
    {
        pairing = false;
        if (save)
        {
            rawFirst = pendingRawFirst;
            rawSecond = pendingRawSecond;
            inputMode = DuoInputMode.KeyboardPads;
            swapped = false;
            if (!duo) ToggleDuo();
        }
        pendingRawFirst = pendingRawSecond = null;
        OpenOptions();
        UpdateOptions(OptionPair);
        PadHelp.Text = save ? "Two separate USB keyboard pads assigned for this session." : "Pad assignment canceled.";
    }

    private void BeginTimingCalibration()
    {
        announcer.Stop();
        preview.Stop();
        calibratingTiming = true;
        calibrationBackSince = -1;
        PadOptions.Visibility = Visibility.Collapsed;
        TimingOverlay.Visibility = Visibility.Visible;
        calibration.Begin();
    }

    private void TapCalibration(int before, int after)
    {
        if (calibratingTiming && (after & ~before) != 0) calibration.Tap();
    }

    private void PollCalibrationCancel()
    {
        if (!calibratingTiming) return;
        if ((UiMask & Floor.Left) == 0) { calibrationBackSince = -1; return; }
        double now = interfaceClock.Elapsed.TotalSeconds;
        if (calibrationBackSince < 0) calibrationBackSince = now;
        else if (now - calibrationBackSince >= 1.7) calibration.Cancel();
    }

    private ArcadePlayerResult PlayerResult(Round r, bool failed, string chart) =>
        new(chart, r.Score, r.BestCombo, !failed, !failed && r.BestCombo == r.Steps.Count, GradeFor(r, failed));

    private string RecordStage(Round r, bool failed, Round? r2, string chart1, string? chart2)
    {
        if (selectedSong is null) return "";
        var first = PlayerResult(r, failed, chart1);
        ArcadePlayerResult? second = r2 is null ? null : PlayerResult(r2, r2.Failed, chart2 ?? "CHART");
        RecordPersonalBest(first, second);
        QueueLeaderboard(first, second);
        string local = "";
        if (chartKey1 is { } recordKey && records.Get(recordKey) is { } best)
            local = $"\nLOCAL BEST   {best.Initials} {best.Score:0000000}";
        if (!records.LastSaveSucceeded || !leaderboard.LastSaveSucceeded || !personalBest.LastSaveSucceeded) local += "\nLocal records couldn't be saved.";
        if (arcade is { Completed: false } set)
        {
            set.Record(selectedSong.Name, second is null ? [first] : [first, second]);
            if (set.Completed)
                local += second is null ? $"\nSET COMPLETE   /   RANKED TOTAL {set.Total(1):N0}"
                    : $"\nSET COMPLETE   /   RANKED P1 {set.Total(1):N0}   ·   P2 {set.Total(2):N0}";
            else local += set.IsExtraStage ? "\nBONUS ROUND READY   /   CHOOSE A SONG"
                : $"\nNEXT: {CabinetShow.StageTitle(set)}   /   BONUS: {ArcadeSession.ExtraStageRule}";
        }
        return local + RecordMarathon(first, second);
    }

    private void AdvanceFromResults()
    {
        if (RequireGradePrompts() || AdvanceMarathon()) return;
        if (arcade?.Completed == true) arcade = null;
        ToMenu(keepSet: true);
    }

    private void BeginInitials(int player)
    {
        initialsPlayer = player;
        initialsIndex = 0;
        entry = initials[player].PadRight(3).ToCharArray();
        PadOptionsTitle.Text = $"PLAYER {player + 1} INITIALS";
        PadOptionList.Visibility = Visibility.Collapsed;
        ShowInitials();
    }

    private void ShowInitials() => PadHelp.Text =
        $"    {string.Join("   ", entry.Select((c, i) => i == initialsIndex ? $"[{c}]" : $"{c}"))}\n↑ ↓ change letter · ← → move · hold → save · hold ← cancel";

    private void NavigateInitials(int lane)
    {
        if (lane is 0 or 3) initialsIndex = Math.Clamp(initialsIndex + (lane == 3 ? 1 : -1), 0, 2);
        else
        {
            int n = Alphabet.IndexOf(entry[initialsIndex]);
            entry[initialsIndex] = Alphabet[(n + (lane == 2 ? 1 : Alphabet.Length - 1)) % Alphabet.Length];
        }
        ShowInitials();
    }

    private void EndInitials(bool save)
    {
        int index = initialsPlayer;
        if (save) SetCabinetInitials(index, new string(entry));
        initialsPlayer = -1;
        OpenOptions();
        UpdateOptions(index == 0 ? OptionP1Initials : OptionP2Initials);
    }

    private bool WakeAttract()
    {
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        if (!Attract.IsVisible) return false;
        EndAttract(preview: true);
        return true;
    }

    private void StartAttract()
    {
        if (!Menu.IsVisible || ModifiersOpen || inStage || calibratingTiming || pairing || arcade is not null || marathon is not null || Attract.IsVisible || ScoreOverlay.IsVisible) return;
        CloseOptions();
        announcer.Stop();
        cabinetSounds.Stop();
        preview.Stop();
        attractArmed = false; // Don't use the hold that launched the demo as its cancel input.
        awaitAttractNeutral = false;
        Attract.Visibility = Visibility.Visible;
        ScreenTitle.Text = "ATTRACT MODE";
        ScreenSub.Text = "HOW TO PLAY  /  AUTOPLAY DEMOS";
        ModeBadge.Text = "FREE PLAY";
        Footer.Text = "STEP ON A PAD OR PRESS ANY KEY TO ENTER TRACK SELECT";
        attractDemo.StreakEffects = streakEffects;
        attractDemo.HitParticles = timing.HitParticles;
        attractDemo.MusicLeds = timing.MusicLeds;
        attractDemo.Start(allSongShelf);
    }

    private void EndAttract(bool preview)
    {
        attractDemo.Stop();
        Attract.Visibility = Visibility.Collapsed;
        attractArmed = false;
        awaitAttractNeutral = true;
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        ResetSongSelection(armed: preview && !arcadeClosing);
        ScreenTitle.Text = "SELECT MUSIC";
        Footer.Text = MenuControls;
        UpdateArcadeMenu();
        if (!arcadeClosing) LoadVisibleJackets();
        if (preview && !arcadeClosing) PreviewSong();
    }

    private void UpdateAttract()
    {
        if (Attract.IsVisible)
        {
            attractDemo.Tick();
            return;
        }
        if (!attractSettings.Enabled || !IsActive || !Menu.IsVisible || ModifiersOpen || PadOptions.IsVisible || ScoreOverlay.IsVisible ||
            calibratingTiming || arcade is not null || marathon is not null || awaitAttractNeutral) return;
        if (!songSelectClock.Armed && interfaceClock.Elapsed.TotalSeconds - lastActivity >= 35) StartAttract();
    }

    private void OnWakeAttract(object sender, MouseButtonEventArgs e) { if (WakeAttract()) e.Handled = true; }
}
