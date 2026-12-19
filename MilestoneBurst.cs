using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

// One render-only effect layer per deck. Clip each burst to the side
// strips beside the receptors and leave the live chart, background video, and layout untouched.
internal sealed class MilestoneBurst : FrameworkElement
{
    private static readonly Geometry Flame = Shape("M .49,1 C .11,1 .03,.80 .15,.59 C .20,.48 .24,.37 .22,.24 C .35,.29 .37,.45 .39,.51 C .48,.31 .58,.22 .54,0 C .76,.13 .84,.42 .78,.56 C .89,.51 .92,.43 .91,.37 C 1.10,.70 .96,1 .49,1 Z");
    private static readonly Geometry Bolt = Shape("M .56,0 L .10,.50 .48,.50 .23,1 .97,.36 .61,.36 .88,0 Z");
    private static readonly Geometry Star = Shape("M .50,0 L .58,.39 .96,.50 .59,.60 .50,1 .40,.60 .04,.50 .40,.39 Z");
    private static readonly Geometry Paper = Shape("M .17,.18 L .86,.04 .72,.84 0,1 Z");
    private static readonly Brush Cyan = Fill("#6AFFF2"), Ice = Fill("#E7FFFF");
    private static readonly Brush Lilac = Fill("#B470FF"), Silver = Fill("#EAD2FF");
    private static readonly Brush Peach = Fill("#FFBA64"), Gold = Fill("#FFE779"), Pink = Fill("#FF81BD");
    private static readonly Brush FireOuter = Gradient("#FFE772", "#FF6042", "#C52B58");
    private static readonly Brush FireInner = Gradient("#FFFAC9", "#FFD743", "#F58430");
    private readonly DrawingVisual layer = new();
    private (MilestoneFrame Frame, LaneLayout Field)? drawn;

    public MilestoneBurst()
    {
        IsHitTestVisible = false;
        UseLayoutRounding = false;
        AddVisualChild(layer);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) =>
        index == 0 ? layer : throw new ArgumentOutOfRangeException(nameof(index));

    public void Paint(LaneLayout field, int tier, double elapsed, bool enabled)
    {
        var sample = MilestoneFrame.At(tier, elapsed, enabled, SystemParameters.ClientAreaAnimation);
        double width = field.Width;
        if (sample is not { } frame || width < 40 || !field.Ready)
        {
            Clear();
            return;
        }
        if (drawn == (frame, field)) return;
        drawn = (frame, field);
        double edge = MilestoneFrame.EdgeWidth(width);
        var band = MilestoneBand.At(field);
        using var draw = layer.RenderOpen();
        draw.PushOpacity(frame.Opacity);
        for (int i = 0; i < 2; i++)
        {
            double left = i == 0 ? 0 : width - edge;
            draw.PushClip(new RectangleGeometry(new Rect(left, band.Top, edge, band.Height)));
            if (i == 1) draw.PushTransform(new MatrixTransform(-1, 0, 0, 1, width, 0));
            DrawSide(draw, edge, band.Bottom, band.Height, frame, i);
            if (i == 1) draw.Pop();
            draw.Pop();
        }
        draw.Pop();
    }

    public void Clear()
    {
        if (drawn is null) return;
        drawn = null;
        using var clear = layer.RenderOpen();
    }

    private static void DrawSide(DrawingContext draw, double edge, double height, double sky, MilestoneFrame frame, int side)
    {
        double p = frame.Progress;
        double eased = 1 - Math.Pow(1 - p, 2);
        switch (frame.Motif)
        {
            case MilestoneMotif.Fire:
                DrawFlames(draw, edge, height, sky, p, side);
                break;
            case MilestoneMotif.Lightning:
                for (int n = 0; n < 3; n++)
                {
                    double length = sky * (.62 - n * .14) * (.80 + .2 * eased);
                    double y = height - sky * (.90 - n * .19);
                    Put(draw, Bolt, Lilac, 1 + n * edge * .17, y, edge * .83, length);
                    Put(draw, Bolt, Silver, 2 + n * edge * .17, y + 2, edge * .63, length * .92);
                }
                break;
        }

        int amount = frame.Motif == MilestoneMotif.Confetti ? 16 : frame.Motif == MilestoneMotif.Sparks ? 7 : 9;
        for (int n = 0; n < amount; n++)
        {
            double phase = n * 1.77 + side * .63;
            double spread = (n % 7) / 6d;
            double arc = (frame.Motif == MilestoneMotif.Confetti ? .80 : .58) * (1 - Math.Pow(1 - p, 3));
            double start = frame.Motif == MilestoneMotif.Confetti ? .33 : .20;
            double y = height - sky * (start + spread * arc * (1 - start) + (n % 3) * .055);
            double x = edge * (.46 + .30 * Math.Sin(phase + p * 2));
            double size = Math.Clamp(edge * (.14 + (n % 4) * .046), 2, 15);
            var (geometry, brush) = frame.Motif switch
            {
                MilestoneMotif.Fire => (Star, n % 2 == 0 ? Peach : Gold),
                MilestoneMotif.Lightning => (Star, n % 2 == 0 ? Silver : Lilac),
                MilestoneMotif.Confetti => (n % 3 == 0 ? Star : Paper, n % 2 == 0 ? Pink : Gold),
                _ => (Star, n % 2 == 0 ? Ice : Cyan)
            };
            Put(draw, geometry, brush, x - size * .5, y - size * .5, size, size);
        }
        DrawCabinetLamps(draw, edge, height, sky, frame);
    }

    private static void DrawCabinetLamps(DrawingContext draw, double edge, double height, double sky, MilestoneFrame frame)
    {
        double size = Math.Clamp(edge * .20, 3, 10);
        double x = 2 + size * .5;
        for (int i = 0; i < frame.LampCount; i++)
        {
            double y = height - sky * (.10 + .81 * i / (frame.LampCount - 1d));
            Brush color = frame.Motif switch
            {
                MilestoneMotif.Sparks => Cyan,
                MilestoneMotif.Lightning => i % 2 == 0 ? Lilac : Ice,
                MilestoneMotif.Fire => i % 2 == 0 ? Gold : Peach,
                _ => i % 3 == 0 ? Gold : i % 3 == 1 ? Pink : Cyan
            };
            var center = new Point(x, y);
            double light = frame.LampLevel(i);
            draw.PushOpacity(light * .28);
            draw.DrawEllipse(color, null, center, size * .85, size * .85);
            draw.Pop();
            draw.PushOpacity(light);
            draw.DrawRoundedRectangle(color, null, new Rect(x - size / 2, y - size / 2, size, size), 2, 2);
            draw.DrawEllipse(Ice, null, center, size * .15, size * .15);
            draw.Pop();
        }
    }

    private static void DrawFlames(DrawingContext draw, double edge, double height, double sky, double p, int side)
    {
        double rise = .45 + .55 * Math.Clamp(p / .30, 0, 1);
        for (int n = 0; n < 4; n++)
        {
            double wave = Math.Sin(p * Math.Tau * 1.15 + n * 1.9 + side);
            double h = sky * rise * (.45 + .08 * (3 - n) + .065 * wave);
            double x = edge * (.03 + n * .16);
            double w = edge * (.52 - n * .055);
            Put(draw, Flame, FireOuter, x, height - h, w, h);
            Put(draw, Flame, FireInner, x + w * .18, height - h * .61, w * .57, h * .61);
        }
    }

    private static void Put(DrawingContext draw, Geometry g, Brush ink, double x, double y, double w, double h)
    {
        draw.PushTransform(new MatrixTransform(w, 0, 0, h, x, y));
        draw.DrawGeometry(ink, null, g);
        draw.Pop();
    }

    private static Geometry Shape(string data)
    {
        var shape = Geometry.Parse(data);
        shape.Freeze();
        return shape;
    }

    private static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    private static Brush Fill(string hex)
    {
        var brush = new SolidColorBrush(ColorOf(hex));
        brush.Freeze();
        return brush;
    }

    private static Brush Gradient(string tip, string middle, string root)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new(0, 0), EndPoint = new(0, 1),
            GradientStops = { new(ColorOf(tip), 0), new(ColorOf(middle), .46), new(ColorOf(root), 1) }
        };
        brush.Freeze();
        return brush;
    }
}
