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
    private static readonly Brush[] LaneTint = Enumerable.Range(0, 4).Select(CreateLaneTint).ToArray();
    private readonly DrawingVisual tint = new();
    private readonly DrawingVisual drawing = new();
    private Size tintSize;
    private bool tintDrawn;
    private (LaneLayout Layout, int Tier, int Count, double Tick)? drawn;

    public LaneStreakParticles()
    {
        AddVisualChild(tint);
        AddVisualChild(drawing);
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
        UseLayoutRounding = false;
    }

    protected override int VisualChildrenCount => 2;
    protected override Visual GetVisualChild(int index) => index switch
    {
        0 => tint, 1 => drawing, _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    public void Paint(LaneLayout layout, int tier, int combo, double wall)
    {
        int count = LaneStreakParticle.Count(combo);
        if (tier is < 1 or > 4 || count == 0 || !layout.Ready || !double.IsFinite(wall))
        {
            Clear();
            return;
        }

        PaintTint(layout, tier);
        if (!SystemParameters.ClientAreaAnimation)
        {
            ClearParticles();
            return;
        }

        double tick = Math.Floor(wall * 28);
        if (drawn == (layout, tier, count, tick)) return;
        drawn = (layout, tier, count, tick);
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
            double opacity = p.Opacity * clearance;
            if (opacity < .025) continue;
            dc.PushOpacity(opacity);
            Brush ink = tier == 4 && index % 3 == 0 ? Brushes.HotPink : ColorByTier[tier - 1];
            double radius = p.Radius * size;
            if (tier == 1 || index % 3 == 2)
                dc.DrawEllipse(ink, null, new Point(x, y), radius * .73, radius);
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

    private void PaintTint(LaneLayout layout, int tier)
    {
        tint.Opacity = LaneStreakParticle.TintOpacity(tier);
        var size = new Size(layout.Width, layout.Height);
        if (tintDrawn && size == tintSize) return;
        tintSize = size;
        tintDrawn = true;
        double width = size.Width / 4;
        using var dc = tint.RenderOpen();
        for (int lane = 0; lane < 4; lane++)
            dc.DrawRectangle(LaneTint[lane], null, new Rect(lane * width, 0, width, size.Height));
    }

    public void Clear()
    {
        // Keep the cached rail geometry. Opacity zero doesn't lay anything out.
        if (tintDrawn) tint.Opacity = 0;
        ClearParticles();
    }

    private void ClearParticles()
    {
        if (drawn is null) return;
        drawn = null;
        using var dc = drawing.RenderOpen();
    }

    private static Brush CreateLaneTint(int lane)
    {
        var hue = ((SolidColorBrush)ComicArt.Lane(lane)).Color;
        Color WithAlpha(byte alpha) => Color.FromArgb(alpha, hue.R, hue.G, hue.B);
        var edge = WithAlpha(255);
        var center = WithAlpha(102);
        // Leave the middle of the lane especially clear for notes and video.
        var brush = new LinearGradientBrush
        {
            StartPoint = new(0, .5), EndPoint = new(1, .5),
            GradientStops = { new(edge, 0), new(center, .24), new(center, .76), new(edge, 1) }
        };
        brush.Freeze();
        return brush;
    }

    private static Geometry Shape(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }
}
