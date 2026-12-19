using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

// WPF's drawing layer, never a layout child per particle. Drawn behind note heads and receptors.
internal sealed class HitParticleLayer : FrameworkElement
{
    private static readonly Brush[] LaneBrushes = Enumerable.Range(0, 4).Select(ComicArt.Lane).ToArray();
    private static readonly Pen[] LanePens = LaneBrushes.Select(brush => FrozenPen(brush, 1.5)).ToArray();
    private static readonly Pen GoldPen = FrozenPen(Brushes.Gold, 1.4);
    private static readonly Brush Cream = Brushes.LemonChiffon;
    private static readonly Brush[] PrismColors = [Brushes.Aquamarine, Brushes.Gold, Brushes.HotPink, Brushes.LightSkyBlue];
    private static readonly Geometry Star = Shape("M0,-1 L.23,-.23 1,0 .23,.23 0,1 -.23,.23 -1,0 -.23,-.23 Z");
    private static readonly Geometry Shard = Shape("M-.6,0 L.5,-.32 1,0 .12,.38 Z");
    private static readonly Geometry Prism = Shape("M0,-1 L.75,0 0,1 -.75,0 Z");
    private readonly HitParticleBank bank = new();
    private readonly HitParticleFrame?[] frames = new HitParticleFrame?[4];
    private LaneLayout layout;
    private bool drawn;

    public HitParticleLayer()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        UseLayoutRounding = false;
    }

    public void Emit(int lane, Judge judge, bool hold, double wall, double? timingError) => bank.Emit(lane, judge, hold, wall, timingError);

    public void Tick(LaneLayout laneLayout, double wall, bool enabled)
    {
        layout = laneLayout;
        bool animate = enabled && SystemParameters.ClientAreaAnimation && layout.Ready;
        bool any = false;
        for (int i = 0; i < frames.Length; i++)
        {
            frames[i] = bank.At(i, wall, animate);
            any |= frames[i].HasValue;
        }
        if (drawn || any) InvalidateVisual();
        drawn = any;
    }

    public void Clear()
    {
        bank.Clear();
        Array.Clear(frames);
        if (drawn) InvalidateVisual();
        drawn = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!drawn || !layout.Ready) return;
        double receptor = layout.ArrowSize, halfLane = layout.Width / 8;
        for (int lane = 0; lane < frames.Length; lane++)
        {
            if (frames[lane] is not { } frame) continue;
            var center = new Point(layout.Center(lane), layout.Target);
            double limit = .90 * halfLane;
            double p = frame.Progress;
            Brush color = LaneBrushes[lane];
            Pen pen = frame.Motif == HitMotif.HoldHalo ? GoldPen : LanePens[lane];
            double ring = Math.Min(limit, receptor * (.51 + .23 * p));
            // Only this lane is painted. The receptor and the incoming arrows are
            // drawn above it, so even a simultaneous jump keeps its silhouettes.
            dc.PushClip(new RectangleGeometry(new Rect(lane * layout.Width / 4, 0, layout.Width / 4, layout.Height)));
            dc.PushOpacity(frame.Opacity);
            if (frame.Motif != HitMotif.Dust)
                dc.DrawEllipse(null, pen, center, ring, ring * .91);
            if (frame.Motif is HitMotif.HoldHalo or HitMotif.Prism)
                dc.DrawEllipse(null, frame.Motif == HitMotif.Prism ? GoldPen : LanePens[lane], center, ring * .81, ring * .76);

            for (int j = 0; j < frame.Count; j++)
            {
                double angle = j * Math.Tau / frame.Count + lane * .31 + .23;
                double xDir = Math.Cos(angle), yDir = Math.Sin(angle);
                double distance = receptor * (.47 + p * (.25 + (j % 3) * .08));
                double room = Math.Max(0, limit - 5);
                double x = center.X + Math.Clamp(xDir * distance, -room, room);
                double y = center.Y + yDir * distance * .93 + (layout.Reverse ? 1 : -1) * p * receptor * .16;
                double radius = Math.Clamp(receptor * (.040 - p * .013), 1.6, 4.5);
                if (frame.Motif == HitMotif.Dust)
                {
                    dc.DrawEllipse(color, null, new Point(x, y), radius * .74, radius * .74);
                    continue;
                }

                Brush fill = frame.Motif switch
                {
                    HitMotif.Prism => j % 4 == 0 ? Cream : PrismColors[(lane + j) % PrismColors.Length],
                    HitMotif.HoldHalo => j % 3 == 0 ? Cream : Brushes.Gold,
                    HitMotif.Starburst => j % 3 == 0 ? Cream : color,
                    _ => color
                };
                var shape = frame.Motif switch
                {
                    HitMotif.Shards => Shard,
                    HitMotif.Prism when j % 2 == 0 => Prism,
                    _ => Star
                };
                double size = radius * (j % 3 == 0 ? 1.55 : 1) * (1 + .23 * frame.Precision);
                if (frame.Motif is HitMotif.Shards or HitMotif.Prism && j % 3 == 0)
                    dc.DrawLine(pen, new Point(x - 6 * xDir, y - 6 * yDir), new Point(x + 3 * xDir, y + 3 * yDir));
                dc.PushTransform(new MatrixTransform(xDir * size, yDir * size, -yDir * size, xDir * size, x, y));
                dc.DrawGeometry(fill, null, shape);
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
        }
    }

    private static Geometry Shape(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    private static Pen FrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
