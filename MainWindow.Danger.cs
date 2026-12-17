using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private readonly GrooveReaction grooveReaction1 = new(), grooveReaction2 = new();

    private void UpdateGrooveReactions(double songTime)
    {
        bool animate = SystemParameters.ClientAreaAnimation;
        var a = grooveReaction1.Update(round?.Life ?? .65, songTime, round is { Failed: false }, animate);
        var b = grooveReaction2.Update(secondRound?.Life ?? .65, songTime, duoRound && secondRound is { Failed: false }, animate);
        if (duoRound)
        {
            firstDeck.SetGrooveReaction(a);
            secondDeck.SetGrooveReaction(b);
        }
        else PaintSoloGroove(a);

        // One voice for the cabinet. Danger wins if both react on the same frame.
        if (!IsActive || settlingResults || confirmingExit) return;
        if (a.Cue == GrooveMoment.Danger || b.Cue == GrooveMoment.Danger) PlayRunCallout("danger");
        else if (a.Cue == GrooveMoment.Comeback || b.Cue == GrooveMoment.Comeback) PlayRunCallout("comeback");
    }

    private void ResetGrooveReactions()
    {
        grooveReaction1.Reset();
        grooveReaction2.Reset();
        PaintSoloGroove(GrooveFrame.Normal);
    }

    private void PaintSoloGroove(GrooveFrame frame)
    {
        Groove.Opacity = frame.Opacity;
        Groove.Foreground = frame.Moment switch
        {
            GrooveMoment.Danger => Brushes.HotPink,
            GrooveMoment.Comeback => Brushes.Gold,
            _ => Brushes.GreenYellow
        };
        GrooveLabel.Text = frame.Moment switch
        {
            GrooveMoment.Danger => "DANGER",
            GrooveMoment.Comeback => "YOU'RE BACK!",
            _ => "GROOVE"
        };
        if (frame.Moment == GrooveMoment.Normal) GrooveLabel.ClearValue(TextBlock.ForegroundProperty);
        else GrooveLabel.Foreground = Groove.Foreground;
    }
}
