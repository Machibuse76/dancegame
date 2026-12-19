using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using PacDancegameDemo.Models;
using IOPath = System.IO.Path;

namespace PacDancegameDemo;

public partial class MainWindow : Window
{
    private const string MenuControls = "TAP ↑↓ MUSIC  /  TAP ←→ CHART  /  HOLD ↓ SCORES  /  HOLD ↑ MODS  /  HOLD → START  /  HOLD ← OPTIONS";
    private const string StageControls = "← ↓ ↑ → STEP   /   HOLD THROUGH THE TAIL   /   ESC OR HOLD ← BETWEEN NOTES TO LEAVE";
    private const string ResultsControls = "TAP ← OR ↓ HIGH SCORES  /  HOLD → NEXT  /  ENTER CONTINUE";
    private static readonly string[] PracticeNames = ["Basic", "Difficult", "Expert"];
    private static readonly double[] Angles = [-90, 180, 0, 90];

    private readonly CalloutPlayer announcer = new();
    private CalloutLibrary callouts = new([]);
    private bool settlingResults;
    private readonly Stopwatch preRoll = new();
    private readonly HashSet<Key> keys = new();
    private readonly bool[] keyLane = new bool[4], padLane = new bool[4];
    private readonly Dictionary<PlayStep, NoteVisual> visible = new();
    private readonly List<PlayStep> retired = new();
    private StageViewport stageViewport;
    private LaneLayout lanes;
    private readonly Streak streak = new();
    private readonly MilestoneBurst streakBurst = new();
    private readonly LaneStreakParticles laneStreak = new() { Name = "SoloLaneStreak" };
    private readonly HitParticleLayer hitParticles = new() { Name = "SoloHitParticles" };
    private const int OptionHitParticles = 25;
    private readonly ScrollClock scrollClock = new();
    private double streakCueStart = -1;
    private bool streakEffects = true;
    private static readonly string[] StreakNames = ["", "IGNITION", "OVERDRIVE", "FEVER", "MAXIMUM"];
    private static readonly Brush[] StreakColors =
        [Brushes.White, Brushes.Aqua, Brushes.GreenYellow, Brushes.Orange, Brushes.HotPink];

    private sealed class NoteVisual
    {
        public required int Lane { get; init; }
        public required System.Windows.Shapes.Path Head { get; init; }
        public RotateTransform Rotation { get; } = new();
        public TranslateTransform Motion { get; } = new();
        public HoldTrail? Tail { get; init; }
        public StreakArrowTrail? StreakTrail;
    }
    private readonly System.Windows.Shapes.Path[] targets = new System.Windows.Shapes.Path[4];
    private readonly bool[] receptorLit = new bool[4];
    private readonly double[] lightUntil = new double[4];
    private SongItem? selectedSong;
    private IReadOnlyList<Chart> charts = [];
    private Round? round;
    private bool practice, inStage, started, fullScreen = true;
    private double duration, feedbackUntil, approach, lastBackdrop = -1;
    private int nextVisible;
    private readonly Pad pads = new();
    private readonly Stopwatch interfaceClock = Stopwatch.StartNew();
    private readonly Floor.MenuPress floorMenu = new();
    private Dictionary<string, int[]> bindings = new();
    private int controllerMask;
    private bool stageInputLock, exitCandidate, confirmingExit;
    private double exitSince, calibrationDeadline;
    private int videoLevel = 1;
    private bool videoFailed;
    private bool calibrating, awaitNeutral, calibrateMayCancel;
    private int? calibrateSlot;
    private string? calibrateKey;
    private readonly List<int> calibrationCodes = new();
    private static readonly string[] DirectionNames = ["LEFT", "DOWN", "UP", "RIGHT"];
    private int UiMask => controllerMask | KeyboardMask();

    private PlaylistSettings settings = new();

    private sealed class PlaylistSettings
    {
        public PlaylistSettings() { }
        public double Bpm { get; set; } = double.NaN;
        public double FirstBeatSeconds { get; set; } = double.NaN;
        public double? PreviewStartSeconds { get; set; }
        public double? PreviewLengthSeconds { get; set; }
        public double? AttractStartSeconds { get; set; }
        public double? AttractLengthSeconds { get; set; }
    }

    public MainWindow()
    {
        InitializeComponent();
        InitializeScreenFades();
        Field.Children.Insert(Field.Children.IndexOf(TargetBeam), laneStreak);
        Field.Children.Insert(Field.Children.IndexOf(Notes), streakBurst);
        Field.Children.Insert(Field.Children.IndexOf(Notes), hitParticles);
        InitializeSongWheel();
        InitializeChartRadar();
        InitializeModifiers();
        InitializeArcade();
        InitializeCabinetShow();
        Footer.Text = CurrentMenuControls;
        LoadBindings();
        LoadShortcutBindings();
        LoadAnnouncerVolume();
        ApplyVideoLevel();
        PadOptionList.MouseDoubleClick += (_, _) => ChooseOption();
        for (int i = 0; i < 4; i++)
        {
            targets[i] = ComicArt.NewArrow(i, receptor: true);
            Receptors.Children.Add(targets[i]);
        }
        Stage.SizeChanged += (_, e) => { UpdateStageViewport(e.NewSize); ResizeDuo(e.NewSize); };
        preview.SourceOpened += OnPreviewSourceOpened;
        BackdropVideo.MediaFailed += (_, _) => { videoFailed = true; BackdropVideo.Visibility = Visibility.Collapsed; };
        BackdropVideo.MediaEnded += (_, _) =>
        {
            if (!inStage) return;
            BackdropVideo.Position = TimeSpan.Zero;
            BackdropVideo.Play();
        };
        Loaded += StartCabinet;
        Deactivated += (_, _) =>
        {
            if (inStage && started && round is not null)
                for (int i = 0; i < 4; i++)
                {
                    if (!round.Failed) round.Release(i, JudgeNow());
                    if (secondRound is { Failed: false } two) two.Release(i, JudgeNow());
                }
            preview.Stop();
            cabinetSounds.Stop();
            ClearInputs();
            secondKeys.Clear();
            secondPhysical = 0;
            secondStageLock = true;
            secondMenu.Reset(0);
            controllerMask = 0;
            Array.Clear(padLane);
            floorMenu.Reset(UiMask);
            stageInputLock = true;
            exitCandidate = false;
        };
        Activated += (_, _) => PreviewSong();
        Closed += (_, _) =>
        {
            CompositionTarget.Rendering -= Render;
            inStage = false;
            announcer.Stop();
            StopStageLeds();
            player.Close();
            preview.Stop();
            BackdropVideo.Close();
        };
    }

    private void StartCabinet(object sender, RoutedEventArgs e)
    {
        Loaded -= StartCabinet;
        LoadTracks();
        Activate();
        Focus();
        StartAttract(); // The idle-attract toggle controls later idle returns, not startup.
        CompositionTarget.Rendering += Render;
    }

    private void LoadTracks()
    {
        var songs = new List<SongItem>();
        string folder = SongDirectory();
        try
        {
            if (Directory.Exists(folder))
                foreach (string path in Directory.EnumerateDirectories(folder))
                    if (ReadSong(path) is { } song) songs.Add(song);
        }
        catch (IOException) { MenuHint.Text = "Couldn't read one or more song folders."; }
        catch (UnauthorizedAccessException) { MenuHint.Text = "Song folders aren't readable."; }
        songs = songs.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var firstImport = songs.FirstOrDefault();
        try
        {
            songs.Insert(0, new SongItem { Name = "Neon Circuit", FilePath = MakeDemo(), IsDemo = true, FirstBeat = 2 });
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        AddFirstStepTracks(songs);
        allSongShelf = librarySongs = songs;
        FirstStepButton.IsEnabled = songs.Any(song => song.IsDemo);
        songIndex = songs.Count == 0 ? -1 : Math.Max(0, songs.IndexOf(firstImport!));
        if (songIndex >= 0) SelectTrack();
        else { SyncWheel(); RefreshChartCards(); }
        if (songs.Count == 0)
        {
            StartButton.IsEnabled = false;
            MenuHint.Text = "Add an MP4, MP3, or WAV to Assets/Songs and relaunch.";
        }
    }

    private static string SongDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var current = dir; current is not null; current = current.Parent)
        {
            string candidate = IOPath.Combine(current.FullName, "Assets", "Songs");
            if (Directory.Exists(candidate)) return candidate;
        }
        return IOPath.Combine(dir.FullName, "Assets", "Songs");
    }

    private static SongItem? ReadSong(string folder)
    {
        var files = Directory.EnumerateFiles(folder).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
        bool Audio(string f) => IOPath.GetExtension(f).ToLowerInvariant() is ".mp3" or ".wav";
        bool Picture(string f) => IOPath.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg";
        string? sm = files.FirstOrDefault(f => IOPath.GetExtension(f).Equals(".sm", StringComparison.OrdinalIgnoreCase));
        var audio = files.FirstOrDefault(f => Audio(f) && IOPath.GetFileNameWithoutExtension(f)
            .Equals(IOPath.GetFileNameWithoutExtension(sm), StringComparison.OrdinalIgnoreCase)) ?? files.FirstOrDefault(Audio);
        string? video = files.FirstOrDefault(f => IOPath.GetExtension(f).Equals(".mp4", StringComparison.OrdinalIgnoreCase) &&
            IOPath.GetFileNameWithoutExtension(f).Equals(IOPath.GetFileNameWithoutExtension(audio ?? sm), StringComparison.OrdinalIgnoreCase))
            ?? files.FirstOrDefault(f => IOPath.GetExtension(f).Equals(".mp4", StringComparison.OrdinalIgnoreCase));
        string? identity = audio ?? video;
        if (identity is null) return null;
        string? title = files.FirstOrDefault(f => Picture(f) && IOPath.GetFileNameWithoutExtension(f).Equals("title", StringComparison.OrdinalIgnoreCase));
        PlaylistSettings config = new();
        string json = IOPath.Combine(folder, "song.settings.json");
        try
        {
            if (File.Exists(json))
                config = JsonSerializer.Deserialize<PlaylistSettings>(File.ReadAllText(json),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch (JsonException) { }
        catch (IOException) { }
        return new SongItem
        {
            Name = IOPath.GetFileNameWithoutExtension(identity), FilePath = identity, ImagePath = title,
            ChartPath = sm, VideoPath = video,
            BackgroundImages = files.Where(f => Picture(f) && f != title).ToList(),
            PracticeBpm = double.IsFinite(config.Bpm) ? Math.Clamp(config.Bpm, 40, 300) : 120,
            FirstBeat = double.IsFinite(config.FirstBeatSeconds) ? Math.Clamp(config.FirstBeatSeconds, -60, 60) : 0,
            ConfiguredBpm = double.IsFinite(config.Bpm),
            ConfiguredFirstBeat = double.IsFinite(config.FirstBeatSeconds),
            PreviewStart = config.PreviewStartSeconds,
            PreviewLength = config.PreviewLengthSeconds,
            AttractStart = config.AttractStartSeconds,
            AttractLength = config.AttractLengthSeconds
        };
    }

    private void SelectTrack()
    {
        if (songIndex < 0 || songIndex >= librarySongs.Count || inStage) return;
        var song = librarySongs[songIndex];
        selectedSong = song;
        manualBpm = manualBeat = estimatedBpm = false;
        sourceLabel = "";
        TrackTitle.Text = song.Name;
        TrackIndex.Text = $"{songIndex + 1:00} / {librarySongs.Count:00}";
        Cover.Source = ReadImage(song.ImagePath) ?? FrameJacket(song);
        practice = song.ChartPath is null && !song.IsDemo;
        settings = new() { Bpm = song.PracticeBpm, FirstBeatSeconds = song.FirstBeat };
        try
        {
            hookTags = default;
            string? simfile = song.ChartPath is { } chartFile ? File.ReadAllText(chartFile) : null;
            if (simfile is not null) hookTags = AttractPreview.FromSimfile(simfile);
            charts = song.IsDemo ? song.BuiltInCharts ?? Showcase.Charts : practice
                ? PracticeNames.Select(n => new Chart(n, 0, settings.Bpm, [])).ToArray()
                : Charts.ReadSm(simfile!);
            if (firstStepShelf && charts.Count > 1) charts = charts.Take(1).ToArray();
            player1Index = SongWheelRules.DefaultChartIndex(charts);
            player2Index = player1Index;
            ApplyMarathonChart();
            StartButton.IsEnabled = SelectedChart is not null;
            MenuHint.Text = firstStepShelf ? song.TrainingTip ?? "PRACTICE THE FOUR DIRECTIONS"
                : practice && !song.IsDemo ? "+ / −  BPM   •   [ / ]  FIRST BEAT (25 ms)" : "STEP ON THE BEAT";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            charts = [];
            player1Index = player2Index = -1;
            StartButton.IsEnabled = false;
            MenuHint.Text = ex.Message;
        }
        RefreshTrackDetails();
        SyncWheel();
        UpdateArcadeMenu();
        PreviewSong();
    }

    private void RefreshTrackDetails()
    {
        if (selectedSong is null) return;
        TrackDetails.Text = selectedSong.IsDemo ? $"AUTHORED CHART   /   {(SelectedChart?.Bpm ?? 120):0.##} BPM   /   {charts.Count} {(charts.Count == 1 ? "CHART" : "CHARTS")}"
            : practice ? $"PRACTICE   /   {(estimatedBpm ? "~" : "")}{settings.Bpm:0.##} BPM   /   FIRST BEAT {settings.FirstBeatSeconds:0.000} s"
            : SelectedChart is Chart chart ? $"STEP CHART   /   STARTS AT {chart.Bpm:0.##} BPM   /   {chart.Steps.Count} NOTES"
            : "CHART UNAVAILABLE";
        if (sourceLabel.Length > 0) TrackDetails.Text += $"   /   {sourceLabel} AUDIO";
        RefreshChartRadar();
    }

    private void OnStartClick(object sender, RoutedEventArgs e) => BeginRound();
    private void OnBackClick(object sender, RoutedEventArgs e) => AdvanceFromResults();

    private void BeginRound()
    {
        if (inStage || ModifiersOpen || Results.IsVisible || selectedSong is null || SelectedChart is not Chart) return;
        preview.Stop();
        announcer.Stop(newStage: true);
        LoadCallouts();
        settlingResults = false;
        round = null;
        StartArcadeStage();
        stageInputLock = UiMask != 0;
        confirmingExit = exitCandidate = false;
        videoFailed = false;
        started = false;
        scrollClock.Reset();
        ClearStreak();
        preRoll.Reset();
        inStage = true;
        nextVisible = 0;
        feedbackUntil = 0;
        lastBackdrop = -1;
        visible.Clear();
        Notes.Children.Clear();
        Menu.Visibility = Visibility.Collapsed;
        Stage.Visibility = Visibility.Visible;
        StopStageLeds();
        ApplyRoundModifiers();
        ScreenTitle.Text = marathon is null ? CabinetShow.StageTitle(arcade) : "MARATHON";
        StageIntro.Visibility = stageMascot.View.Visibility = Visibility.Collapsed;
        StageIntroTitle.Text = marathon is null ? ScreenTitle.Text : MarathonStageTitle;
        StageIntroTrack.Text = selectedSong.Name;
        stageBeat = null;
        ScreenSub.Text = marathon is { } run ? $"{MarathonStageTitle}   /   {run.Count} SONGS"
            : duoRound ? "LOCAL VERSUS   /   2 PLAYERS" : "PLAYER 01   /   SINGLE PLAY";
        ModeBadge.Text = "IN PLAY";
        Footer.Text = StageControls;
        PlayingTitle.Text = selectedSong.Name;
        PlayingChart.Text = SelectedChart!.Label;
        Score.Text = "00000000";
        Combo.Count = 0;
        Feedback.Text = TimingCue.Text = "";
        Countdown.Text = "LOADING";
        TrackProgress.Value = 0;
        Groove.Value = .65;
        GrooveValue.Text = "65%";
        ResetGrooveReactions();
        Backdrop.Source = ReadImage(selectedSong.ImagePath);
        stageSourceIndex = 0;
        OpenStageSource();
        UpdateStageViewport(Stage.RenderSize);
        ResizeDuo(Stage.RenderSize);
    }

    private void PrepareRound()
    {
        if (!inStage || round is not null || SelectedChart is not Chart chart || !player.NaturalDuration.HasTimeSpan) return;
        duration = player.NaturalDuration.TimeSpan.TotalSeconds;
        int chartIndex = Math.Max(0, player1Index);
        var actual = ResolveChart(chart, chartIndex, duration);
        if (actual.Steps.Count == 0) { ShowProblem("There are no playable notes within the audio. Check the chart offset or track length."); return; }
        chartKey1 = selectedSong is null ? null : ScoreStore.ChartKey(selectedSong.FilePath, actual);
        approach = ScrollApproach(chartIndex, soloOptions);
        stageBeat = actual.BeatMap ?? new MascotBeat(actual.Bpm);
        round = new Round(actual.Steps);
        round.Judged += ShowJudgement;
        SetupDuoRound();
        if (!inStage) return;
        BeginPersonalBestChase();
        preRoll.Restart();
        if (confirmingExit) preRoll.Stop();
        else
        {
            cabinetSounds.Stop();
            cabinetSounds.Play(arcade is { IsExtraStage: true } ? CabinetCue.Extra
                : arcade is { IsFinalStage: true } ? CabinetCue.Finale : CabinetCue.Starting);
            announcer.Play(callouts.Ready());
        }
    }

    private void Render(object? sender, EventArgs e)
    {
        announcer.Tick();
        TickGradeReveal();
        PollPad();
        RouteSecondMenu();
        PollCalibrationCancel();
        TickMarathonResults();
        UpdateSongSelection();
        UpdateAttract();
        preview.Tick(interfaceClock.Elapsed.TotalSeconds);
        if (inStage && stageOpening && interfaceClock.Elapsed.TotalSeconds >= stageOpenDeadline) OpenStageSource();
        if (inStage) LightReceptors();
        if (!inStage || round is null || confirmingExit) return;
        if (!started && preRoll.Elapsed.TotalSeconds >= CabinetShow.PreRollSeconds)
        {
            Countdown.Text = "";
            StageIntro.Visibility = Visibility.Collapsed;
            started = true;
            scrollClock.Reset();
            player.Play();
            announcer.Play(callouts.Go());
            if (StageSoundtrackVideo.Source is null && selectedSong?.VideoPath is { } video)
            {
                BackdropVideo.Visibility = Visibility.Visible;
                BackdropVideo.Source = new Uri(video);
                BackdropVideo.Play();
            }
        }

        if (exitCandidate && interfaceClock.Elapsed.TotalSeconds - exitSince >= 2.2 &&
            IsActive && (UiMask & Floor.Left) != 0)
        {
            OpenExitConfirm();
            return;
        }
        double now = Clock();
        UpdateStageShow(now);
        UpdateStageLeds(now);
        if (started)
        {
            if (AdvancePlayers(now)) { ShowResults(true); return; }
            UpdateGrooveReactions(now);
            if (feedbackUntil > 0 && now > feedbackUntil) { Feedback.Text = TimingCue.Text = ""; feedbackUntil = 0; }
            TrackProgress.Value = Math.Clamp(now / duration, 0, 1);
            CycleBackdrop(now);
        }
        double visualTime = started ? scrollClock.Advance(now, interfaceClock.Elapsed.TotalSeconds) : now;
        UpdateComboPlaques();
        UpdatePersonalBestPace();
        DrawArcadeDecks(visualTime);
    }

    private double Clock() => started ? player.Position.TotalSeconds : preRoll.Elapsed.TotalSeconds - CabinetShow.PreRollSeconds;

    private void ShowJudgement(Judge judge, bool hold)
    {
        if (round is null) return;
        double wall = interfaceClock.Elapsed.TotalSeconds;
        if (duoRound) firstDeck.Judged(judge, hold, streakEffects, wall, HitEffectsRunning);
        else if (timing.HitParticles && HitEffectsRunning) hitParticles.Emit(round.LastJudgedLane, judge, hold, wall, round.LastTimingError);
        TimingCue.Text = round.LastTimingError is double delta && Math.Abs(delta) >= Round.TimingReadoutWindow
            ? $"{(delta < 0 ? "EARLY" : "LATE")} {Math.Abs(delta * 1000):0} ms" : "";
        Feedback.Text = hold ? "HOLD OK" : judge.ToString().ToUpperInvariant();
        Feedback.Foreground = ComicArt.Judgment(judge);
        Combo.Count = round.Combo;
        if (callouts.Count > 0 && !settlingResults && !confirmingExit && !round.Failed && IsActive)
            announcer.Play(callouts.Step(judge, hold, streak.Count, round.Combo));
        UpdateStreak(round.Combo);
        PlayStreakChime(round, judge, wall);
        Score.Text = round.ArcadeScore.ToString("00000000");
        Groove.Value = round.Life;
        GrooveValue.Text = $"{round.Life:P0}";
        feedbackUntil = Clock() + .65;
    }

    private void UpdateStreak(int combo)
    {
        bool milestone = streak.Update(combo);
        StreakValue.Text = streak.Count.ToString();
        StreakValue.Foreground = StreakColors[streak.Tier];
        StreakStatus.Text = streak.Next is int next
            ? (streak.Tier == 0 ? $"NEXT {next}" : $"{StreakNames[streak.Tier]} / {next}")
            : StreakNames[streak.Tier];
        if (streak.Tier == 0)
        {
            streakCueStart = -1;
            streakBurst.Clear();
            laneStreak.Clear();
            StreakRail.Opacity = StreakBanner.Opacity = 0;
        }
        else if (milestone)
        {
            streakCueStart = interfaceClock.Elapsed.TotalSeconds;
            StreakFlash.Text = streak.Tier == 4 ? "100 COMBO FEVER" : $"{streak.Milestone} STREAK  /  {StreakNames[streak.Tier]}";
            StreakFlash.Foreground = StreakBanner.BorderBrush = StreakRail.BorderBrush = StreakColors[streak.Tier];
        }
    }

    private void DrawStreak(double wall)
    {
        if (!streakEffects || streak.Tier == 0)
        {
            streakBurst.Clear();
            laneStreak.Clear();
            StreakRail.Opacity = StreakBanner.Opacity = 0;
            return;
        }
        double elapsed = Math.Max(0, wall - streakCueStart);
        laneStreak.Paint(lanes, streak.Tier, streak.Count, wall);
        streakBurst.Paint(lanes, streak.Tier, elapsed, streakCueStart >= 0);
        // A single eased highlight, not a repeating flash or a stage transform.
        double fade = Math.Clamp(1 - elapsed / 1.05, 0, 1);
        StreakRail.Opacity = .34 + streak.Tier * .09 + .24 * fade * fade;
        StreakBanner.Opacity = Math.Min(1, Math.Clamp((1.1 - elapsed) / .35, 0, 1));
    }

    private void ClearStreak()
    {
        UpdateStreak(0);
        StreakFlash.Text = "";
    }

    private void DrawNotes(double now)
    {
        if (round is null || !lanes.Ready) return;
        while (nextVisible < round.Steps.Count && round.Steps[nextVisible].Note.Time <= now + approach)
        {
            var step = round.Steps[nextVisible++];
            if (step.State == StepState.Done) continue;
            var head = ComicArt.NewArrow(step.Note.Lane, receptor: false);
            var tail = step.Note.Tail is null ? null : new HoldTrail(step.Note.Lane);
            var visual = new NoteVisual { Lane = step.Note.Lane, Head = head, Tail = tail };
            head.RenderTransform = new TransformGroup { Children = { visual.Rotation, visual.Motion } };
            if (tail is not null) Notes.Children.Add(tail);
            Notes.Children.Add(head);
            visible.Add(step, visual);
            SizeNote(visual);
        }

        retired.Clear();
        int effectTier = streakEffects && SystemParameters.ClientAreaAnimation ? streak.Tier : 0;
        double wallTime = interfaceClock.Elapsed.TotalSeconds;
        double line = lanes.StandardTarget;
        double size = lanes.ArrowSize;
        foreach (var (s, visual) in visible)
        {
            if (s.State == StepState.Done)
            {
                Notes.Children.Remove(visual.Head);
                if (visual.StreakTrail is { } trail) Notes.Children.Remove(trail);
                if (visual.Tail is not null) Notes.Children.Remove(visual.Tail);
                retired.Add(s);
                continue;
            }
            double center = s.State == StepState.Holding ? line : lanes.StandardNote(s.Note.Time - now, approach);
            // Per-frame motion only changes render transforms; no layout invalidation.
            visual.Motion.Y = lanes.Present(center) - size / 2;
            StreakArrowTrail.Update(Notes, ref visual.StreakTrail, visual.Head, visual.Motion,
                visual.Lane, effectTier, wallTime, s.Note.Time, lanes.Reverse, streak.Count);
            if (visual.Tail is not null && s.Note.Tail is { } end)
            {
                visual.Tail.Paint(visual.Head, center, lanes.StandardNote(end - now, approach),
                    s.State == StepState.Holding, now, lanes.Reverse, effectTier > 0 ? streak.Count : 0);
            }
        }
        foreach (var step in retired) visible.Remove(step);
    }

    private void SizeNote(NoteVisual visual)
    {
        double size = lanes.ArrowSize;
        visual.Head.Width = visual.Head.Height = size;
        visual.Rotation.Angle = Angles[visual.Lane];
        visual.Rotation.CenterX = visual.Rotation.CenterY = size / 2;
        double left = stageViewport.NoteLeft(visual.Lane);
        Canvas.SetLeft(visual.Head, left);
        visual.StreakTrail?.Resize(size, left);
        if (visual.Tail is { } tail)
        {
            tail.Width = size;
            tail.Height = lanes.Height;
            Canvas.SetLeft(tail, stageViewport.NoteLeft(visual.Lane));
        }
    }

    private void UpdateStageViewport(Size size, bool force = false)
    {
        var viewport = new StageViewport(size.Width, size.Height);
        if (!force && viewport == stageViewport) return;
        stageViewport = viewport;
        BackdropFrame.Width = viewport.Width;
        BackdropFrame.Height = viewport.Height;
        FieldContrast.Width = viewport.BoardWidth;
        FieldContrast.Height = viewport.BoardHeight;
        Canvas.SetLeft(FieldContrast, viewport.BoardLeft);
        Canvas.SetTop(FieldContrast, StageViewport.MarginY);
        SoloScoreRail.Width = viewport.BoardWidth;
        Canvas.SetLeft(SoloScoreRail, viewport.BoardLeft);
        Canvas.SetTop(SoloScoreRail, viewport.ScoreTop);
        PositionHud(LeftHud, viewport.LeftHud);
        PositionHud(RightHud, viewport.RightHud);
        Canvas.SetTop(RightHud, Math.Max(StageViewport.MarginY + 12, viewport.Height - 178));

        lanes = viewport.Lanes with { Reverse = soloOptions.Reverse };
        hitParticles.Width = laneStreak.Width = lanes.Width;
        hitParticles.Height = laneStreak.Height = lanes.Height;
        if (!lanes.Ready) return;
        var hud = PlayfieldReadouts.At(lanes);
        PlaceReadout(SoloJudgment, hud.Judgment);
        PlaceReadout(Combo, hud.Combo);
        PlaceReadout(TimingCue, hud.Timing);
        PlaceReadout(StreakBanner, hud.Milestone);
        double arrowSize = lanes.ArrowSize;
        for (int i = 0; i < 4; i++)
        {
            var target = targets[i];
            target.Width = target.Height = arrowSize;
            target.RenderTransform = new RotateTransform(Angles[i], arrowSize / 2, arrowSize / 2);
            Canvas.SetLeft(target, viewport.NoteLeft(i));
            Canvas.SetTop(target, lanes.Target - arrowSize / 2);
        }
        TargetLine.Width = lanes.Width;
        Canvas.SetTop(TargetLine, lanes.TargetBeam);
        foreach (var visual in visible.Values) SizeNote(visual);

        void PlaceReadout(FrameworkElement item, double top)
        {
            Canvas.SetLeft(item, Math.Max(0, (lanes.Width - item.Width) / 2));
            Canvas.SetTop(item, top);
        }

        void PositionHud(FrameworkElement hud, double x)
        {
            hud.Width = viewport.HudWidth;
            Canvas.SetLeft(hud, x);
            Canvas.SetTop(hud, StageViewport.MarginY + 12);
        }
    }

    private void LightReceptors()
    {
        double now = interfaceClock.Elapsed.TotalSeconds;
        for (int i = 0; i < 4; i++)
        {
            bool lit = keyLane[i] || padLane[i] || now < lightUntil[i];
            if (lit == receptorLit[i]) continue;
            receptorLit[i] = lit;
            ComicArt.Light(targets[i], i, lit);
        }
    }

    private void LaneChanged(int lane, bool pressed)
    {
        if (duoRound) firstDeck.SetPressed(lane, pressed);
        if (pressed) lightUntil[lane] = interfaceClock.Elapsed.TotalSeconds + .11;
        LightReceptors();
        if (lane == 0 && !pressed || lane != 0 && pressed) exitCandidate = false;
        if (!inStage || confirmingExit || stageInputLock || round?.Failed == true) return;
        if (pressed)
        {
            bool matched = started && round is not null && round.Press(lane, JudgeNow());
            if (lane == 0 && !matched && UiMask == Floor.Left)
            {
                exitCandidate = true;
                exitSince = interfaceClock.Elapsed.TotalSeconds;
            }
            if (matched && Feedback.Text.Length == 0 && round?.Failed == false)
            {
                Feedback.Text = "HOLD";
                Feedback.Foreground = Brushes.Aqua;
                feedbackUntil = Clock() + .55;
            }
        }
        else if (started) round?.Release(lane, JudgeNow());
    }

    private static int KeyLane(Key key) => key switch
    {
        Key.Left or Key.A => 0, Key.Down or Key.S => 1, Key.Up or Key.W => 2, Key.Right or Key.D => 3, _ => -1
    };
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (Attract.IsVisible)
        {
            if (!e.IsRepeat) WakeAttract();
            e.Handled = true;
            return;
        }
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        if (mappingShortcuts)
        {
            if (!e.IsRepeat && e.Key == Key.Escape) EndShortcutMapping(false);
            else if (!e.IsRepeat && e.Key == Key.Enter) SkipShortcut();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.M && !e.IsRepeat && (ModifiersOpen || TrackSelectOpen))
        {
            if (ModifiersOpen) CloseModifiers(play: false);
            else OpenModifiers();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.F4 && !e.IsRepeat)
        {
            if (!ScoreOverlay.IsVisible) OpenSongScores();
            else if (scoreEntry is null) CloseScoreScreen(save: false);
            e.Handled = true; return;
        }
        if (e.Key == Key.F6 && TrackSelectOpen && !e.IsRepeat) { ToggleFirstStep(); e.Handled = true; return; }
        if (e.Key == Key.F3 && Menu.IsVisible && !e.IsRepeat) { StartAttract(); e.Handled = true; return; }
        if (e.Key == Key.F2 && TrackSelectOpen && !e.IsRepeat) { ToggleDuo(); e.Handled = true; return; }
        if (e.Key == Key.F11) { ToggleWindow(); e.Handled = true; return; }
        if (e.Key == Key.Q) { Close(); e.Handled = true; return; }
        if (e.Key == Key.Escape)
        {
            if (!e.IsRepeat)
            {
                if (ScoreOverlay.IsVisible) CloseScoreScreen(save: false);
                else if (pairing) EndPairing(false);
                else if (calibratingTiming) calibration.Cancel();
                else if (initialsPlayer >= 0) EndInitials(false);
                else if (calibrating) EndCalibration(false);
                else if (confirmingExit) ResumeStage();
                else if (ModifiersOpen) CloseModifiers(play: false);
                else if (PadOptions.IsVisible) CloseOptions();
                else if (inStage) OpenExitConfirm();
                else if (Results.IsVisible) AdvanceFromResults();
                else if (!Menu.IsVisible) ToMenu();
                else OpenOptions();
            }
            e.Handled = true;
            return;
        }
        if (e.Key is Key.Enter or Key.Space or Key.D1 or Key.NumPad1)
        {
            if (!e.IsRepeat) ActivateSelection();
            e.Handled = true;
            return;
        }
        if (RouteSecondKey(e.Key, true, e.IsRepeat)) { e.Handled = true; return; }
        if ((pairing || RawMapped) && (e.Key is Key.Left or Key.Down or Key.Up or Key.Right))
        { e.Handled = true; return; }
        int lane = KeyLane(e.Key);
        if (lane >= 0)
        {
            if (!e.IsRepeat && keys.Add(e.Key))
            {
                SetKeyboardLane(lane, true);
                RouteMenuPanels();
            }
            e.Handled = true;
            return;
        }
        if (Menu.IsVisible && !ModifiersOpen && !PadOptions.IsVisible && !ScoreOverlay.IsVisible && practice && selectedSong?.IsDemo == false)
        {
            switch (e.Key)
            {
                case Key.OemPlus: case Key.Add: manualBpm = true; estimatedBpm = false; settings.Bpm = Math.Min(300, settings.Bpm + 1); break;
                case Key.OemMinus: case Key.Subtract: manualBpm = true; estimatedBpm = false; settings.Bpm = Math.Max(40, settings.Bpm - 1); break;
                case Key.OemOpenBrackets: manualBeat = true; settings.FirstBeatSeconds = Math.Max(-60, settings.FirstBeatSeconds - .025); break;
                case Key.OemCloseBrackets: manualBeat = true; settings.FirstBeatSeconds = Math.Min(60, settings.FirstBeatSeconds + .025); break;
                default: return;
            }
            RefreshTrackDetails();
            SyncWheel();
            e.Handled = true;
        }
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        if (RouteSecondKey(e.Key, false, false)) { e.Handled = true; return; }
        int lane = KeyLane(e.Key);
        if (lane < 0 || !keys.Remove(e.Key)) return;
        SetKeyboardLane(lane, keys.Any(k => KeyLane(k) == lane));
        if (stageInputLock && UiMask == 0) stageInputLock = false;
        RouteMenuPanels();
        e.Handled = true;
    }

    private void SetKeyboardLane(int lane, bool value)
    {
        bool before = keyLane[lane] || padLane[lane];
        int previous = UiMask;
        keyLane[lane] = value;
        TapCalibration(previous, UiMask);
        if (inStage && before != (value || padLane[lane])) LaneChanged(lane, value || padLane[lane]);
    }

    private void ClearInputs()
    {
        keys.Clear();
        for (int lane = 0; lane < 4; lane++) SetKeyboardLane(lane, false);
    }

    private int KeyboardMask()
    {
        int mask = 0;
        for (int i = 0; i < 4; i++) if (keyLane[i]) mask |= 1 << i;
        return mask;
    }

    private void ApplyControllerMask(int mask)
    {
        int before = UiMask;
        controllerMask = mask;
        TapCalibration(before, UiMask);
        for (int i = 0; i < 4; i++)
        {
            bool pressed = (mask & (1 << i)) != 0;
            if (pressed == padLane[i]) continue;
            padLane[i] = pressed;
            if (inStage && !keyLane[i]) LaneChanged(i, pressed);
        }
        if (stageInputLock && UiMask == 0) stageInputLock = false;
    }

    private void PollPad()
    {
        var xbox = pads.XboxAll();
        var devices = pads.Generic();
        if (pairing)
        {
            ReadPairing(rawKeyboardPads?.Read() ?? []);
            return;
        }
        int mask;
        PadShortcut buttons, secondButtons = PadShortcut.None;
        DeviceFrame? waitingSecond = null;
        if (duo)
        {
            var first = ReadDuoPads(xbox, devices, out secondButtons);
            mask = first?.Directions ?? 0;
            buttons = first?.Buttons ?? PadShortcut.None;
        }
        else
        {
            var x = xbox.FirstOrDefault(x => x.Directions != 0 || x.Start || x.Back);
            int mapped = devices.Where(GenericMapped).Select(GenericMask).FirstOrDefault(m => m != 0);
            int automatic = devices.Where(d => !GenericMapped(d)).Select(GenericMask).FirstOrDefault(m => m != 0);
            var extra = inputMode == DuoInputMode.XInput ? null : devices.FirstOrDefault(d => GenericButtons(d) != PadShortcut.None);
            mask = mapped != 0 ? mapped : x.Directions != 0 ? x.Directions : automatic;
            buttons = extra is not null ? GenericButtons(extra) :
                (x.Start ? PadShortcut.Start : PadShortcut.None) | (x.Back ? PadShortcut.Back : PadShortcut.None);
            if (Menu.IsVisible)
            {
                var frames = PadFrames(xbox, devices, []);
                var discovered = DuoRouting.Pick(frames, inputMode, null, null, swapped);
                if (discovered != currentPair) { currentPair = discovered; UpdateArcadeMenu(); }
                if (currentPair.Read(1, frames) is { } first && currentPair.Read(2, frames) is { } second)
                {
                    mask = first.Directions;
                    buttons = first.Buttons;
                    waitingSecond = second;
                    secondButtons = second.Buttons;
                }
            }
        }
        if (!IsActive) mask = 0;
        var firstEdge = PadShortcutMap.Edges(buttons, ref previousPadButtons);
        var secondEdge = PadShortcutMap.Edges(secondButtons, ref previousSecondPadButtons);
        if (mappingShortcuts)
        {
            if (IsActive) CaptureShortcutButtons(devices);
            return;
        }
        bool unboundButton = (Attract.IsVisible || awaitAttractNeutral) &&
            devices.Any(d => d.Down.Any(code => code <= 32));
        bool joinPressed = waitingSecond is { } waiting &&
            (waiting.Directions != 0 || (waiting.Buttons & PadShortcut.Start) != 0);
        if (joinGate.Update(currentPair, CanJoin && waitingSecond is not null, joinPressed))
        {
            ToggleDuo();
            secondPhysical = waitingSecond!.Directions;
            ApplyControllerMask(mask);
            ResetPadMenus();
            lastActivity = interfaceClock.Elapsed.TotalSeconds;
            return;
        }
        int state = mask | (SecondMask << 4) | ((int)buttons << 8) | ((int)secondButtons << 12) |
            (unboundButton ? 1 << 16 : 0) | (waitingSecond?.Directions > 0 ? 1 << 17 : 0);
        bool neutral = state == 0 && KeyboardMask() == 0 && (!duo || SecondKeyboardMask() == 0);
        if (IsActive && Attract.IsVisible)
        {
            if (neutral) attractArmed = true;
            else if (attractArmed && state != lastActivityMask && state != 0)
            {
                WakeAttract();
                floorMenu.Reset(mask);
                secondMenu.Reset(SecondMask);
            }
            lastActivityMask = state;
            ApplyControllerMask(mask);
            return;
        }
        if (IsActive && awaitAttractNeutral)
        {
            if (neutral)
            {
                awaitAttractNeutral = false;
                floorMenu.Reset(0);
                secondMenu.Reset(0);
            }
            lastActivityMask = state;
            ApplyControllerMask(mask);
            return;
        }
        if (IsActive && state != 0 && state != lastActivityMask) lastActivity = interfaceClock.Elapsed.TotalSeconds;
        lastActivityMask = state;

        if (!IsActive)
        {
            controllerMask = 0;
            for (int i = 0; i < 4; i++) padLane[i] = false;
            floorMenu.Reset(UiMask);
            return;
        }

        if (calibrating)
        {
            PadShortcut cancelButtons = PadShortcut.Back | (calibrateMayCancel ? PadShortcut.Start : PadShortcut.None);
            bool cancel = ((firstEdge | secondEdge) & cancelButtons) != 0;
            CapturePad(devices, cancel);
            return;
        }
        if (Menu.IsVisible && !ModifiersOpen && !PadOptions.IsVisible && !ScoreOverlay.IsVisible && !RawMapped && !calibratingTiming && mask == 0 && UiMask == 0 && buttons == PadShortcut.None && secondButtons == PadShortcut.None)
        {
            var unknown = devices.FirstOrDefault(d => !GenericMapped(d) && d.Down.Any(code => code <= 32));
            if (unknown is not null)
            {
                OpenCalibration(unknown.Slot, automaticStart: true);
                return;
            }
        }

        ApplyControllerMask(mask);
        if (calibratingTiming) { if (((firstEdge | secondEdge) & PadShortcut.Back) != 0) calibration.Cancel(); return; }
        if (RoutePadButtons(firstEdge, 1) || (duo && RoutePadButtons(secondEdge, 2)))
        {
            ResetPadMenus();
            return;
        }
        RouteMenuPanels();
    }

    private void RouteMenuPanels()
    {
        // Keyboard edges arrive as events as well as on the render loop. Feeding both
        // to the same state machine catches quick taps without double-navigation.
        if (!IsActive || pairing || Attract.IsVisible || awaitAttractNeutral || calibratingTiming || calibrating || mappingShortcuts || (inStage && !confirmingExit)) return;
        FloorAction action = floorMenu.Update(UiMask, interfaceClock.Elapsed.TotalSeconds, TrackSelectOpen);
        if (action == FloorAction.Modifiers) OpenModifiers();
        else if (action == FloorAction.Scores) OpenSongScores();
        else if (action == FloorAction.Select) ActivateSelection();
        else if (action == FloorAction.Back) BackSelection();
        else if (action != FloorAction.None)
        {
            int lane = (int)action - (int)FloorAction.Left;
            if (ScoreOverlay.IsVisible) NavigateScoreScreen(lane);
            else if (confirmingExit)
            {
                if (action == FloorAction.Left) ResumeStage();
                else if (action == FloorAction.Right) ToMenu();
            }
            else if (Results.IsVisible && Floor.OpensResultScores(action)) OpenSongScores();
            else if (ModifiersOpen) NavigateModifiers(0, lane);
            else if (PadOptions.IsVisible) NavigateOptions(lane);
            else if (Menu.IsVisible) Navigate(lane);
        }
    }

    private void ActivateSelection()
    {
        if (calibrating || pairing || calibratingTiming) return;
        if (ModifiersOpen) { CloseModifiers(play: true); return; }
        if (ScoreOverlay.IsVisible) { CloseScoreScreen(save: true); return; }
        if (initialsPlayer >= 0) { EndInitials(true); return; }
        if (confirmingExit) ToMenu();
        else if (PadOptions.IsVisible) ChooseOption();
        else if (Results.IsVisible) AdvanceFromResults();
        else if (Menu.IsVisible) BeginRound();
    }

    private void BackSelection(int player = 1)
    {
        if (ModifiersOpen) { CloseModifiers(play: false); return; }
        if (ScoreOverlay.IsVisible) { CloseScoreScreen(save: false); return; }
        if (pairing) { EndPairing(false); return; }
        if (calibratingTiming) { calibration.Cancel(); return; }
        if (initialsPlayer >= 0) { EndInitials(false); return; }
        if (confirmingExit) ResumeStage();
        else if (PadOptions.IsVisible) CloseOptions();
        else if (Results.IsVisible) OpenSongScores(player);
        else if (Menu.IsVisible) OpenOptions();
    }

    private void OpenExitConfirm()
    {
        if (confirmingExit) return;
        confirmingExit = true;
        UpdateComboPlaques();
        UpdatePersonalBestPace();
        ClearHitEffects();
        StageIntro.Visibility = Visibility.Collapsed;
        stageLedResponse.Reset();
        StageLeds.Paint(0, 0, timing.MusicLeds);
        announcer.Stop();
        cabinetSounds.Stop();
        exitCandidate = false;
        if (started)
        {
            player.Pause();
            if (BackdropVideo.IsVisible) BackdropVideo.Pause();
            for (int i = 0; i < 4; i++)
            {
                if ((UiMask & (1 << i)) != 0 && round is { Failed: false } p1) p1.Release(i, JudgeNow());
                if ((SecondMask & (1 << i)) != 0 && secondRound is { Failed: false } p2) p2.Release(i, JudgeNow());
            }
        }
        else preRoll.Stop();
        Countdown.Text = "LEAVE STAGE?";
        Footer.Text = "← RESUME    ·    → TRACK SELECT";
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
    }

    private void ResumeStage()
    {
        confirmingExit = false;
        floorMenu.Reset(UiMask);
        stageInputLock = UiMask != 0;
        secondStageLock = SecondMask != 0;
        secondMenu.Reset(SecondMask);
        Footer.Text = StageControls;
        Countdown.Text = "";
        if (started)
        {
            scrollClock.Reset();
            player.Play();
            if (BackdropVideo.IsVisible) BackdropVideo.Play();
        }
        else if (round is not null) preRoll.Start();
    }

    private void OpenOptions()
    {
        preview.Stop();
        LoadCallouts();
        PadOptions.Visibility = Visibility.Visible;
        PadOptionsTitle.Text = "CABINET OPTIONS";
        PadHelp.Text = "↑ ↓ select   ·   ← → adjust   ·   START / hold → choose   ·   BACK / hold ← back";
        PadOptionList.Visibility = Visibility.Visible;
        UpdateOptions(0);
        floorMenu.Reset(UiMask);
    }

    private void CloseOptions()
    {
        bool wasOpen = PadOptions.IsVisible;
        if (wasOpen) announcer.Stop();
        PadOptions.Visibility = Visibility.Collapsed;
        floorMenu.Reset(UiMask);
        if (wasOpen)
        {
            if (Menu.IsVisible && !Attract.IsVisible) Footer.Text = CurrentMenuControls;
            PreviewSong();
        }
    }

    private void UpdateOptions(int row)
    {
        bool tuning = practice && selectedSong?.IsDemo == false;
        PadOptionList.ItemsSource = new[]
        {
            firstStepShelf ? "All Songs" : "First Step   •   beginner songs",
            "Map USB pad panels",
            $"Background visibility   •   {new[] { "LOW", "BRIGHT", "MAX" }[videoLevel]}",
            tuning ? $"Practice BPM   •   {settings.Bpm:0.##}" : "Practice BPM   •   select an uncharted song",
            tuning ? $"First beat   •   {settings.FirstBeatSeconds:0.000} s" : "First beat   •   select an uncharted song",
            fullScreen ? "Switch to windowed" : "Switch to fullscreen",
            $"Streak effects   •   {(streakEffects ? "ON" : "OFF")}",
            announcer.VolumePercent == 0 ? "Announcer volume   •   OFF" : $"Announcer volume   •   {announcer.VolumePercent}%",
            $"Test announcer   •   {callouts.Count} clip{(callouts.Count == 1 ? "" : "s")}",
            $"Players   •   {(duo ? "2 PLAYER" : "SOLO")}",
            $"2P input   •   {inputs[(int)inputMode]}",
            $"Swap pad assignments   •   {(swapped ? "ON" : "OFF")}",
            "Assign two USB keyboard pads",
            "Calibrate timing",
            $"Timing correction   •   {timing.OffsetMs:+0;-0;0} ms",
            $"Scroll speed   •   {timing.ScrollMultiplier:0.0}×",
            $"Play mode   •   {RunModeLabel}",
            $"P1 initials   •   {initials[0]}",
            $"P2 initials   •   {initials[1]}",
            "Run attract demo now",
            $"Idle attract loop   •   {(attractSettings.Enabled ? "ON" : "OFF")}",
            attractSettings.Volume == 0 ? "Attract volume   •   MUTE" : $"Attract volume   •   {attractSettings.Volume}%",
            "Exit game",
            cabinetSounds.Volume == 0 ? "Cabinet sounds   •   MUTE" : $"Cabinet sounds   •   {cabinetSounds.Volume}%",
            $"Music LED bars   •   {(timing.MusicLeds ? "ON" : "OFF")}",
            $"Hit particles   •   {(timing.HitParticles ? "ON" : "OFF")}",
            "Song high scores",
            "Map pad menu buttons",
            marathon is null ? "End marathon   •   no run active" : "End current marathon"
        };
        PadOptionList.SelectedIndex = row;
        PadOptionList.ScrollIntoView(PadOptionList.SelectedItem);
    }

    private void NavigateOptions(int lane)
    {
        if (initialsPlayer >= 0) { NavigateInitials(lane); return; }
        int row = Math.Max(0, PadOptionList.SelectedIndex);
        if (lane is 1 or 2)
        {
            PadOptionList.SelectedIndex = SongWheelRules.Wrap(row + (lane == 1 ? 1 : -1), PadOptionList.Items.Count);
            PadOptionList.ScrollIntoView(PadOptionList.SelectedItem);
            return;
        }
        int delta = lane == 3 ? 1 : -1;
        if (row == 2)
        {
            videoLevel = Math.Clamp(videoLevel + delta, 0, 2);
            ApplyVideoLevel();
        }
        if (row == 6) streakEffects = delta > 0;
        if (row == 7) SetAnnouncerVolume(announcer.VolumePercent + delta * 5);
        if (row == OptionPlayers && duo != (delta > 0))
        {
            if (MarathonWheelLocked) PadHelp.Text = "End the marathon to change the number of players.";
            else ToggleDuo();
        }
        if (row == OptionInput) inputMode = (DuoInputMode)(((int)inputMode + delta + inputs.Length) % inputs.Length);
        if (row == OptionSwap) swapped = delta > 0;
        if (row == OptionOffset) { timing.OffsetMs = Math.Clamp(timing.OffsetMs + delta * 5, -200, 200); timing.Save(); }
        if (row == OptionSpeed) { timing.ScrollMultiplier = Math.Clamp(Math.Round(timing.ScrollMultiplier + delta * .1, 1), .5, 3); timing.Save(); }
        if (row == OptionSet) CycleRunMode(delta);
        if (row == OptionAttractEnabled) { attractSettings.Enabled = delta > 0; attractSettings.Save(); }
        if (row == OptionHitParticles) SetHitParticles(delta > 0);
        if (row == OptionMusicLeds) SetMusicLeds(delta > 0);
        if (row == OptionCabinetSound) cabinetSounds.SetVolume(cabinetSounds.Volume + delta * 5);
        if (row == OptionAttractVolume) { attractSettings.Volume = Math.Clamp(attractSettings.Volume + delta * 5, 0, 100); attractSettings.Save(); }
        if (practice && selectedSong?.IsDemo == false)
        {
            if (row == 3) { manualBpm = true; estimatedBpm = false; settings.Bpm = Math.Clamp(settings.Bpm + delta, 40, 300); }
            if (row == 4) { manualBeat = true; settings.FirstBeatSeconds = Math.Clamp(settings.FirstBeatSeconds + delta * .025, -60, 60); }
            RefreshTrackDetails();
        }
        UpdateOptions(row);
    }

    private void ChooseOption()
    {
        if (calibrating) return;
        switch (PadOptionList.SelectedIndex)
        {
            case 0:
                CloseOptions();
                ToggleFirstStep();
                break;
            case 1: OpenCalibration(null, automaticStart: false); break;
            case 2: videoLevel = (videoLevel + 1) % 3; ApplyVideoLevel(); UpdateOptions(2); break;
            case 5: ToggleWindow(); UpdateOptions(5); break;
            case 6: streakEffects = !streakEffects; UpdateOptions(6); break;
            case 7: SetAnnouncerVolume(announcer.VolumePercent == 0 ? 75 : 0); UpdateOptions(7); break;
            case 8:
                LoadCallouts();
                UpdateOptions(8);
                if (callouts.Count == 0) PadHelp.Text = "No MP3 callouts found. Add files to Assets/Callouts.";
                else if (announcer.VolumePercent == 0) PadHelp.Text = "The announcer is muted. Turn up Announcer volume first.";
                else
                {
                    PadHelp.Text = "Playing an example from your callout pack.";
                    announcer.Stop(newStage: true);
                    announcer.Play(callouts.Preview());
                }
                break;
            case OptionPlayers:
                if (MarathonWheelLocked) PadHelp.Text = "End the marathon to change the number of players.";
                else ToggleDuo();
                UpdateOptions(OptionPlayers);
                break;
            case OptionInput: inputMode = (DuoInputMode)(((int)inputMode + 1) % inputs.Length); UpdateOptions(OptionInput); break;
            case OptionSwap: swapped = !swapped; UpdateOptions(OptionSwap); break;
            case OptionPair: BeginPairing(); break;
            case OptionCalibrate: BeginTimingCalibration(); break;
            case OptionSet: CycleRunMode(1); UpdateOptions(OptionSet); break;
            case OptionEndMarathon:
                if (marathon is null) { PadHelp.Text = "No marathon is running."; break; }
                EndMarathon(resetDifficulty: true);
                CloseOptions();
                UpdateArcadeMenu();
                ResetSongSelection(armed: true);
                MenuHint.Text = "MARATHON ENDED   /   CHOOSE ANY SONG";
                break;
            case OptionP1Initials: BeginInitials(0); break;
            case OptionP2Initials: BeginInitials(1); break;
            case OptionShowAttract:
                if (arcade is not null || marathon is not null) PadHelp.Text = "Finish or end the current run before running a demo.";
                else StartAttract();
                break;
            case OptionAttractEnabled: attractSettings.Enabled = !attractSettings.Enabled; attractSettings.Save(); UpdateOptions(OptionAttractEnabled); break;
            case OptionAttractVolume: attractSettings.Volume = attractSettings.Volume == 0 ? 30 : 0; attractSettings.Save(); UpdateOptions(OptionAttractVolume); break;
            case OptionQuit: Close(); break;
            case OptionCabinetSound:
                cabinetSounds.SetVolume(cabinetSounds.Volume == 0 ? 35 : 0);
                cabinetSounds.Play(CabinetCue.Wheel);
                UpdateOptions(OptionCabinetSound);
                break;
            case OptionMusicLeds: SetMusicLeds(!timing.MusicLeds); UpdateOptions(OptionMusicLeds); break;
            case OptionHitParticles: SetHitParticles(!timing.HitParticles); UpdateOptions(OptionHitParticles); break;
            case OptionLeaderboard: OpenSongScores(); break;
            case OptionPadShortcuts: BeginShortcutMapping(); break;
        }
    }

    private void ApplyVideoLevel()
    {
        StageSoundtrackVideo.Opacity = BackdropVideo.Opacity = new[] { .50, .94, 1.0 }[videoLevel];
        Backdrop.Opacity = new[] { .42, .82, .96 }[videoLevel];
    }

    private static string AnnouncerProfilePath => IOPath.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacDancegameDemo", "announcer-volume.txt");

    private void LoadAnnouncerVolume()
    {
        try
        {
            if (File.Exists(AnnouncerProfilePath) &&
                int.TryParse(File.ReadAllText(AnnouncerProfilePath), out int level))
                announcer.SetVolume(level);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void SetAnnouncerVolume(int level)
    {
        announcer.SetVolume(level);
        try
        {
            Directory.CreateDirectory(IOPath.GetDirectoryName(AnnouncerProfilePath)!);
            File.WriteAllText(AnnouncerProfilePath, announcer.VolumePercent.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void LoadCallouts()
    {
        try
        {
            string? nearest = null;
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                var full = IOPath.Combine(folder.FullName, "Assets", "Callouts");
                if (!Directory.Exists(full)) continue;
                nearest ??= full;
                // When running from Visual Studio, the source pack is authoritative.
                if (File.Exists(IOPath.Combine(folder.FullName, "pac-dancegame-demo.csproj")))
                {
                    nearest = full;
                    break;
                }
            }
            callouts = new(nearest is null ? [] : Directory.EnumerateFiles(nearest).OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { callouts = new([]); }
    }

    private static string PadProfilePath => IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacDancegameDemo", "pad-bindings.json");

    private void LoadBindings()
    {
        try
        {
            if (File.Exists(PadProfilePath))
                bindings = (JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(PadProfilePath)) ?? new())
                    .Where(p => p.Value is { Length: 4 } && p.Value.Distinct().Count() == 4).ToDictionary();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void OpenCalibration(int? slot, bool automaticStart)
    {
        preview.Stop();
        calibrating = true;
        calibrateMayCancel = !automaticStart;
        PadOptions.Visibility = Visibility.Visible;
        PadOptionList.Visibility = Visibility.Collapsed;
        PadOptionsTitle.Text = "MAP USB DANCE PAD";
        calibrateSlot = slot;
        calibrateKey = null;
        awaitNeutral = true;
        calibrationCodes.Clear();
        calibrationDeadline = interfaceClock.Elapsed.TotalSeconds + 15;
        PadHelp.Text = "Step off the pad to begin. You’ll map LEFT, DOWN, UP, and RIGHT in order.";
        Footer.Text = "STEP ON ONE PANEL AT A TIME   ·   BACK / ESC CANCEL";
        floorMenu.Reset(UiMask);
    }

    private void CapturePad(List<PadRead> devices, bool cancel)
    {
        if (cancel || interfaceClock.Elapsed.TotalSeconds > calibrationDeadline) { EndCalibration(false); return; }
        var d = calibrateSlot is int slot ? devices.FirstOrDefault(p => p.Slot == slot)
            : devices.FirstOrDefault(p => p.Down.Length > 0);
        if (awaitNeutral)
        {
            if (d?.Down.Length > 0) return;
            awaitNeutral = false;
            calibrationDeadline = interfaceClock.Elapsed.TotalSeconds + 15;
            if (calibrationCodes.Count == 4)
            {
                EndCalibration(true);
                return;
            }
            PadHelp.Text = $"Step on {DirectionNames[calibrationCodes.Count]}  ({calibrationCodes.Count + 1} / 4), then step off.";
            return;
        }
        if (d is null || d.Down.Length == 0) return;
        calibrateSlot = d.Slot;
        calibrateKey = SlotKey(d);
        calibrationDeadline = interfaceClock.Elapsed.TotalSeconds + 15;
        int code = d.Down[0]; // independent buttons before POV/axis when both are exposed
        if (calibrationCodes.Contains(code))
            PadHelp.Text = $"That signal is already mapped. Step off and press {DirectionNames[calibrationCodes.Count]} again.";
        else
        {
            calibrationCodes.Add(code);
            PadHelp.Text = "Mapped. Step off the pad.";
        }
        awaitNeutral = true;
    }

    private void EndCalibration(bool save)
    {
        calibrating = false;
        if (save && calibrateKey is not null)
        {
            bindings[calibrateKey] = calibrationCodes.ToArray();
            try
            {
                Directory.CreateDirectory(IOPath.GetDirectoryName(PadProfilePath)!);
                File.WriteAllText(PadProfilePath, JsonSerializer.Serialize(bindings));
                MenuHint.Text = "USB dance pad mapped and saved.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MenuHint.Text = "Pad mapped for this session. Settings could not be saved.";
            }
        }
        CloseOptions();
        Footer.Text = CurrentMenuControls;
    }

    private void Navigate(int lane)
    {
        if (lane is 1 or 2) MoveWheel(lane == 1 ? 1 : -1);
        else if (lane is 0 or 3) MoveChart(1, lane == 0 ? -1 : 1);
    }

    private void CycleBackdrop(double now)
    {
        if (selectedSong is not { } song || StageSoundtrackVideo.Source is not null ||
            (song.VideoPath is not null && !videoFailed) || song.BackgroundImages.Count == 0) return;
        int index = (int)(now / 6) % song.BackgroundImages.Count;
        if (index == lastBackdrop) return;
        lastBackdrop = index;
        Backdrop.Source = ReadImage(song.BackgroundImages[index]);
    }

    private static BitmapImage? ReadImage(string? path, int decodeWidth = 1280)
    {
        if (path is null) return null;
        try
        {
            var result = new BitmapImage();
            result.BeginInit();
            result.UriSource = new Uri(path);
            result.CacheOption = BitmapCacheOption.OnLoad;
            result.DecodePixelWidth = decodeWidth;
            result.EndInit();
            result.Freeze();
            return result;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException) { return null; }
    }

    private void FinishRound()
    {
        if (!inStage || !started || round is null) return;
        settlingResults = true;
        AdvancePlayers(duration);
        round.FinishSong();
        secondRound?.FinishSong();
        ShowResults(round.Failed);
    }

    private static string GradeFor(Round result, bool failed) => failed ? "E" : result.Accuracy switch
    {
        >= .9999 => "AAA", >= .95 => "AA", >= .90 => "A", >= .80 => "B", >= .70 => "C", _ => "D"
    };

    private void ShowResults(bool failed)
    {
        if (round is null) return;
        var result = round;
        var other = duoRound ? secondRound : null;
        bool overallFailed = failed && (other?.Failed ?? true);
        string? chart2 = other is null || charts.Count == 0 ? null : charts[Math.Clamp(player2Index, 0, charts.Count - 1)].Label;
        string firstChart = PlayingChart.Text;
        string recordLine = RecordStage(result, failed, other, firstChart, chart2);
        bool unlockedExtra = arcade is { IsExtraStage: true, Completed: false };
        SetResultsTrack(overallFailed, other is not null, StageIntroTitle.Text);
        StopStage();
        ScreenTitle.Text = "RESULTS";
        ScreenSub.Text = selectedSong?.Name.ToUpperInvariant() ?? "SINGLE PLAY";
        ModeBadge.Text = "JUDGING";
        SetGradeCard(result, failed, first: true, firstChart);
        GradeCard2.Visibility = other is null ? Visibility.Collapsed : Visibility.Visible;
        ResultPlayer2Column.Width = other is null ? new GridLength(0) : new GridLength(4, GridUnitType.Star);
        if (other is not null) SetGradeCard(other, other.Failed, first: false, chart2 ?? "CHART");
        ResultsJudges.Text = recordLine.TrimStart();
        ResultsJudges.Foreground = marathonChampion ? Brushes.Gold : new SolidColorBrush(Color.FromRgb(203, 213, 249));
        marathonAdvanceAt = -1;
        marathonAdvanceShown = -1;
        ResultsContinue.Content = marathonChampion ? "MAX ROUND  ›" : marathon is not null && !marathonFailed ? "RANDOM NEXT  ›"
            : unlockedExtra ? "EXTRA STAGE  ›" : arcade is { Completed: false } ? "NEXT STAGE  ›" : "TRACK SELECT  ›";
        Results.Visibility = Visibility.Visible;
        Footer.Text = ResultsControls;
        bool fullCombo = (!failed && result.CompletedFullCombo) || other is { CompletedFullCombo: true };
        BeginGradeReveal(overallFailed, fullCombo, unlockedExtra);
    }

    private void StopStage()
    {
        inStage = started = confirmingExit = exitCandidate = settlingResults = false;
        UpdateComboPlaques();
        UpdatePersonalBestPace();
        revealStarted = -1;
        stageBeat = null;
        StopStageLeds();
        StageIntro.Visibility = stageMascot.View.Visibility = Visibility.Collapsed;
        cabinetSounds.Stop();
        announcer.Stop();
        floorMenu.Reset(UiMask);
        secondMenu.Reset(SecondMask);
        ClearInputs();
        preRoll.Reset();
        stageOpening = false;
        StageSoundtrackVideo.Source = null;
        StageSoundtrackVideo.Visibility = Visibility.Collapsed;
        player.Close();
        BackdropVideo.Close();
        BackdropVideo.Source = null;
        BackdropVideo.Visibility = Visibility.Collapsed;
        Notes.Children.Clear();
        visible.Clear();
        retired.Clear();
        ClearStreak();
        ClearHitEffects();
        EndArcadeDecks();
        ResetGrooveReactions();
        Stage.Visibility = Visibility.Collapsed;
    }

    private void ToMenu(bool keepSet = false)
    {
        if (!keepSet)
        {
            arcade = null;
            EndMarathon(resetDifficulty: true);
        }
        StopStage();
        ScoreOverlay.Visibility = Visibility.Collapsed;
        qualifyingScores.Clear();
        scoreEntry = null;
        scoreLetters = null;
        CloseOptions();
        Results.Visibility = Visibility.Collapsed;
        Menu.Visibility = Visibility.Visible;
        ScreenTitle.Text = "SELECT MUSIC";
        ScreenSub.Text = "SINGLE PLAY   /   4 PANEL";
        ModeBadge.Text = "FREE PLAY";
        Footer.Text = CurrentMenuControls;
        lastActivity = interfaceClock.Elapsed.TotalSeconds;
        ResetSongSelection();
        UpdateArcadeMenu();
        PreviewSong();
    }

    private void ShowProblem(string message)
    {
        if (SkipMarathonProblem()) return;
        ToMenu();
        MenuHint.Text = message;
    }

    private void ToggleWindow()
    {
        fullScreen = !fullScreen;
        WindowState = WindowState.Normal;
        WindowStyle = fullScreen ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        if (fullScreen) WindowState = WindowState.Maximized;
    }

    private static string MakeDemo()
    {
        string dir = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PacDancegameDemo");
        Directory.CreateDirectory(dir);
        string file = IOPath.Combine(dir, "neon-circuit-v1.wav");
        const int sampleRate = 22050, seconds = 34, dataSize = sampleRate * seconds * 2;
        if (File.Exists(file) && new FileInfo(file).Length == dataSize + 44) return file;
        using var writer = new BinaryWriter(File.Create(file));
        foreach (char c in "RIFF") writer.Write((byte)c);
        writer.Write(36 + dataSize);
        foreach (char c in "WAVEfmt ") writer.Write((byte)c);
        writer.Write(16); writer.Write((short)1); writer.Write((short)1);
        writer.Write(sampleRate); writer.Write(sampleRate * 2); writer.Write((short)2); writer.Write((short)16);
        foreach (char c in "data") writer.Write((byte)c);
        writer.Write(dataSize);
        int[] progression = [0, 3, 7, 5];
        int[] riff = [12, 19, 24, 15, 12, 19, 22, 15];
        var noise = new Random(276);
        for (int i = 0; i < sampleRate * seconds; i++)
        {
            double t = i / (double)sampleRate, b = t % .5, e = t % .25;
            int bar = (int)(t / 2), pulse = (int)(t * 4);
            double f = 55 * Math.Pow(2, progression[bar % 4] / 12d);
            double kick = Math.Sin(Math.Tau * (42 * b + 9 * (1 - Math.Exp(-b * 26)))) * Math.Exp(-b * 26) * .32;
            double hat = (noise.NextDouble() * 2 - 1) * Math.Exp(-e * 57) * ((pulse & 1) == 1 ? .16 : .075);
            double bass = Math.Sin(Math.Tau * f * e) * Math.Exp(-e * 9) * Math.Min(1, e * 110) * .21;
            double lead = Math.Sin(Math.Tau * (f * Math.Pow(2, (riff[pulse % 8] + 12) / 12d)) * e) * Math.Exp(-e * 17)
                          * Math.Min(1, e * 100) * .12;
            double gain = Math.Clamp((seconds - t) * 3, 0, 1);
            writer.Write((short)((kick + hat + bass + lead) * gain * short.MaxValue));
        }
        return file;
    }
}
