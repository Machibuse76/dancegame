using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

// Render-only ambience between the video/lane tint and all playable arrows.
internal sealed class LaneStreakParticles : FrameworkElement
{
    private static readonly Brush[] ColorByTier = [Brushes.Aquamarine, Brushes.MediumPurple, Brushes.Orange, Brushes.Gold];
    private static readonly Geometry Diamond = Shape("M 0,-1 L .62,0 0,1 -.62,0 Z");
    private static readonly Geometry Ember = Shape("M 0,-1 L .52,.25 .08,1 -.55,.40 Z");
    private static readonly Geometry Confetti = Shape("M -.72,-.55 L .66,-.80 .68,.63 -.61,.86 Z");
    private readonly DrawingVisual drawing = new();
    private (LaneLayout Layout, int Tier, double Tick)? drawn;

    public LaneStreakParticles()
    {
        AddVisualChild(drawing);
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
        UseLayoutRounding = false;
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) =>
        index == 0 ? drawing : throw new ArgumentOutOfRangeException(nameof(index));

    public void Paint(LaneLayout layout, int tier, double wall)
    {
        int count = LaneStreakParticle.Count(tier);
        if (count == 0 || !layout.Ready || !double.IsFinite(wall) || !SystemParameters.ClientAreaAnimation)
        {
            Clear();
            return;
        }

        double tick = Math.Floor(wall * 28);
        if (drawn == (layout, tier, tick)) return;
        drawn = (layout, tier, tick);
        double laneWidth = layout.Width / 4;
        double size = Math.Clamp(laneWidth / 112, .55, 1.15);
        using var dc = drawing.RenderOpen();
        for (int lane = 0; lane < 4; lane++)
        for (int index = 0; index < count; index++)
        {
            var p = LaneStreakParticle.At(tier, lane, index, tick / 28, layout.Reverse);
            double x = (lane + p.X) * laneWidth, y = p.Y * layout.Height;
            // Keep the strongest particles away from the receptors, even in reverse.
            double clearance = Math.Clamp((Math.Abs(y - layout.Target) - layout.ArrowSize * .45)
                / Math.Max(12, layout.ArrowSize * .40), .10, 1);
            dc.PushOpacity(p.Opacity * clearance);
            Brush ink = tier == 4 && index % 3 == 0 ? Brushes.HotPink : ColorByTier[tier - 1];
            double radius = p.Radius * size;
            if (tier == 1)
                dc.DrawEllipse(ink, null, new Point(x, y), radius, radius);
            else
            {
                double c = Math.Cos(p.Angle) * radius, s = Math.Sin(p.Angle) * radius;
                dc.PushTransform(new MatrixTransform(c, s, -s, c, x, y));
                dc.DrawGeometry(ink, null, tier == 2 ? Diamond : tier == 3 ? Ember : Confetti);
                dc.Pop();
            }
            dc.Pop();
        }
    }

    public void Clear()
    {
        if (drawn is null) return;
        drawn = null;
        using var dc = drawing.RenderOpen();
    }

    private static Geometry Shape(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }
}
