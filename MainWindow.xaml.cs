using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using PacDancegameDemo.Models;
using IOPath = System.IO.Path;

namespace PacDancegameDemo;

public partial class MainWindow : Window
{
    private const string MenuControls = "↑ ↓  TRACK     ← →  CHART     ENTER / START  PLAY     F11  WINDOW     Q  EXIT";
    private const string StageControls = "← ↓ ↑ →  STEP     HOLD UNTIL THE TAIL     ESC / BACK  TRACK SELECT";
    private const string ResultsControls = "ENTER / START  TRACK SELECT     ESC / BACK  TRACK SELECT";
    private static readonly string[] PracticeNames = ["Basic", "Difficult", "Expert"];
    private static readonly Color[] LaneColors = [
        Color.FromRgb(80, 230, 255), Color.FromRgb(119, 159, 255),
        Color.FromRgb(190, 119, 255), Color.FromRgb(255, 88, 187)];
    private static readonly double[] Angles = [-90, 180, 0, 90];
    private static readonly Geometry Arrow = Geometry.Parse("M 50,4 L 97,48 75,48 75,85 50,98 25,85 25,48 3,48 Z");
    // XInput also maps X/A/Y/B to left/down/up/right for simultaneous opposite steps.
    private static readonly ushort[] FaceAndDpad = [0x4004, 0x1002, 0x8001, 0x2008];

    private readonly MediaPlayer player = new();
    private readonly MediaPlayer preview = new();
    private readonly Stopwatch preRoll = new();
    private readonly HashSet<Key> keys = new();
    private readonly bool[] keyLane = new bool[4], padLane = new bool[4];
    private readonly Dictionary<PlayStep, (System.Windows.Shapes.Path Head, Rectangle? Tail)> visible = new();
    private readonly System.Windows.Shapes.Path[] targets = new System.Windows.Shapes.Path[4];
    private SongItem? selectedSong;
    private IReadOnlyList<Chart> charts = [];
    private Round? round;
    private bool practice, inStage, started, initializing, fullScreen = true;
    private double duration, feedbackUntil, approach, lastBackdrop = -1;
    private int nextVisible;
    private ushort previousPad;
    private PlaylistSettings settings = new();

    private sealed class PlaylistSettings
    {
        public PlaylistSettings() { }
        public double Bpm { get; set; } = 120;
        public double FirstBeatSeconds { get; set; }
    }

    public MainWindow()
    {
        InitializeComponent();
        Footer.Text = MenuControls;
        for (int i = 0; i < 4; i++)
        {
            targets[i] = NewArrow(i, receptor: true);
            Receptors.Children.Add(targets[i]);
        }
        SongList.SelectionChanged += (_, _) => SelectTrack();
        DifficultyList.SelectionChanged += (_, _) => RefreshTrackDetails();
        Field.SizeChanged += (_, _) => PlaceReceptors();
        player.MediaOpened += (_, _) => PrepareRound();
        player.MediaFailed += (_, _) => { if (inStage) ShowProblem("This audio file couldn't be played. Try an MP3 or PCM WAV."); };
        player.MediaEnded += (_, _) => FinishRound();
        BackdropVideo.MediaEnded += (_, _) =>
        {
            if (!inStage) return;
            BackdropVideo.Position = TimeSpan.Zero;
            BackdropVideo.Play();
        };
        Loaded += (_, _) => { LoadTracks(); CompositionTarget.Rendering += Render; Activate(); Focus(); };
        Deactivated += (_, _) => ClearInputs();
        Closed += (_, _) =>
        {
            CompositionTarget.Rendering -= Render;
            inStage = false;
            player.Close();
            preview.Close();
            BackdropVideo.Close();
        };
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
        try
        {
            songs.Insert(0, new SongItem { Name = "Neon Circuit", FilePath = MakeDemo(), IsDemo = true, FirstBeat = 2 });
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        SongList.ItemsSource = songs;
        SongList.SelectedIndex = songs.Count > 1 ? 1 : songs.Count - 1;
        if (songs.Count == 0)
        {
            StartButton.IsEnabled = false;
            MenuHint.Text = "Add an MP3 or WAV to Assets/Songs and relaunch.";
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
        if (audio is null) return null;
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
            Name = IOPath.GetFileNameWithoutExtension(audio), FilePath = audio, ImagePath = title,
            ChartPath = sm, VideoPath = files.FirstOrDefault(f => IOPath.GetExtension(f).Equals(".mp4", StringComparison.OrdinalIgnoreCase)),
            BackgroundImages = files.Where(f => Picture(f) && f != title).ToList(),
            PracticeBpm = double.IsFinite(config.Bpm) ? Math.Clamp(config.Bpm, 40, 300) : 120,
            FirstBeat = double.IsFinite(config.FirstBeatSeconds) ? Math.Clamp(config.FirstBeatSeconds, -60, 60) : 0
        };
    }

    private void SelectTrack()
    {
        if (SongList.SelectedItem is not SongItem song || inStage) return;
        selectedSong = song;
        TrackTitle.Text = song.Name;
        Cover.Source = ReadImage(song.ImagePath);
        practice = song.ChartPath is null;
        settings = new() { Bpm = song.PracticeBpm, FirstBeatSeconds = song.FirstBeat };
        initializing = true;
        try
        {
            charts = practice
                ? PracticeNames.Select(n => new Chart(n, 0, settings.Bpm, [])).ToArray()
                : Charts.ReadSm(File.ReadAllText(song.ChartPath!));
            DifficultyList.ItemsSource = charts;
            DifficultyList.SelectedIndex = practice ? 1 : 0;
            StartButton.IsEnabled = true;
            MenuHint.Text = practice && !song.IsDemo ? "+ / −  BPM   •   [ / ]  FIRST BEAT (25 ms)" : "STEP ON THE BEAT";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            charts = [];
            DifficultyList.ItemsSource = charts;
            StartButton.IsEnabled = false;
            MenuHint.Text = ex.Message;
        }
        finally { initializing = false; }
        RefreshTrackDetails();
        PreviewSong();
    }

    private void RefreshTrackDetails()
    {
        if (initializing || selectedSong is null) return;
        TrackDetails.Text = selectedSong.IsDemo ? "INCLUDED DEMO   /   120 BPM"
            : practice ? $"PRACTICE   /   {settings.Bpm:0.##} BPM   /   FIRST BEAT {settings.FirstBeatSeconds:0.000} s"
            : DifficultyList.SelectedItem is Chart chart ? $"STEP CHART   /   STARTS AT {chart.Bpm:0.##} BPM   /   {chart.Steps.Count} NOTES"
            : "CHART UNAVAILABLE";
    }

    private void PreviewSong()
    {
        preview.Close();
        if (selectedSong is null || selectedSong.IsDemo || !Menu.IsVisible) return;
        preview.Volume = .35;
        preview.Open(new Uri(selectedSong.FilePath));
        preview.Play();
    }

    private void OnStartClick(object sender, RoutedEventArgs e) => BeginRound();
    private void OnBackClick(object sender, RoutedEventArgs e) => ToMenu();

    private void BeginRound()
    {
        if (inStage || Results.IsVisible || selectedSong is null || DifficultyList.SelectedItem is not Chart) return;
        preview.Close();
        round = null;
        started = false;
        preRoll.Reset();
        inStage = true;
        nextVisible = 0;
        feedbackUntil = 0;
        lastBackdrop = -1;
        visible.Clear();
        Notes.Children.Clear();
        Menu.Visibility = Visibility.Collapsed;
        Stage.Visibility = Visibility.Visible;
        Footer.Text = StageControls;
        PlayingTitle.Text = selectedSong.Name;
        PlayingChart.Text = ((Chart)DifficultyList.SelectedItem).Label;
        Score.Text = "0000000";
        Combo.Text = Feedback.Text = "";
        Countdown.Text = "LOADING";
        TrackProgress.Value = 0;
        Groove.Value = .65;
        Backdrop.Source = ReadImage(selectedSong.ImagePath);
        player.Open(new Uri(selectedSong.FilePath));
        PlaceReceptors();
    }

    private void PrepareRound()
    {
        if (!inStage || round is not null || DifficultyList.SelectedItem is not Chart chart || !player.NaturalDuration.HasTimeSpan) return;
        duration = player.NaturalDuration.TimeSpan.TotalSeconds;
        if (practice)
            chart = Charts.Practice(Math.Max(0, DifficultyList.SelectedIndex), settings.Bpm, settings.FirstBeatSeconds, duration);
        var playable = chart.Steps.Where(n => n.Time >= 0 && n.Time < duration && (n.Tail is null || n.Tail <= duration)).ToArray();
        if (playable.Length == 0) { ShowProblem("There are no playable notes within the audio. Check the chart offset or track length."); return; }
        approach = DifficultyList.SelectedIndex switch { 0 => 2.1, 1 => 1.75, _ => 1.55 };
        round = new Round(playable);
        round.Judged += ShowJudgement;
        preRoll.Restart();
    }

    private void Render(object? sender, EventArgs e)
    {
        PollPad();
        if (!inStage || round is null) return;
        if (!started && preRoll.Elapsed.TotalSeconds >= 3)
        {
            Countdown.Text = "";
            started = true;
            player.Play();
            if (selectedSong?.VideoPath is { } video)
            {
                BackdropVideo.Visibility = Visibility.Visible;
                BackdropVideo.Source = new Uri(video);
                BackdropVideo.Play();
            }
        }

        double now = Clock();
        if (!started) Countdown.Text = Math.Max(1, Math.Ceiling(-now)).ToString("0");
        else
        {
            round.Advance(now);
            if (round.Failed) { ShowResults(true); return; }
            if (feedbackUntil > 0 && now > feedbackUntil) { Feedback.Text = ""; feedbackUntil = 0; }
            TrackProgress.Value = Math.Clamp(now / duration, 0, 1);
            CycleBackdrop(now);
        }
        DrawNotes(now);
    }

    private double Clock() => started ? player.Position.TotalSeconds : preRoll.Elapsed.TotalSeconds - 3;

    private void ShowJudgement(Judge judge, bool hold)
    {
        if (round is null) return;
        Feedback.Text = hold ? "HOLD OK" : judge.ToString().ToUpperInvariant();
        Feedback.Foreground = judge switch
        {
            Judge.Marvelous => Brushes.Aqua, Judge.Perfect => Brushes.Gold, Judge.Great => Brushes.SpringGreen,
            Judge.Good => Brushes.LightSkyBlue, _ => Brushes.HotPink
        };
        Combo.Text = round.Combo >= 2 ? $"{round.Combo} COMBO" : "";
        Score.Text = round.Score.ToString("0000000");
        Groove.Value = round.Life;
        Groove.Foreground = round.Life < .25 ? Brushes.HotPink : Brushes.MediumSpringGreen;
        feedbackUntil = Clock() + .65;
    }

    private void DrawNotes(double now)
    {
        if (round is null || Notes.ActualWidth <= 0 || Notes.ActualHeight <= 80) return;
        while (nextVisible < round.Steps.Count && round.Steps[nextVisible].Note.Time <= now + approach)
        {
            var step = round.Steps[nextVisible++];
            if (step.State == StepState.Done) continue;
            var head = NewArrow(step.Note.Lane, receptor: false);
            Rectangle? tail = null;
            if (step.Note.Tail is not null)
            {
                tail = new Rectangle { RadiusX = 7, RadiusY = 7, Fill = new SolidColorBrush(LaneColors[step.Note.Lane]) { Opacity = .63 } };
                Notes.Children.Add(tail);
            }
            Notes.Children.Add(head);
            visible.Add(step, (head, tail));
        }
        double size = SizeFor(Notes.ActualWidth);
        double line = LineY(Notes.ActualHeight);
        double speed = (Notes.ActualHeight - line + size / 2) / approach;
        foreach (var (s, visual) in visible.ToArray())
        {
            if (s.State == StepState.Done)
            {
                Notes.Children.Remove(visual.Head);
                if (visual.Tail is not null) Notes.Children.Remove(visual.Tail);
                visible.Remove(s);
                continue;
            }
            double center = s.State == StepState.Holding ? line : line + (s.Note.Time - now) * speed;
            double x = LaneCenter(s.Note.Lane, Notes.ActualWidth);
            Place(visual.Head, s.Note.Lane, x, center, size);
            if (visual.Tail is { } tail && s.Note.Tail is { } end)
            {
                tail.Width = size * .34;
                double bottom = Math.Min(Notes.ActualHeight + size, line + (end - now) * speed);
                tail.Height = Math.Max(0, bottom - center);
                Canvas.SetLeft(tail, x - tail.Width / 2);
                Canvas.SetTop(tail, center);
            }
        }
    }

    private static double SizeFor(double width) => Math.Clamp(width / 4 - 15, 25, 76);
    private static double LineY(double height) => Math.Clamp(height * .13, 45, 81);
    private static double LaneCenter(int lane, double width) => (lane + .5) * width / 4;

    private static System.Windows.Shapes.Path NewArrow(int lane, bool receptor)
    {
        Color color = LaneColors[lane];
        return new()
        {
            Data = Arrow, Stretch = Stretch.Fill,
            Stroke = new SolidColorBrush(receptor ? color : Colors.White), StrokeThickness = receptor ? 2.5 : 2,
            Fill = receptor ? new SolidColorBrush(Color.FromArgb(210, 10, 18, 39))
                : new LinearGradientBrush(Colors.White, color, 72),
            Effect = receptor ? null : new DropShadowEffect { Color = color, BlurRadius = 10, ShadowDepth = 0, Opacity = .65 }
        };
    }

    private static void Place(System.Windows.Shapes.Path p, int lane, double x, double y, double size)
    {
        if (p.Width != size)
        {
            p.Width = p.Height = size;
            p.RenderTransform = new RotateTransform(Angles[lane], size / 2, size / 2);
        }
        Canvas.SetLeft(p, x - size / 2);
        Canvas.SetTop(p, y - size / 2);
    }

    private void PlaceReceptors()
    {
        for (int i = 0; i < 4; i++)
            Place(targets[i], i, LaneCenter(i, Receptors.ActualWidth), LineY(Receptors.ActualHeight), SizeFor(Receptors.ActualWidth));
    }

    private void LaneChanged(int lane, bool pressed)
    {
        targets[lane].Fill = pressed ? new SolidColorBrush(Color.FromArgb(135, LaneColors[lane].R, LaneColors[lane].G, LaneColors[lane].B))
            : new SolidColorBrush(Color.FromArgb(210, 10, 18, 39));
        if (!started || !inStage || round is null) return;
        if (pressed)
        {
            if (round.Press(lane, Clock()) && Feedback.Text.Length == 0 && !round.Failed) Feedback.Text = "HOLD";
        }
        else round.Release(lane, Clock());
    }

    private static int KeyLane(Key key) => key switch
    {
        Key.Left or Key.A => 0, Key.Down or Key.S => 1, Key.Up or Key.W => 2, Key.Right or Key.D => 3, _ => -1
    };
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11) { ToggleWindow(); e.Handled = true; return; }
        if (e.Key == Key.Q) { Close(); e.Handled = true; return; }
        if (e.Key == Key.Escape) { if (!Menu.IsVisible) ToMenu(); e.Handled = true; return; }
        if (e.Key is Key.Enter or Key.Space or Key.D1 or Key.NumPad1)
        {
            if (!e.IsRepeat) ActivateSelection();
            e.Handled = true;
            return;
        }
        int lane = KeyLane(e.Key);
        if (lane >= 0)
        {
            if (!inStage && Menu.IsVisible) Navigate(lane);
            else if (inStage && !e.IsRepeat && keys.Add(e.Key)) SetKeyboardLane(lane, true);
            e.Handled = true;
            return;
        }
        if (Menu.IsVisible && practice && selectedSong?.IsDemo == false)
        {
            switch (e.Key)
            {
                case Key.OemPlus: case Key.Add: settings.Bpm = Math.Min(300, settings.Bpm + 1); break;
                case Key.OemMinus: case Key.Subtract: settings.Bpm = Math.Max(40, settings.Bpm - 1); break;
                case Key.OemOpenBrackets: settings.FirstBeatSeconds = Math.Max(-60, settings.FirstBeatSeconds - .025); break;
                case Key.OemCloseBrackets: settings.FirstBeatSeconds = Math.Min(60, settings.FirstBeatSeconds + .025); break;
                default: return;
            }
            RefreshTrackDetails();
            e.Handled = true;
        }
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        int lane = KeyLane(e.Key);
        if (lane < 0 || !keys.Remove(e.Key)) return;
        SetKeyboardLane(lane, keys.Any(k => KeyLane(k) == lane));
        e.Handled = true;
    }

    private void SetKeyboardLane(int lane, bool value)
    {
        bool before = keyLane[lane] || padLane[lane];
        keyLane[lane] = value;
        if (before != (value || padLane[lane])) LaneChanged(lane, value || padLane[lane]);
    }

    private void ClearInputs()
    {
        keys.Clear();
        for (int lane = 0; lane < 4; lane++) SetKeyboardLane(lane, false);
    }

    private void PollPad()
    {
        ushort current = Pad.Buttons();
        int rising = current & ~previousPad;
        previousPad = current;
        bool wasStage = inStage;
        for (int i = 0; i < 4; i++)
        {
            bool pressed = (current & FaceAndDpad[i]) != 0;
            if (pressed == padLane[i]) continue;
            padLane[i] = pressed;
            if (wasStage && !keyLane[i]) LaneChanged(i, pressed);
            else if (pressed && Menu.IsVisible && (rising & 0x000F & FaceAndDpad[i]) != 0) Navigate(i);
        }
        if ((rising & 0x0020) != 0 && !Menu.IsVisible) ToMenu();
        else if ((rising & 0x0010) != 0) ActivateSelection();
    }

    private void ActivateSelection()
    {
        if (Results.IsVisible) ToMenu();
        else if (Menu.IsVisible) BeginRound();
    }

    private void Navigate(int lane)
    {
        if (lane is 1 or 2 && SongList.Items.Count > 0)
        {
            SongList.SelectedIndex = (SongList.SelectedIndex + (lane == 1 ? 1 : SongList.Items.Count - 1)) % SongList.Items.Count;
            SongList.ScrollIntoView(SongList.SelectedItem);
        }
        else if (lane is 0 or 3 && charts.Count > 0)
            DifficultyList.SelectedIndex = Math.Clamp(DifficultyList.SelectedIndex + (lane == 0 ? -1 : 1), 0, charts.Count - 1);
    }

    private void CycleBackdrop(double now)
    {
        if (selectedSong is not { } song || song.VideoPath is not null || song.BackgroundImages.Count == 0) return;
        int index = (int)(now / 6) % song.BackgroundImages.Count;
        if (index == lastBackdrop) return;
        lastBackdrop = index;
        Backdrop.Source = ReadImage(song.BackgroundImages[index]);
    }

    private static BitmapImage? ReadImage(string? path)
    {
        if (path is null) return null;
        try
        {
            var result = new BitmapImage();
            result.BeginInit();
            result.UriSource = new Uri(path);
            result.CacheOption = BitmapCacheOption.OnLoad;
            result.DecodePixelWidth = 1280;
            result.EndInit();
            result.Freeze();
            return result;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException) { return null; }
    }

    private void FinishRound()
    {
        if (!inStage || !started || round is null) return;
        round.Advance(duration);
        round.FinishSong();
        ShowResults(round.Failed);
    }

    private void ShowResults(bool failed)
    {
        if (round is null) return;
        var result = round;
        StopStage();
        ResultsTitle.Text = failed ? "STAGE FAILED" : "STAGE CLEAR";
        Grade.Text = failed ? "E" : result.Accuracy switch { >= .9999 => "AAA", >= .95 => "AA", >= .90 => "A", >= .80 => "B", >= .70 => "C", _ => "D" };
        ResultsScore.Text = $"{result.Score:0000000}   /   {result.Accuracy:P1} ACCURACY";
        int[] c = result.Counts;
        ResultsJudges.Text = $"MARVELOUS {c[0]}  ·  PERFECT {c[1]}  ·  GREAT {c[2]}  ·  GOOD {c[3]}  ·  MISS {c[4]}\nHOLD OK {result.Holds}  ·  MAX COMBO {result.BestCombo}";
        Results.Visibility = Visibility.Visible;
        Footer.Text = ResultsControls;
    }

    private void StopStage()
    {
        inStage = started = false;
        ClearInputs();
        preRoll.Reset();
        player.Close();
        BackdropVideo.Close();
        BackdropVideo.Source = null;
        BackdropVideo.Visibility = Visibility.Collapsed;
        Notes.Children.Clear();
        visible.Clear();
        Stage.Visibility = Visibility.Collapsed;
    }

    private void ToMenu()
    {
        StopStage();
        Results.Visibility = Visibility.Collapsed;
        Menu.Visibility = Visibility.Visible;
        Footer.Text = MenuControls;
        PreviewSong();
    }

    private void ShowProblem(string message)
    {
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
