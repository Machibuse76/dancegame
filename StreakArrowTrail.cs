using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

// One decorative visual per visible note, allocated only when streak effects are needed.
// Geometry is shared across heads, normalised to a 100px arrow, and never hit-testable.
internal sealed class StreakArrowTrail : FrameworkElement
{
    private static readonly Color[] Palette = [Colors.Aqua, Colors.GreenYellow, Colors.Orange, Colors.HotPink];
    private static readonly double[] Angles = [-90, 180, 0, 90];
    private static readonly Geometry Arrow = ComicArt.Arrow;
    private static readonly Geometry Glint = Geometry.Parse("M 0,-1 L .21,-.24 1,0 .21,.24 0,1 -.21,.24 -1,0 -.21,-.24 Z");
    private static readonly DrawingGroup[,,] Art = BuildArt();
    private static readonly DrawingGroup[,,] WakeArt = BuildWakeArt();
    private readonly DrawingVisual wake = new();
    private readonly TranslateTransform wakeDrift = new();
    private readonly ScaleTransform wakeStretch = new();
    private readonly int lane;
    private Transform scale = Transform.Identity;
    private int tier;
    private readonly int reverse;

    private StreakArrowTrail(int lane, TranslateTransform motion, bool reverse)
    {
        this.lane = lane;
        this.reverse = reverse ? 1 : 0;
        IsHitTestVisible = false;
        RenderTransform = motion;
        UseLayoutRounding = false;
        AddVisualChild(wake);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) =>
        index == 0 ? wake : throw new ArgumentOutOfRangeException(nameof(index));

    public static void Update(Canvas canvas, ref StreakArrowTrail? trail, FrameworkElement head,
        TranslateTransform motion, int lane, int tier, double seconds, double stepTime, bool reverse = false, int combo = 0)
    {
        if (tier <= 0)
        {
            if (trail is not null) trail.Opacity = 0;
            return;
        }
        tier = Math.Min(tier, 4);
        if (trail is null)
        {
            trail = new StreakArrowTrail(lane, motion, reverse);
            trail.Resize(head.Width, Canvas.GetLeft(head));
            int index = canvas.Children.IndexOf(head);
            if (index < 0) canvas.Children.Add(trail);
            else canvas.Children.Insert(index, trail);
        }

        if (trail.tier != tier)
        {
            trail.tier = tier;
            using (var draw = trail.wake.RenderOpen())
                draw.DrawDrawing(WakeArt[lane, trail.tier - 1, trail.reverse]);
            trail.InvalidateVisual();
        }
        // Gentle shimmer only, not a full brightness flash. Each note gets its own phase.
        double phase = (seconds * 1.3 + stepTime * .59 + lane * .17) * Math.Tau;
        double intensity = StreakWakeParticle.Intensity(combo);
        trail.Opacity = .78 + .12 * intensity + (.075 + .02 * intensity) * Math.Sin(phase);
        trail.wake.Opacity = .74 + .26 * intensity;
        // Grow only the wake and anchor the stretch at the head. Notes and
        // ghost silhouettes still use exactly the same scrolling transform.
        trail.wakeStretch.ScaleY = 1 + .54 * intensity;
        trail.wakeDrift.Y = (reverse ? -1 : 1) * trail.Width * (.055 + (.055 + .03 * intensity) * Math.Cos(phase));
    }

    public void Resize(double size, double x)
    {
        Width = size;
        Height = size * 2.8;
        var next = new ScaleTransform(size / 100, size / 100);
        next.Freeze();
        scale = next;
        wakeStretch.CenterY = size * (reverse == 0 ? .72 : .28);
        wake.Transform = new TransformGroup { Children = { scale, wakeStretch, wakeDrift } };
        Canvas.SetLeft(this, x);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (tier is < 1 or > 4) return;
        dc.PushTransform(scale);
        dc.DrawDrawing(Art[lane, tier - 1, reverse]);
        dc.Pop();
    }

    private static DrawingGroup[,,] BuildWakeArt()
    {
        var drawings = new DrawingGroup[4, 4, 2];
        Glint.Freeze();
        for (int lane = 0; lane < 4; lane++)
        for (int level = 0; level < 4; level++)
        for (int reverse = 0; reverse < 2; reverse++)
        {
            var drawing = new DrawingGroup();
            var tierColor = new SolidColorBrush(Palette[level]);
            tierColor.Freeze();
            using (var dc = drawing.Open())
            foreach (var p in StreakWakeParticle.Pattern(level + 1, lane, reverse != 0))
            {
                var center = new Point(p.X, p.Y);
                dc.PushOpacity(p.Opacity);
                var color = p.Glint ? tierColor : ComicArt.Lane(lane);
                if (p.Glint)
                {
                    dc.DrawEllipse(color, null, center, p.Radius, p.Radius);
                    dc.PushTransform(new MatrixTransform(p.Radius * 1.25, 0, 0, p.Radius * 1.75, p.X, p.Y));
                    dc.DrawGeometry(ComicArt.Paper, null, Glint);
                    dc.Pop();
                }
                else
                {
                    dc.DrawEllipse(color, null, center, p.Radius * .64, p.Radius * 1.17);
                    if (level >= 2)
                        dc.DrawEllipse(tierColor, null, center, p.Radius * .28, p.Radius * .70);
                }
                dc.Pop();
            }
            drawing.Freeze();
            drawings[lane, level, reverse] = drawing;
        }
        return drawings;
    }

    private static DrawingGroup[,,] BuildArt()
    {
        var drawings = new DrawingGroup[4, 4, 2];
        for (int direction = 0; direction < 4; direction++)
        for (int level = 0; level < 4; level++)
        for (int reverse = 0; reverse < 2; reverse++)
        {
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                // Offsets are along scroll direction irrespective of arrow orientation.
                foreach (var (offset, size, alpha) in new[] { (48d, .63d, (byte)48), (28d, .77d, (byte)88), (13d, .91d, (byte)139), (0d, 1d, (byte)210) })
                {
                    dc.PushTransform(new TranslateTransform(0, reverse == 0 ? offset : -offset));
                    dc.PushTransform(new ScaleTransform(size, size, 50, 50));
                    dc.PushTransform(new RotateTransform(Angles[direction], 50, 50));
                    var color = Palette[level];
                    color.A = alpha;
                    dc.DrawGeometry(null, new Pen(new SolidColorBrush(color), offset == 0 ? 7 : 4.5)
                    {
                        LineJoin = PenLineJoin.Round
                    }, Arrow);
                    dc.Pop();
                    dc.Pop();
                    dc.Pop();
                }
            }
            drawing.Freeze();
            drawings[direction, level, reverse] = drawing;
        }
        return drawings;
    }
}
