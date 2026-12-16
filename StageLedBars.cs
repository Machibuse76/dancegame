using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

/// <summary>Decorative edge rails; never measure or hit-test the playfield.</summary>
internal sealed class StageLedBars : FrameworkElement
{
    public const double EdgeInset = 2, RailWidth = 15, RequiredDuoMargin = EdgeInset + RailWidth + 3;
    private static readonly Brush Housing = Make(222, 15, 9, 35);
    private static readonly Pen Rim = MakeRim();
    private static readonly Brush Off = Make(255, 36, 24, 61);
    private static readonly Brush Glint = Make(75, 255, 246, 226);
    private static readonly Brush[] Bass = [Make(255, 244, 76, 158), Make(255, 255, 128, 87), Make(255, 255, 207, 104)];
    private static readonly Brush[] Music = [Make(255, 72, 235, 206), Make(255, 102, 185, 255), Make(255, 211, 162, 255)];
    private int left, right;
    private bool enabled;

    public StageLedBars()
    {
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
    }

    public void Paint(double bass, double music, bool enabled)
    {
        bool animated = enabled && SystemParameters.ClientAreaAnimation;
        int newLeft = animated ? Quantize(bass) : 0;
        int newRight = animated ? Quantize(music) : 0;
        if (this.enabled == enabled && left == newLeft && right == newRight) return;
        this.enabled = enabled;
        left = newLeft;
        right = newRight;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!enabled || RenderSize.Width < 100 || RenderSize.Height < 80) return;
        double height = Math.Min(RenderSize.Height - 24, RenderSize.Height * .86);
        double top = (RenderSize.Height - height) / 2;
        int segments = Math.Clamp((int)(height / 13), 4, 32);
        DrawRail(dc, EdgeInset, top, height, segments, left, Bass);
        DrawRail(dc, RenderSize.Width - EdgeInset - RailWidth, top, height, segments, right, Music);
    }

    private static void DrawRail(DrawingContext dc, double x, double y, double height, int count, int level, Brush[] palette)
    {
        const double width = RailWidth, cap = 5;
        dc.DrawRoundedRectangle(Housing, Rim, new Rect(x, y, width, height), 4, 4);
        double pitch = (height - 2 * cap) / count;
        double ledHeight = Math.Clamp(pitch - 2.0, 2, 16);
        int litCount = (int)Math.Round(level * count / 32d);
        // A tiny pilot stays on between hits; strength is in the height, not a strobe.
        for (int i = 0; i < count; i++)
        {
            double bottom = y + height - cap - i * pitch;
            double ledY = bottom - (pitch + ledHeight) / 2;
            bool lit = i < litCount;
            Brush face = lit || i == 0 ? palette[Math.Min(2, i * 3 / count)] : Off;
            if (!lit && i == 0) dc.PushOpacity(.44);
            dc.DrawRoundedRectangle(face, null, new Rect(x + 2, ledY, width - 4, ledHeight), 1.25, 1.25);
            if (lit) dc.DrawRoundedRectangle(Glint, null, new Rect(x + 3, ledY + 1, width - 6, 1), .5, .5);
            if (!lit && i == 0) dc.Pop();
        }
    }

    private static int Quantize(double level) => double.IsFinite(level)
        ? (int)Math.Round(Math.Clamp(level, 0, 1) * 32) : 0;

    private static Brush Make(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen MakeRim()
    {
        var pen = new Pen(Make(175, 129, 96, 175), 1);
        pen.Freeze();
        return pen;
    }
}
