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
    private static readonly DrawingGroup[,,] Art = BuildArt();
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
    }

    public static void Update(Canvas canvas, ref StreakArrowTrail? trail, FrameworkElement head,
        TranslateTransform motion, int lane, int tier, double seconds, double stepTime, bool reverse = false)
    {
        if (tier <= 0)
        {
            if (trail is not null) trail.Opacity = 0;
            return;
        }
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
            trail.InvalidateVisual();
        }
        // Gentle shimmer only, not a full brightness flash. Each note gets its own phase.
        trail.Opacity = .67 + .105 * Math.Sin((seconds * 1.3 + stepTime * .59 + lane * .17) * Math.Tau);
    }

    public void Resize(double size, double x)
    {
        Width = size;
        Height = size * 1.8;
        var next = new ScaleTransform(size / 100, size / 100);
        next.Freeze();
        scale = next;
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
