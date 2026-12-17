using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private readonly FullComboShower firstComboShower = new(), secondComboShower = new();
    private FullComboTier firstComboTier, secondComboTier;

    private void InitializeFullComboShow()
    {
        GradeSeal1.Children.Insert(1, firstComboShower);
        GradeSeal2.Children.Insert(1, secondComboShower);
    }

    private FullComboTier StrongestComboTier => GradeCard2.Visibility == Visibility.Visible &&
        secondComboTier > firstComboTier ? secondComboTier : firstComboTier;

    private void SetFullComboAward(Round run, bool failed, bool first)
    {
        var tier = FullComboAward.Classify(run, failed);
        if (first) firstComboTier = tier;
        else secondComboTier = tier;
        var badge = first ? ResultsAward : ResultsAward2;
        var shower = first ? firstComboShower : secondComboShower;
        shower.Visibility = Visibility.Collapsed;
        badge.Text = tier == FullComboTier.None
            ? $"{(failed ? "FAILED" : "CLEAR")}  /  COMBO {run.BestCombo}"
            : $"✦ {FullComboAward.Label(tier)} · {run.BestCombo} ✦";
        badge.TextTrimming = TextTrimming.CharacterEllipsis;
        badge.FontSize = tier == FullComboTier.None ? 15 : 14;
        badge.Foreground = tier switch
        {
            FullComboTier.Good => Brushes.GreenYellow,
            FullComboTier.Great => Brushes.DeepSkyBlue,
            FullComboTier.Perfect => Brushes.Gold,
            FullComboTier.Marvelous => Brushes.MistyRose,
            _ => first ? Brushes.Turquoise : Brushes.LightPink
        };
        badge.Background = tier == FullComboTier.None ? null
            : new SolidColorBrush(Color.FromArgb(225, 50, 23, 81));
    }

    private void PaintFullComboShow(double seconds)
    {
        firstComboShower.Paint(firstComboTier == FullComboTier.Marvelous, seconds);
        secondComboShower.Paint(GradeCard2.Visibility == Visibility.Visible && secondComboTier == FullComboTier.Marvelous,
            seconds - .10);
    }
}

// Clipped to the winning player's grade seal; no layout changes or flashing screen effects.
internal sealed class FullComboShower : FrameworkElement
{
    private static readonly Brush[] StarColors = [Brushes.Wheat, Brushes.LightCyan, Brushes.LightPink, Brushes.White];
    private static readonly (double X, double Speed, double Phase, double Radius)[] Stars = CreateStars();
    private double seconds;
    private bool animate;

    public FullComboShower()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        Visibility = Visibility.Collapsed;
    }

    public void Paint(bool won, double hit)
    {
        animate = SystemParameters.ClientAreaAnimation;
        if (Visibility == Visibility.Collapsed && !won) return;
        if (won && hit >= 0 && (!animate || hit < 1.45))
        {
            Visibility = Visibility.Visible;
            seconds = hit;
            InvalidateVisual();
        }
        else if (Visibility != Visibility.Collapsed) Visibility = Visibility.Collapsed;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        for (int i = 0; i < (animate ? Stars.Length : 10); i++)
        {
            var star = Stars[i];
            double x = ActualWidth * (i % 2 == 0 ? .04 + .26 * star.X : .70 + .26 * star.X);
            double y = animate ? ((star.Phase + seconds * star.Speed) % 1) * ActualHeight
                : (.14 + .73 * star.Phase) * ActualHeight;
            var brush = StarColors[i % StarColors.Length];
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                for (int arm = 0; arm < 8; arm++)
                {
                    double r = arm % 2 == 0 ? star.Radius : star.Radius * .29;
                    double a = arm * Math.Tau / 8;
                    var point = new Point(x + Math.Cos(a) * r, y + Math.Sin(a) * r);
                    if (arm == 0) g.BeginFigure(point, true, true);
                    else g.LineTo(point, true, false);
                }
            }
            dc.PushOpacity(animate ? Math.Clamp((1.45 - seconds) * 1.32, 0, .92) : .72);
            dc.DrawGeometry(brush, null, geometry);
            dc.Pop();
        }
    }

    private static (double, double, double, double)[] CreateStars()
    {
        var seeded = new Random(104);
        return Enumerable.Range(0, 27).Select(_ => (seeded.NextDouble(), .53 + .70 * seeded.NextDouble(),
            seeded.NextDouble(), 2.4 + 4 * seeded.NextDouble())).ToArray();
    }
}
