using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PacDancegameDemo;

internal sealed class CalibrationPanel : Border
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly TextBlock pulse = new() { FontSize = 54, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock status = new() { FontSize = 21, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly TextBlock help = new() { FontSize = 17, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private MediaPlayer? audio;
    private TimingCalibration samples = new();
    private string? track;
    private DateTime deadline;
    private bool opened;
    public event Action<int?>? Completed;

    public CalibrationPanel()
    {
        Background = new SolidColorBrush(Color.FromRgb(14, 22, 50));
        BorderBrush = Brushes.Aqua;
        BorderThickness = new Thickness(2);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(22);
        Width = 560;
        MaxWidth = 560;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        TextBlock Title() => new()
        {
            Text = "TIMING CALIBRATION", FontSize = 30, FontWeight = FontWeights.Black,
            Foreground = Brushes.Aqua, TextAlignment = TextAlignment.Center
        };
        status.Foreground = Brushes.White;
        help.Foreground = Brushes.LightSteelBlue;
        help.Text = "Tap any arrow once per audible click. Follow the sound, not the indicator.";
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        var retry = new Button { Content = "RESTART", Margin = new Thickness(4) };
        var back = new Button { Content = "CANCEL", Margin = new Thickness(4) };
        retry.Click += (_, _) => Begin();
        back.Click += (_, _) => Cancel();
        buttons.Children.Add(retry);
        buttons.Children.Add(back);
        Child = new StackPanel { Children = { Title(), pulse, status, help, buttons } };
        timer.Tick += (_, _) => Update();
        Unloaded += (_, _) => Stop();
    }

    public void Begin()
    {
        Stop();
        samples = new();
        status.Text = "Preparing clicks…";
        pulse.Text = "●";
        pulse.Foreground = Brushes.SlateGray;
        try
        {
            track = Path.Combine(Path.GetTempPath(), $"pac-calibration-{Guid.NewGuid():N}.wav");
            WriteClickTrack(track);
            var player = new MediaPlayer { Volume = .72 };
            audio = player;
            opened = false;
            deadline = DateTime.UtcNow.AddSeconds(5);
            player.MediaOpened += (_, _) => { if (audio == player) opened = true; };
            player.MediaFailed += (_, _) => { if (audio == player) Fail("Couldn't play the click track. Restart or cancel."); };
            player.MediaEnded += (_, _) => { if (audio == player) Fail("Not enough consistent taps. Restart and follow the sound."); };
            player.Open(new Uri(track, UriKind.Absolute));
            if (audio == player) { player.Play(); timer.Start(); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Fail("Couldn't start calibration. Restart or cancel.");
        }
    }

    public void Tap()
    {
        if (audio is not { } player)
        {
            Begin();
            return;
        }
        if (!opened || !samples.AddTap(player.Position.TotalSeconds)) return;
        if (samples.Result() is int result)
        {
            Stop();
            Completed?.Invoke(result);
        }
    }

    public void Cancel()
    {
        Stop();
        Completed?.Invoke(null);
    }

    private void Update()
    {
        if (audio is not { } player) return;
        if (!opened)
        {
            if (DateTime.UtcNow >= deadline) Fail("Audio didn't open. Restart or cancel.");
            return;
        }
        double elapsed = player.Position.TotalSeconds - TimingCalibration.FirstBeat;
        int beat = (int)Math.Floor(elapsed / TimingCalibration.BeatSeconds);
        pulse.Foreground = elapsed >= 0 && elapsed % TimingCalibration.BeatSeconds < .105 ? Brushes.Aqua : Brushes.SlateGray;
        status.Text = beat < TimingCalibration.MinBeat
            ? "Listen for four lead-in clicks"
            : $"TAPS  {Math.Min(samples.Count, TimingCalibration.SampleCount)} / {TimingCalibration.SampleCount}";
    }

    private void Fail(string message)
    {
        Stop();
        status.Text = message;
        pulse.Foreground = Brushes.SlateGray;
    }

    private void Stop()
    {
        timer.Stop();
        var old = audio;
        audio = null;
        old?.Close();
        if (track is { } filename)
        {
            track = null;
            try { File.Delete(filename); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void WriteClickTrack(string filename)
    {
        const int rate = 22050;
        int length = (int)(rate * (TimingCalibration.FirstBeat + (TimingCalibration.TotalBeats + 1) * TimingCalibration.BeatSeconds));
        using var output = new BinaryWriter(File.Create(filename));
        foreach (byte value in "RIFF"u8) output.Write(value);
        output.Write(36 + length * 2);
        foreach (byte value in "WAVEfmt "u8) output.Write(value);
        output.Write(16); output.Write((short)1); output.Write((short)1);
        output.Write(rate); output.Write(rate * 2); output.Write((short)2); output.Write((short)16);
        foreach (byte value in "data"u8) output.Write(value);
        output.Write(length * 2);
        int first = (int)(rate * TimingCalibration.FirstBeat);
        int period = (int)(rate * TimingCalibration.BeatSeconds);
        for (int i = 0; i < length; i++)
        {
            int sampleInBeat = (i - first) % period;
            double t = sampleInBeat / (double)rate;
            output.Write((short)(i >= first && i < first + period * TimingCalibration.TotalBeats && t < .05
                ? Math.Sin(Math.Tau * 970 * t) * Math.Exp(-100 * t) * 25000 : 0));
        }
    }
}
