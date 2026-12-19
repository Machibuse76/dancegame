using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Path = System.Windows.Shapes.Path;

namespace PacDancegameDemo;

// A fixed-size visual layer: draw the arrow trail in field coordinates instead of
// stretching a bitmap or relaying out WPF elements as the tail scrolls.
internal sealed class HoldTrail : FrameworkElement
{
    private sealed record Palette(Pen IdleHalo, Pen ActiveHalo, Pen IdleEdge, Pen ActiveEdge, Pen TailEdge, Brush IdleCore, Brush ActiveCore, Effect HeadGlow);
    private static readonly Palette[] ColorsByLane = Enumerable.Range(0, 4).Select(CreatePalette).ToArray();
    private static readonly Geometry Star = MakeStar();
    private static readonly Geometry Arrow = NormalizeArrow();
    private static readonly (double Cos, double Sin)[] Direction = [(0, -1), (-1, 0), (1, 0), (0, 1)];
    private readonly DrawingVisual visual = new();
    private readonly Palette palette;
    private readonly int lane;
    private bool lit;
    private bool painted;


    public HoldTrail(int lane)
    {
        this.lane = lane;
        palette = ColorsByLane[lane];
        AddVisualChild(visual);
        IsHitTestVisible = false;
        UseLayoutRounding = false;
        System.Windows.Controls.Panel.SetZIndex(this, -1);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => index == 0 ? visual : throw new ArgumentOutOfRangeException(nameof(index));

    public void Paint(Path head, double top, double bottom, bool holding, double time, bool reverse = false, int streakCombo = 0)
    {
        if (lit != holding)
        {
            lit = holding;
            head.Effect = holding ? palette.HeadGlow : null;
            head.Stroke = holding ? ComicArt.Paper : ComicArt.Ink;
        }
        if (HoldTrailSlice.Clip(top, bottom, Height) is not { } slice || Width <= 0)
        {
            if (painted) { using var clear = visual.RenderOpen(); }
            painted = false;
            return;
        }

        painted = true;
        double x = Width / 2;
        var pattern = HoldArrowPattern.Create(top, bottom, Width);
        double first = pattern.FirstVisible(slice);
        bool motion = SystemParameters.ClientAreaAnimation;
        double shimmer = HoldTrailSlice.SparklePhase(time, holding, motion);
        var (cos, sin) = Direction[lane];
        double streakIntensity = StreakWakeParticle.Intensity(streakCombo);
        using var draw = visual.RenderOpen();
        draw.PushClip(new RectangleGeometry(new Rect(0,
            reverse ? Height - slice.Bottom : slice.Top, Width, slice.Length)));
        for (double index = first; ; index++)
        {
            double center = pattern.Center(index);
            if (center + pattern.Size / 2 <= slice.Top) break;
            double y = HoldArrowPattern.Present(center, Height, reverse);
            bool tip = index == 0 && slice.ShowCap;
            double sheen = motion ? .5 + .5 * Math.Cos(Math.Tau * (shimmer + index * .29)) : .57;
            double opacity = tip ? 1 : (holding ? .70 : .45) + .24 * sheen;
            double size = pattern.Size * (tip ? 1 : .93);
            draw.PushOpacity(opacity);
            draw.PushTransform(new MatrixTransform(cos * size, sin * size, -sin * size, cos * size, x, y));
            draw.DrawGeometry(null, holding ? palette.ActiveHalo : palette.IdleHalo, Arrow);
            draw.DrawGeometry(holding ? palette.ActiveCore : palette.IdleCore,
                tip ? palette.TailEdge : holding ? palette.ActiveEdge : palette.IdleEdge, Arrow);
            draw.Pop();
            draw.Pop();
            if (pattern.Size >= 10)
            {
                double side = index % 2 == 0 ? -.23 : .23;
                DrawSpark(draw, x + side * pattern.Size, y - pattern.Size * .15,
                    Math.Clamp(pattern.Size * (holding ? .052 : .036), 1, 5), (holding ? .65 : .40) + .30 * sheen);
                // The linked tail arrows get their own little wake as well as
                // the full-size note head. The tail slice still owns clipping.
                if (motion && streakCombo >= 10)
                {
                    double behind = reverse ? -1 : 1;
                    for (int spark = 0; spark < (streakCombo >= 100 ? 3 : streakCombo >= 25 ? 2 : 1); spark++)
                    {
                        double dotX = x - side * pattern.Size * (1.42 + spark * .24);
                        double dotY = y + behind * pattern.Size * (.16 + (.16 + .045 * streakIntensity) * spark + .065 * sheen);
                        DrawSpark(draw, dotX, dotY, Math.Clamp(pattern.Size * (.045 + .020 * streakIntensity - .008 * spark), 1, 5),
                            (.45 - .085 * spark) + .29 * sheen + .19 * streakIntensity);
                    }
                }
            }
        }
        draw.Pop();
    }

    private static Geometry NormalizeArrow()
    {
        var geometry = ComicArt.Arrow.Clone();
        var bounds = geometry.Bounds;
        geometry.Transform = new MatrixTransform(1 / bounds.Width, 0, 0, 1 / bounds.Height,
            -bounds.Left / bounds.Width - .5, -bounds.Top / bounds.Height - .5);
        geometry.Freeze();
        return geometry;
    }

    private static void DrawSpark(DrawingContext draw, double x, double y, double radius, double opacity)
    {
        draw.PushOpacity(opacity);
        draw.PushTransform(new MatrixTransform(radius, 0, 0, radius, x, y));
        draw.DrawGeometry(ComicArt.Paper, null, Star);
        draw.Pop();
        draw.Pop();
    }

    private static Geometry MakeStar()
    {
        var geometry = Geometry.Parse("M 0,-1.4 L .25,-.26 1,0 .25,.26 0,1.4 -.25,.26 -1,0 -.25,-.26 Z");
        geometry.Freeze();
        return geometry;
    }

    private static Palette CreatePalette(int lane)
    {
        Color hue = ((SolidColorBrush)ComicArt.Lane(lane)).Color;
        Color At(byte a) => Color.FromArgb(a, hue.R, hue.G, hue.B);
        Pen Line(Brush brush, double width)
        {
            var pen = new Pen(brush, width) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pen;
        }
        Brush Paint(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        var glow = new DropShadowEffect { Color = hue, BlurRadius = 14, ShadowDepth = 0, Opacity = .9 };
        glow.Freeze();
        return new(
            Line(Paint(At(75)), .12), Line(Paint(At(154)), .14),
            Line(Paint(At(235)), .046), Line(ComicArt.Paper, .045), Line(ComicArt.Paper, .062),
            Paint(At(44)), Paint(At(126)), glow);
    }
}
