using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Path = System.Windows.Shapes.Path;

namespace PacDancegameDemo;

// A fixed-size visual layer: draw the ribbon in field coordinates instead of
// stretching a bitmap or relaying out WPF elements as the tail scrolls.
internal sealed class HoldTrail : FrameworkElement
{
    private sealed record Palette(Brush IdleHalo, Brush ActiveHalo, Brush IdleCore, Brush ActiveCore, Brush Tip, Effect HeadGlow);
    private static readonly Palette[] ColorsByLane = Enumerable.Range(0, 4).Select(CreatePalette).ToArray();
    private static readonly Geometry Star = MakeStar();
    private readonly DrawingVisual visual = new();
    private readonly Palette palette;
    private readonly int lane;
    private bool lit;
    private bool painted;
    private MatrixTransform? flip;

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

    public void Paint(Path head, double top, double bottom, bool holding, double time, bool reverse = false)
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
        double x = Width / 2, width = Width * .54;
        using var draw = visual.RenderOpen();
        if (reverse)
        {
            if (flip is null || flip.Matrix.OffsetY != Height)
            {
                flip = new MatrixTransform(1, 0, 0, -1, 0, Height);
                flip.Freeze();
            }
            draw.PushTransform(flip);
        }
        draw.DrawRoundedRectangle(holding ? palette.ActiveHalo : palette.IdleHalo, null,
            new Rect(x - width * .76, slice.Top, width * 1.52, slice.Length), width * .35, width * .35);
        draw.DrawRoundedRectangle(holding ? palette.ActiveCore : palette.IdleCore, null,
            new Rect(x - width / 2, slice.Top, width, slice.Length), width * .19, width * .19);

        bool motion = SystemParameters.ClientAreaAnimation;
        double shimmer = HoldTrailSlice.SparklePhase(time, holding, motion);
        double spacing = Math.Clamp(Width * .46, 25, 47);
        // The sparks keep a consistent size and drift along the tail. They do
        // not scale with the hold's length or change the note renderer's bounds.
        double baseY = slice.Top + 5, offset = shimmer * spacing;
        for (double y = baseY + offset - spacing; y < slice.Bottom - 5; y += spacing)
        {
            if (y <= baseY) continue;
            double side = Math.Sin(y / spacing * 2.13 + lane * 1.2);
            double fade = Math.Clamp(Math.Min(y - slice.Top, slice.Bottom - y) / 13, 0, 1);
            double size = Math.Clamp(Width * (holding ? .062 : .041), 2, 6);
            DrawSpark(draw, x + side * width * .39, y, size, (holding ? .93 : .72) * fade);
        }
        if (slice.ShowCap)
        {
            double radius = Math.Max(2, width * .32);
            draw.DrawEllipse(palette.Tip, null, new Point(x, Math.Max(slice.Top, slice.Bottom - radius)), radius, radius * .48);
        }
        if (reverse) draw.Pop();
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
        Brush Beam(params (Color Color, double Offset)[] stops)
        {
            var brush = new LinearGradientBrush { StartPoint = new(0, .5), EndPoint = new(1, .5) };
            foreach (var (color, offset) in stops) brush.GradientStops.Add(new(color, offset));
            brush.Freeze();
            return brush;
        }
        var glow = new DropShadowEffect { Color = hue, BlurRadius = 14, ShadowDepth = 0, Opacity = .9 };
        glow.Freeze();
        return new(
            Beam((At(0), 0), (At(128), .5), (At(0), 1)),
            Beam((At(0), 0), (At(225), .5), (At(0), 1)),
            Beam((At(95), 0), (At(234), .28), (Color.FromArgb(205, 255, 248, 231), .5), (At(234), .72), (At(95), 1)),
            Beam((At(170), 0), (hue, .22), (System.Windows.Media.Colors.White, .5), (hue, .78), (At(170), 1)),
            Beam((At(255), 0), (System.Windows.Media.Colors.White, .5), (At(255), 1)),
            glow);
    }
}
