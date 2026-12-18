using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private readonly SongSelectCountdown songSelectClock = new();
    private double countdownActivityBaseline;
    private int displayedSelectionSeconds = -1;

    private void ResetSongSelection(bool armed = false)
    {
        countdownActivityBaseline = lastActivity;
        songSelectClock.Reset(armed);
        displayedSelectionSeconds = -1;
    }

    private void UpdateSongSelection()
    {
        bool waking = awaitAttractNeutral && Menu.IsVisible && !Attract.IsVisible &&
            !PadOptions.IsVisible && !ModifiersOpen && !ScoreOverlay.IsVisible && !calibrating && !pairing && !calibratingTiming;
        bool browsing = (TrackSelectOpen || waking) && !mappingShortcuts && !Results.IsVisible && !inStage;
        var visibility = browsing ? Visibility.Visible : Visibility.Collapsed;
        if (SongTimerBadge.Visibility != visibility)
        {
            SongTimerBadge.Visibility = WheelFreePlayP1.Visibility = WheelFreePlayP2.Visibility = visibility;
            if (!inStage) MarqueeMode.Visibility = browsing ? Visibility.Hidden : Visibility.Visible;
        }
        // A held panel is still choosing: give its release action the first
        // chance to settle the track, and never launch from an overlay.
        bool expired = songSelectClock.Tick(interfaceClock.Elapsed.TotalSeconds, browsing && IsActive,
            lastActivity > countdownActivityBaseline, !awaitAttractNeutral && (UiMask | SecondMask) == 0);
        int seconds = songSelectClock.Seconds;
        if (displayedSelectionSeconds != seconds)
        {
            displayedSelectionSeconds = seconds;
            SongTimerValue.Text = seconds.ToString("00", CultureInfo.InvariantCulture);
            SongTimerValue.Foreground = seconds <= 10 ? Brushes.Firebrick : Brushes.DarkSlateGray;
        }
        if (!expired) return;
        if (SelectedChart is not null && StartButton.IsEnabled)
            BeginRound();
        else
        {
            // Missing/unplayable charts don't cause an automatic retry.
            ResetSongSelection();
            lastActivity = interfaceClock.Elapsed.TotalSeconds;
            countdownActivityBaseline = lastActivity;
            MenuHint.Text = "Choose a playable song and chart.";
        }
    }
}
