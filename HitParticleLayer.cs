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

    public void Emit(int lane, Judge judge, bool hold, double wall) => bank.Emit(lane, judge, hold, wall);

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
            double ring = Math.Min(limit, receptor * (.42 + .29 * p));
            dc.PushOpacity(frame.Opacity);
            if (frame.Motif != HitMotif.Dust)
                dc.DrawEllipse(null, pen, center, ring, ring * .78);
            if (frame.Motif == HitMotif.HoldHalo)
                dc.DrawEllipse(null, LanePens[lane], center, ring * .81, ring * .66);

            for (int j = 0; j < frame.Count; j++)
            {
                double angle = j * Math.Tau / frame.Count + lane * .31 + .23;
                double xDir = Math.Cos(angle), yDir = Math.Sin(angle);
                double distance = receptor * (.36 + p * (.19 + (j % 3) * .065));
                double room = Math.Max(0, limit - 6);
                double x = center.X + Math.Clamp(xDir * distance, -room, room);
                double y = center.Y + yDir * distance * .85 + (layout.Reverse ? 1 : -1) * p * receptor * .12;
                double radius = Math.Clamp(receptor * (.031 - p * .015), 1, 3);
                Brush fill = (frame.Motif is HitMotif.Starburst or HitMotif.HoldHalo) && j % 3 == 0 ? Cream : color;
                if (frame.Motif == HitMotif.Starburst && j % 2 == 0)
                    dc.DrawLine(pen, new Point(x - 2 * xDir, y - 2 * yDir), new Point(x + 6 * xDir, y + 6 * yDir));
                else dc.DrawEllipse(fill, null, new Point(x, y), radius, radius);
            }
            dc.Pop();
        }
    }

    private static Pen FrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
