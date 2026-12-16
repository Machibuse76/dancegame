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
    private enum Phase { Off, Marquee, Loading, Analyzing, Seeking, Demo }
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
    private readonly MediaElement video = new()
    {
        Stretch = Stretch.UniformToFill, IsMuted = true, Opacity = .68, Visibility = Visibility.Collapsed,
        LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual
    };
    private readonly TextBlock title = Text(48, Brushes.White);
    private readonly TextBlock detail = Text(18, Brushes.LightSteelBlue);
    private readonly TextBlock song = Text(17, Brushes.White);
    private readonly TextBlock cue = Text(20, Brushes.GreenYellow);
    private readonly Viewbox marquee;
    private readonly CabinetMascot introMascot, danceMascot;
    private MascotBeat? beatMap;
    private readonly Border songPlaque;
    private readonly Border bottom;
    private readonly AttractSettings settings;
    private IReadOnlyList<SongItem> playlist = [];
    private readonly bool[] lamps = new bool[4];
    private int index = -1, pictureIndex, mediaIndex;
    private Phase phase;
    private MediaPlayer? music;
    private SongItem? candidate;
    private AttractSegment? segment;
    private AttractAutoplay? autoplay;
    private double deadline, nextPicture, lastPosition;
    public Grid View { get; } = new() { ClipToBounds = true };
    public bool Running => phase != Phase.Off;
    public bool StreakEffects { get; set; } = true;
    public bool MusicLeds { get; set; } = true;

    public AttractPresentation(AttractSettings settings, ImageSource mascot)
    {
        this.settings = settings;
        mediaFrame.Children.Add(picture);
        mediaFrame.Children.Add(soundtrackPicture);
        mediaFrame.Children.Add(video);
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
        View.SizeChanged += (_, e) => Resize(e.NewSize);
        video.MediaOpened += (_, _) =>
        {
            if (phase is not Phase.Demo || music is null || candidate?.VideoPath is null) return;
            video.Position = music.Position;
            video.Play();
        };
        video.MediaFailed += (_, _) => { video.Visibility = Visibility.Collapsed; };
        video.MediaEnded += (_, _) => { video.Visibility = Visibility.Collapsed; };
    }

    public void Start(IEnumerable<SongItem> tracks)
    {
        Stop();
        playlist = tracks.ToArray();
        index = -1;
        ShowMarquee();
    }

    public void Stop()
    {
        phase = Phase.Off;
        CloseMedia();
        playlist = [];
    }

    private void ShowMarquee()
    {
        phase = Phase.Marquee;
        CloseMedia();
        picture.Source = null;
        marquee.Visibility = Visibility.Visible;
        deck.View.Visibility = songPlaque.Visibility = Visibility.Collapsed;
        title.Text = "STEP TO START";
        detail.Text = index % 2 == 0 ? "LOCAL SOLO OR TWO PLAYER  /  TAP AN ARROW TO ENTER"
            : "WARM UP ON BASIC  /  PICK A SONG AND A CHART";
        deadline = clock.Elapsed.TotalSeconds + 4;
    }

    public void Tick()
    {
        double now = clock.Elapsed.TotalSeconds;
        if (phase == Phase.Off) return;
        // A slow breath, not a cabinet strobe.
        bottom.Opacity = SystemParameters.ClientAreaAnimation ? .87 + .13 * (.5 + .5 * Math.Cos(now * Math.Tau / 2.7)) : 1;
        if (marquee.IsVisible) introMascot.Draw(now * 1.8);
        switch (phase)
        {
            case Phase.Marquee:
                if (now >= deadline) OpenNext();
                break;
            case Phase.Loading:
                if (now >= deadline) TrySource();
                break;
            case Phase.Seeking:
                if (music is not { } ready || segment is not { } cut) { ShowMarquee(); break; }
                double position = ready.Position.TotalSeconds;
                if (position >= cut.Start - .075 && position <= cut.End - .22) BeginDemo(now, position);
                else if (now >= deadline) TrySource();
                break;
            case Phase.Demo:
                if (music is not { } playing || segment is not { } part || autoplay is not { } auto) { ShowMarquee(); break; }
                double at = playing.Position.TotalSeconds;
                if (at >= part.End || now >= deadline) { ShowMarquee(); break; }
                lastPosition = Math.Max(lastPosition, at);
                var lights = ledResponse.Update(ledReader.At(lastPosition), now);
                ledBars.Paint(lights.Bass, lights.Music, MusicLeds);
                double fade = Math.Min(Math.Clamp((lastPosition - part.Start) / .18, 0, 1),
                    Math.Clamp((part.End - lastPosition) / .35, 0, 1));
                playing.Volume = settings.Volume / 100d * fade;
                auto.Advance(lastPosition);
                for (int lane = 0; lane < 4; lane++)
                {
                    bool on = auto.Lit(lane, lastPosition);
                    if (on != lamps[lane]) { lamps[lane] = on; deck.SetPressed(lane, on); }
                }
                deck.Render(scroll.Advance(lastPosition, now), 1.75, now);
                danceMascot.View.Visibility = View.ActualWidth >= 480 && !video.IsVisible && !soundtrackPicture.IsVisible
                    ? Visibility.Visible : Visibility.Collapsed;
                if (danceMascot.View.Visibility == Visibility.Visible)
                    danceMascot.Draw(beatMap?.At(lastPosition) ?? lastPosition * 2);
                RefreshPicture(now);
                break;
        }
    }

    private void OpenNext()
    {
        if (playlist.Count == 0) { deadline = clock.Elapsed.TotalSeconds + 4; return; }
        index = (index + 1) % playlist.Count;
        var track = playlist[index];
        candidate = track;
        mediaIndex = 0;
        TrySource();
    }

    private void TrySource()
    {
        if (candidate is not { } track || mediaIndex >= track.PlaybackFiles.Count) { ShowMarquee(); return; }
        string path = track.PlaybackFiles[mediaIndex++];
        var old = music;
        music = null;
        if (old is not null) { old.Volume = 0; old.Close(); }
        ResetLeds();
        phase = Phase.Loading;
        deadline = clock.Elapsed.TotalSeconds + 5;
        detail.Text = $"NEXT DEMO  /  {track.Name.ToUpperInvariant()}";
        var next = new MediaPlayer { Volume = 0 };
        music = next;
        next.MediaOpened += (_, _) => { if (ReferenceEquals(music, next)) OnOpened(track, next, path); };
        next.MediaFailed += (_, _) => { if (ReferenceEquals(music, next)) TrySource(); };
        next.MediaEnded += (_, _) =>
        {
            if (!ReferenceEquals(music, next)) return;
            if (phase is Phase.Loading or Phase.Seeking) TrySource();
            else ShowMarquee();
        };
        if (!SongSoundtrack.Open(next, path))
        {
            if (music == next) TrySource();
        }
    }

    private async void OnOpened(SongItem track, MediaPlayer opened, string path)
    {
        if (phase != Phase.Loading) return;
        if (!SongSoundtrack.Usable(opened)) { TrySource(); return; }
        phase = Phase.Analyzing;
        double duration = opened.NaturalDuration.TimeSpan.TotalSeconds;
        if (MusicLeds && SystemParameters.ClientAreaAnimation) ledReader.Begin(path, duration);
        var tempo = await SongSoundtrack.TempoFor(track, path, 2);
        if (phase != Phase.Analyzing || music != opened) return;
        AttractPreview standard = default;
        Chart chart = track.IsDemo ? Showcase.Charts[1] : Charts.Practice(1,
            track.ConfiguredBpm ? track.PracticeBpm : tempo?.Bpm ?? track.PracticeBpm,
            track.ConfiguredFirstBeat ? track.FirstBeat : tempo?.FirstBeat ?? track.FirstBeat, duration);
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
        var preview = new AttractPreview(track.PreviewStart ?? standard.Start, track.PreviewLength ?? standard.Length);
        segment = AttractSegment.Select(duration, preview, chart.Steps);
        if (segment is not { } excerpt) { ShowMarquee(); return; }
        beatMap = chart.BeatMap ?? new MascotBeat(chart.Bpm);
        autoplay = new AttractAutoplay(excerpt);
        autoplay.Round.Judged += (judge, hold) => deck.Judged(judge, hold, StreakEffects, clock.Elapsed.TotalSeconds);
        deck.Begin(autoplay.Round, chart.Label);
        song.Text = $"DEMO {index + 1:00}  /  {track.Name.ToUpperInvariant()}";
        phase = Phase.Seeking;
        deadline = clock.Elapsed.TotalSeconds + 2.5;
        opened.Position = TimeSpan.FromSeconds(excerpt.Start);
        opened.Play();
    }

    private void BeginDemo(double now, double position)
    {
        if (music is null || segment is null || candidate is null) return;
        phase = Phase.Demo;
        deadline = now + segment.End - position + 1.2;
        nextPicture = now + 5;
        pictureIndex = 0;
        lastPosition = Math.Max(segment.Start, position);
        scroll.Reset();
        Array.Clear(lamps);
        marquee.Visibility = Visibility.Collapsed;
        deck.View.Visibility = songPlaque.Visibility = Visibility.Visible;
        picture.Source = ImageFor(candidate.ImagePath ?? candidate.BackgroundImages.FirstOrDefault());
        soundtrackPicture.Source = SongSoundtrack.Picture(music);
        soundtrackPicture.Visibility = soundtrackPicture.Source is null ? Visibility.Collapsed : Visibility.Visible;
        if (soundtrackPicture.Source is null && candidate.VideoPath is { } path)
        {
            video.Visibility = Visibility.Visible;
            video.Source = new Uri(path, UriKind.Absolute);
            video.Play();
        }
    }

    private void RefreshPicture(double now)
    {
        if (now < nextPicture || video.IsVisible || soundtrackPicture.IsVisible || candidate is not { } track || track.BackgroundImages.Count == 0) return;
        picture.Source = ImageFor(track.BackgroundImages[pictureIndex++ % track.BackgroundImages.Count]);
        nextPicture = now + 5;
    }

    private void ResetLeds()
    {
        ledReader.Dispose();
        ledResponse.Reset();
        ledBars.Paint(0, 0, false);
    }

    private void CloseMedia()
    {
        ResetLeds();
        soundtrackPicture.Source = null;
        soundtrackPicture.Visibility = Visibility.Collapsed;
        var old = music;
        music = null;
        if (old is not null)
        {
            old.Volume = 0;
            old.Close();
        }
        video.Close();
        video.Source = null;
        video.Visibility = Visibility.Collapsed;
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
