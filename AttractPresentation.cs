using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PacDancegameDemo.Models;

namespace PacDancegameDemo;

internal sealed class AttractSettings
{
    public AttractSettings() { }
    public bool Enabled { get; set; } = true;
    public int Volume { get; set; } = 30;

    private static string Profile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PacDancegameDemo", "attract-settings.json");

    public static AttractSettings Load()
    {
        try
        {
            if (File.Exists(Profile) && JsonSerializer.Deserialize<AttractSettings>(File.ReadAllText(Profile)) is { } profile)
            {
                profile.Volume = Math.Clamp(profile.Volume, 0, 100);
                return profile;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Profile)!);
            File.WriteAllText(Profile, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

internal sealed class AttractPresentation
{
    private enum Phase { Off, Lesson, Marquee, Loading, VideoLoading, Analyzing, Seeking, Demo }
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly ScrollClock scroll = new();
    private readonly DuoDeck deck = new(1, "AUTOPLAY DEMO");
    private readonly StageLedBars ledBars = new();
    private readonly SongLedReader ledReader = new();
    private readonly LedResponse ledResponse = new();
    private readonly Canvas canvas = new() { ClipToBounds = true, IsHitTestVisible = false };
    private readonly Grid mediaFrame = new() { ClipToBounds = true };
    private readonly Image soundtrackPicture = new() { Stretch = Stretch.UniformToFill, Opacity = .68, Visibility = Visibility.Collapsed };
    private readonly Image picture = new() { Stretch = Stretch.UniformToFill, Opacity = .44 };
    private readonly TextBlock title = Text(48, Brushes.White);
    private readonly TextBlock detail = Text(18, Brushes.LightSteelBlue);
    private readonly TextBlock song = Text(17, Brushes.White);
    private readonly TextBlock cue = Text(20, Brushes.GreenYellow);
    private readonly Viewbox marquee;
    private readonly AttractLessonView lesson = new() { Visibility = Visibility.Collapsed, Margin = new(8, 6, 8, 43) };
    private readonly AttractLessonCycle lessonCycle = new();
    private AttractCandidate? afterLesson;
    private double lessonStart;
    private readonly CabinetMascot introMascot, danceMascot;
    private MascotBeat? beatMap;
    private readonly Border songPlaque;
    private readonly Border bottom;
    private readonly AttractSettings settings;
    private AttractPlaylist playlist = new([]);
    private readonly bool[] lamps = new bool[4];
    private int index = -1, pictureIndex, mediaIndex;
    private Phase phase;
    private MediaPlayer? music, silentVideo;
    private ImageSource? readyPicture;
    private AttractCandidate? candidate;
    private AttractSegment? segment;
    private AttractAutoplay? autoplay;
    private double deadline, nextPicture, lastPosition, nextVideoSync, marqueeShown;
    public Grid View { get; } = new() { ClipToBounds = true };
    public bool Running => phase != Phase.Off;
    public bool StreakEffects { get; set; } = true;
    public bool HitParticles { get => deck.HitParticles; set => deck.HitParticles = value; }
    public bool MusicLeds { get; set; } = true;

    public AttractPresentation(AttractSettings settings, ImageSource mascot)
    {
        this.settings = settings;
        mediaFrame.Children.Add(picture);
        mediaFrame.Children.Add(soundtrackPicture);
        View.Children.Add(canvas);
        canvas.Children.Add(mediaFrame);
        introMascot = new(mascot, 235, 184);
        introMascot.View.HorizontalAlignment = HorizontalAlignment.Center;
        danceMascot = new(mascot, 143, 112);
        danceMascot.View.Opacity = .72;
        danceMascot.View.Visibility = Visibility.Collapsed;
        canvas.Children.Add(danceMascot.View);
        canvas.Children.Add(deck.View);
        var intro = new StackPanel();
        intro.Children.Add(introMascot.View);
        intro.Children.Add(title);
        intro.Children.Add(detail);
        var sticker = new Border
        {
            Background = ComicArt.Ink, BorderBrush = Brushes.Gold, BorderThickness = new Thickness(4),
            CornerRadius = new CornerRadius(24), Padding = new Thickness(34, 10, 34, 19), Child = intro
        };
        marquee = new Viewbox
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            StretchDirection = StretchDirection.DownOnly, MaxWidth = 740,
            Margin = new Thickness(22, 8, 22, 59), IsHitTestVisible = false, Child = sticker
        };
        View.Children.Add(marquee);
        songPlaque = new Border
        {
            Child = song, Background = Paint(224, 10, 17, 43), BorderBrush = ComicArt.Lane(0),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(14, 7, 14, 7),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(12, 9, 12, 0), IsHitTestVisible = false
        };
        View.Children.Add(songPlaque);
        bottom = new Border
        {
            Child = cue, Background = Paint(236, 10, 18, 41), BorderBrush = Brushes.Gold,
            BorderThickness = new Thickness(2, 1, 2, 1), CornerRadius = new CornerRadius(6), Padding = new Thickness(24, 9, 24, 9),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 8), IsHitTestVisible = false
        };
        cue.Text = "STEP TO START   /   FREE PLAY";
        View.Children.Add(bottom);
        View.Children.Add(ledBars);
        View.Children.Add(lesson);
        View.SizeChanged += (_, e) => Resize(e.NewSize);
    }

    public void Start(IEnumerable<SongItem> tracks)
    {
        Stop();
        playlist = new(tracks);
        index = -1;
        lessonCycle.Reset();
        ShowLesson();
    }

    public void Stop()
    {
        phase = Phase.Off;
        lesson.Visibility = Visibility.Collapsed;
        afterLesson = null;
        CloseMedia();
        playlist = new([]);
    }

    private void ShowLesson(AttractCandidate? next = null)
    {
        CloseMedia();
        phase = Phase.Lesson;
        afterLesson = next;
        lessonStart = clock.Elapsed.TotalSeconds;
        picture.Source = null;
        marquee.Visibility = deck.View.Visibility = songPlaque.Visibility = Visibility.Collapsed;
        lesson.Tick(0);
        lesson.Visibility = Visibility.Visible;
    }

    private void ShowMarquee()
    {
        phase = Phase.Marquee;
        lesson.Visibility = Visibility.Collapsed;
        CloseMedia();
        picture.Source = null;
        marqueeShown = clock.Elapsed.TotalSeconds;
        marquee.Opacity = SystemParameters.ClientAreaAnimation ? 0 : 1;
        marquee.Visibility = Visibility.Visible;
        deck.View.Visibility = songPlaque.Visibility = Visibility.Collapsed;
        title.Text = "STEP TO START";
        detail.Text = index % 2 == 0 ? "LOCAL SOLO OR TWO PLAYER  /  TAP AN ARROW TO ENTER"
            : "NEW HERE? TRY FIRST STEP ON THE SONG WHEEL";
        deadline = clock.Elapsed.TotalSeconds + 4;
    }

    public void Tick()
    {
        double now = clock.Elapsed.TotalSeconds;
        if (phase == Phase.Off) return;
        // A slow breath, not a cabinet strobe.
        bottom.Opacity = SystemParameters.ClientAreaAnimation ? .87 + .13 * (.5 + .5 * Math.Cos(now * Math.Tau / 2.7)) : 1;
        if (marquee.IsVisible)
        {
            introMascot.Draw(now * 1.8);
            marquee.Opacity = SystemParameters.ClientAreaAnimation ? Math.Clamp((now - marqueeShown) / .24, 0, 1) : 1;
        }
        switch (phase)
        {
            case Phase.Lesson:
                double elapsed = now - lessonStart;
                if (elapsed >= AttractLesson.Duration)
                {
                    var next = afterLesson;
                    afterLesson = null;
                    ShowMarquee();
                    if (next is not null) StartCandidate(next);
                    else deadline = now + .6;
                }
                else lesson.Tick(elapsed);
                break;
            case Phase.Marquee:
                if (now >= deadline) OpenNext();
                break;
            case Phase.Loading:
                if (now >= deadline) TrySource();
                break;
            case Phase.VideoLoading:
                if (now >= deadline) RejectCandidate();
                break;
            case Phase.Seeking:
                if (music is not { } ready || segment is not { } cut) { ShowMarquee(); break; }
                double position = ready.Position.TotalSeconds;
                bool videoReady = silentVideo is not { } picturePlayer ||
                    Math.Abs(picturePlayer.Position.TotalSeconds - position) < .4;
                if (position >= cut.Start - .075 && position <= cut.End - .22 && videoReady) BeginDemo(now, position);
                else if (now >= deadline) TrySource();
                break;
            case Phase.Demo:
                if (music is not { } playing || segment is not { } part || autoplay is not { } auto) { ShowMarquee(); break; }
                double at = playing.Position.TotalSeconds;
                if (at >= part.End || now >= deadline) { ShowMarquee(); break; }
                lastPosition = Math.Max(lastPosition, at);
                var lights = ledResponse.Update(ledReader.At(lastPosition), now);
                ledBars.Paint(lights.Bass, lights.Music, MusicLeds);
                ApplyDemoFade(part, lastPosition);
                if (silentVideo is { } alternate && Math.Abs(alternate.Position.TotalSeconds - lastPosition) > .36 &&
                    now >= nextVideoSync)
                {
                    alternate.Position = playing.Position;
                    nextVideoSync = now + 1.2;
                }
                auto.Advance(lastPosition);
                for (int lane = 0; lane < 4; lane++)
                {
                    bool on = auto.Lit(lane, lastPosition);
                    if (on != lamps[lane]) { lamps[lane] = on; deck.SetPressed(lane, on); }
                }
                deck.Render(scroll.Advance(lastPosition, now), 1.75, now);
                danceMascot.View.Visibility = View.ActualWidth >= 480 && !soundtrackPicture.IsVisible
                    ? Visibility.Visible : Visibility.Collapsed;
                if (danceMascot.View.Visibility == Visibility.Visible)
                    danceMascot.Draw(beatMap?.At(lastPosition) ?? lastPosition * 2);
                RefreshPicture(now);
                break;
        }
    }

    private void OpenNext()
    {
        if (playlist.Next() is not { } next)
        {
            detail.Text = "PICK A SONG AND STEP IN";
            deadline = clock.Elapsed.TotalSeconds + 4;
            return;
        }
        if (lessonCycle.Before(next)) ShowLesson(next);
        else StartCandidate(next);
    }

    private void StartCandidate(AttractCandidate next)
    {
        index++;
        candidate = next;
        mediaIndex = 0;
        TrySource();
    }

    private void RejectCandidate()
    {
        if (candidate is { } failed) playlist.Reject(failed);
        ShowMarquee();
        // Keep the marquee visible briefly while rotating away from a bad file.
        deadline = clock.Elapsed.TotalSeconds + .65;
    }

    private void TrySource()
    {
        if (candidate is not { Song: var track } || mediaIndex >= track.PlaybackFiles.Count) { RejectCandidate(); return; }
        string path = track.PlaybackFiles[mediaIndex++];
        CloseAttempt();
        phase = Phase.Loading;
        deadline = clock.Elapsed.TotalSeconds + 5;
        detail.Text = $"NEXT DEMO  /  {track.Name.ToUpperInvariant()}";
        var next = new MediaPlayer { Volume = 0 };
        music = next;
        next.MediaOpened += (_, _) => { if (ReferenceEquals(music, next)) OnAudioOpened(track, next, path); };
        next.MediaFailed += (_, _) =>
        {
            if (!ReferenceEquals(music, next)) return;
            if (phase == Phase.Demo) RejectCandidate();
            else TrySource();
        };
        next.MediaEnded += (_, _) =>
        {
            if (!ReferenceEquals(music, next)) return;
            if (phase == Phase.Demo) ShowMarquee();
            else TrySource();
        };
        if (!SongSoundtrack.Open(next, path) && music == next) TrySource();
    }

    private void OnAudioOpened(SongItem track, MediaPlayer opened, string path)
    {
        if (phase != Phase.Loading) return;
        if (!SongSoundtrack.Usable(opened)) { TrySource(); return; }
        double duration = opened.NaturalDuration.TimeSpan.TotalSeconds;
        readyPicture = SongSoundtrack.Picture(opened);
        if (candidate is not { RequiresVideo: true } || readyPicture is not null)
        {
            PrepareDemo(track, opened, path, duration);
            return;
        }

        // A silent MP4 may use a separate audio file. Confirm its actual video stream
        // before starting the demo, rather than showing an audio-only entry in the video rotation.
        if (track.VideoPath is not { } videoPath || string.Equals(path, videoPath, StringComparison.OrdinalIgnoreCase))
        {
            RejectCandidate();
            return;
        }
        phase = Phase.VideoLoading;
        deadline = clock.Elapsed.TotalSeconds + 5;
        var alternate = new MediaPlayer { IsMuted = true, Volume = 0 };
        silentVideo = alternate;
        alternate.MediaOpened += (_, _) =>
        {
            if (phase != Phase.VideoLoading || !ReferenceEquals(silentVideo, alternate) || !ReferenceEquals(music, opened)) return;
            readyPicture = SongSoundtrack.Picture(alternate);
            if (readyPicture is null || !alternate.NaturalDuration.HasTimeSpan)
            {
                RejectCandidate();
                return;
            }
            PrepareDemo(track, opened, path, Math.Min(duration, alternate.NaturalDuration.TimeSpan.TotalSeconds));
        };
        alternate.MediaFailed += (_, _) => { if (ReferenceEquals(silentVideo, alternate)) RejectCandidate(); };
        alternate.MediaEnded += (_, _) =>
        {
            if (!ReferenceEquals(silentVideo, alternate)) return;
            if (phase == Phase.Demo && lastPosition >= (segment?.End ?? 0) - .45) ShowMarquee();
            else RejectCandidate();
        };
        if (!SongSoundtrack.Open(alternate, videoPath) && silentVideo == alternate) RejectCandidate();
    }

    private async void PrepareDemo(SongItem track, MediaPlayer opened, string path, double duration)
    {
        phase = Phase.Analyzing;
        if (MusicLeds && SystemParameters.ClientAreaAnimation) ledReader.Begin(path, duration);
        var tempo = await SongSoundtrack.TempoFor(track, path, 2);
        if (phase != Phase.Analyzing || music != opened) return;
        AttractPreview standard = default;
        Chart chart = track.BuiltInCharts?[0] ?? (track.IsDemo ? Showcase.Charts[1] : Charts.Practice(1,
            track.ConfiguredBpm ? track.PracticeBpm : tempo?.Bpm ?? track.PracticeBpm,
            track.ConfiguredFirstBeat ? track.FirstBeat : tempo?.FirstBeat ?? track.FirstBeat, duration));
        if (track.ChartPath is { } file)
        {
            try
            {
                string data = File.ReadAllText(file);
                standard = AttractPreview.FromSimfile(data);
                var choices = Charts.ReadSm(data);
                if (choices.Count > 0) chart = choices[choices.Count / 2];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException) { }
        }
        segment = AttractSegment.Select(duration, AttractPreview.ForDemo(track, standard), chart.Steps);
        if (segment is not { } excerpt) { RejectCandidate(); return; }
        beatMap = chart.BeatMap ?? new MascotBeat(chart.Bpm);
        autoplay = new AttractAutoplay(excerpt);
        autoplay.Round.Judged += (judge, hold) => deck.Judged(judge, hold, StreakEffects, clock.Elapsed.TotalSeconds);
        deck.Begin(autoplay.Round, chart.Label);
        song.Text = $"DEMO {index + 1:00}  /  {track.Name.ToUpperInvariant()}";
        phase = Phase.Seeking;
        deadline = clock.Elapsed.TotalSeconds + 2.5;
        var start = TimeSpan.FromSeconds(excerpt.Start);
        opened.Position = start;
        if (silentVideo is { } alternate)
        {
            alternate.Position = start;
            alternate.Play();
        }
        opened.Play();
    }

    private void BeginDemo(double now, double position)
    {
        if (music is null || segment is null || candidate is not { Song: var track }) return;
        phase = Phase.Demo;
        deadline = now + segment.End - position + 1.2;
        nextPicture = now + 5;
        nextVideoSync = now + 1.2;
        pictureIndex = 0;
        lastPosition = Math.Max(segment.Start, position);
        scroll.Reset();
        Array.Clear(lamps);
        marquee.Visibility = Visibility.Collapsed;
        deck.View.Visibility = songPlaque.Visibility = Visibility.Visible;
        soundtrackPicture.Source = readyPicture;
        soundtrackPicture.Visibility = readyPicture is null ? Visibility.Collapsed : Visibility.Visible;
        picture.Source = readyPicture is null ? ImageFor(track.ImagePath ?? track.BackgroundImages.FirstOrDefault()) : null;
        ApplyDemoFade(segment, lastPosition);
    }

    private void ApplyDemoFade(AttractSegment segment, double position)
    {
        double fade = Math.Min(Math.Clamp((position - segment.Start) / .30, 0, 1),
            Math.Clamp((segment.End - position) / .45, 0, 1));
        if (music is not null) music.Volume = settings.Volume / 100d * fade;
        mediaFrame.Opacity = deck.View.Opacity = SystemParameters.ClientAreaAnimation ? fade : 1;
    }

    private void RefreshPicture(double now)
    {
        if (now < nextPicture || soundtrackPicture.IsVisible || candidate is not { Song: var track } || track.BackgroundImages.Count == 0) return;
        picture.Source = ImageFor(track.BackgroundImages[pictureIndex++ % track.BackgroundImages.Count]);
        nextPicture = now + 5;
    }

    private void ResetLeds()
    {
        ledReader.Dispose();
        ledResponse.Reset();
        ledBars.Paint(0, 0, false);
    }

    private void CloseAttempt()
    {
        ResetLeds();
        readyPicture = null;
        soundtrackPicture.Source = null;
        soundtrackPicture.Visibility = Visibility.Collapsed;
        var oldMusic = music;
        var oldVideo = silentVideo;
        music = silentVideo = null;
        if (oldMusic is not null)
        {
            oldMusic.Volume = 0;
            oldMusic.Close();
        }
        oldVideo?.Close();
    }

    private void CloseMedia()
    {
        CloseAttempt();
        danceMascot.View.Visibility = Visibility.Collapsed;
        beatMap = null;
        candidate = null;
        autoplay = null;
        segment = null;
        deck.Clear();
    }

    private void Resize(Size size)
    {
        mediaFrame.Width = size.Width;
        mediaFrame.Height = size.Height;
        double width = Math.Min(820, Math.Max(0, size.Width * .76));
        deck.Resize(width, Math.Max(0, size.Height - 98));
        Canvas.SetLeft(deck.View, (size.Width - width) / 2);
        Canvas.SetTop(deck.View, 49);
        Canvas.SetLeft(danceMascot.View, 6);
        Canvas.SetTop(danceMascot.View, Math.Max(8, size.Height - 166));
        marquee.MaxHeight = Math.Max(0, size.Height - 73);
        marquee.MaxWidth = Math.Max(0, Math.Min(740, size.Width - 48));
        detail.MaxWidth = 615;
        song.MaxWidth = Math.Max(0, size.Width - 68);
        song.TextTrimming = TextTrimming.CharacterEllipsis;
    }

    private static TextBlock Text(double size, Brush color)
    {
        var label = new TextBlock
        {
            FontSize = size, Foreground = color, TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        ComicArt.Lettering(label);
        return label;
    }

    private static Brush Paint(byte a, byte r, byte g, byte b) => new SolidColorBrush(Color.FromArgb(a, r, g, b));

    private static BitmapImage? ImageFor(string? path)
    {
        if (path is null) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 1280;
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException) { return null; }
    }
}
