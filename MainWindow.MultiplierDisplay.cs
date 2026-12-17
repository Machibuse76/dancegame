using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private void UpdateComboPlaques()
    {
        bool live = inStage && started && !confirmingExit && !settlingResults;
        SetComboPlaque(P1ComboPlaque, P1ComboValue, MultiplierPresentation.Tag(round, live));
        SetComboPlaque(P2ComboPlaque, P2ComboValue, MultiplierPresentation.Tag(secondRound, live && duoRound));
        MarqueeDirections.Visibility = P1ComboPlaque.Visibility == Visibility.Visible ? Visibility.Hidden : Visibility.Visible;
        MarqueeMode.Visibility = P2ComboPlaque.Visibility == Visibility.Visible ? Visibility.Hidden : Visibility.Visible;
    }

    private static void SetComboPlaque(Border plaque, TextBlock value, string tag)
    {
        if (tag.Length == 0)
        {
            if (plaque.Visibility != Visibility.Collapsed)
            {
                plaque.Visibility = Visibility.Collapsed;
                value.Text = "";
                if (plaque.RenderTransform is ScaleTransform old)
                {
                    old.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    old.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                }
            }
            return;
        }

        if (plaque.Visibility == Visibility.Visible && value.Text == tag) return;
        value.Text = tag;
        plaque.Visibility = Visibility.Visible;
        if (SystemParameters.ClientAreaAnimation && plaque.RenderTransform is ScaleTransform scale)
        {
            var pop = new DoubleAnimation(1.15, 1, new Duration(TimeSpan.FromMilliseconds(240)), FillBehavior.Stop)
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop, HandoffBehavior.SnapshotAndReplace);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop, HandoffBehavior.SnapshotAndReplace);
        }
    }
}
