using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace PacDancegameDemo;

internal sealed class AttractLessonView : FrameworkElement
{
    private static readonly string[] Headlines = ["STEP ON THE BEAT", "HOLD THAT PANEL", "LAND TOGETHER", "STEP ON ANY PANEL"];
    private static readonly string[] Captions = ["Step when the moving arrow lines up.", "Keep your foot down until the tail ends.", "Hit both panels at the same time.", "TO START"];
    private static readonly string[] Glyphs = ["←", "↓", "↑", "→"];
    private static readonly Point[] PadOffsets = [new(0, 67), new(67, 134), new(67, 0), new(134, 67)];
    private static readonly Brush[] ColorsByLane = [Brushes.Turquoise, Brushes.Gold, Brushes.Plum, Brushes.HotPink];
    private static readonly Brush Ink = Paint(20, 12, 49), Panel = Paint(41, 25, 74), Frame = Paint(102, 76, 151);
    private AttractLessonFrame state;

    public AttractLessonView()
    {
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
    }

    public void Tick(double elapsed)
    {
        var next = AttractLesson.At(elapsed, SystemParameters.ClientAreaAnimation);
        if (state == next) return;
        state = next;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double scale = Math.Min(ActualWidth / 880, ActualHeight / 470);
        if (scale <= 0) return;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, (ActualWidth - 880 * scale) / 2, (ActualHeight - 470 * scale) / 2));
        Box(dc, 20, 15, 840, 440, Ink, Brushes.Gold, 28);
        Label(dc, state.Scene == 3 ? "READY?" : $"HOW TO PLAY   /   {state.Scene + 1} OF 3", 440, 37, 24, Brushes.Turquoise);
        Label(dc, Headlines[state.Scene], 440, state.Scene == 3 ? 146 : 76, 54, Brushes.Gold);
        Label(dc, Captions[state.Scene], 440, state.Scene == 3 ? 222 : 146, state.Scene == 3 ? 42 : 25, Brushes.White);
        if (state.Scene != 3)
        {
            Label(dc, "DANCE PAD", 236, 183, 17, Brushes.Turquoise);
            Label(dc, "MATCH THE ARROWS", 637, 183, 17, Brushes.Turquoise);
            DrawPad(dc);
            DrawLanes(dc);
        }
        else
        {
            Label(dc, "NEW HERE?  TRY FIRST STEP", 440, 308, 24, Brushes.Turquoise);
            Label(dc, "ON THE SONG WHEEL:  HOLD ←, THEN HOLD →", 440, 349, 18, Brushes.White);
        }
        dc.Pop();
    }

    private void DrawPad(DrawingContext dc)
    {
        Box(dc, 129, 206, 214, 214, Panel, Frame, 14);
        Box(dc, 203, 280, 65, 65, Ink, Frame, 7);
        for (int lane = 0; lane < 4; lane++)
        {
            var point = PadOffsets[lane];
            double x = 136 + point.X, y = 213 + point.Y;
            bool active = Active(lane);
            var accent = ColorsByLane[lane];
            Box(dc, x, y, 65, 65, active && state.Hit ? accent : Ink, active ? accent : Frame, 7);
            Label(dc, Glyphs[lane], x + 32.5, y + 7, 38, active && state.Hit ? Ink : active ? accent : Brushes.White);
        }
    }

    private void DrawLanes(DrawingContext dc)
    {
        Box(dc, 495, 206, 284, 214, Panel, Frame, 14);
        if (state.Hit) Label(dc, state.Held ? "KEEP HOLDING" : "ON THE BEAT!", 637, 382, 16, Brushes.Gold);
        for (int lane = 0; lane < 4; lane++)
        {
            double x = 510 + lane * 64;
            var accent = ColorsByLane[lane];
            Box(dc, x, 222, 61, 156, Ink, Frame, 6);
            Box(dc, x + 7, 229, 47, 38, Active(lane) && state.Hit ? accent : Panel, Active(lane) ? accent : Frame, 6);
            Label(dc, Glyphs[lane], x + 30, 226, 31, Active(lane) && state.Hit ? Ink : Brushes.White);
            if (!Active(lane)) continue;
            double y = 229 + state.Approach * (state.Held ? 60 : 110);
            if (state.Held && state.Tail > .01)
                Box(dc, x + 23, y + 27, 15, (26 + 24 * state.Approach) * state.Tail, accent, accent, 5);
            if (!state.Hit && state.Approach > .01)
            {
                Box(dc, x + 8, y, 45, 38, accent, accent, 6);
                Label(dc, Glyphs[lane], x + 30, y - 2, 29, Ink);
            }
        }
    }

    private bool Active(int lane) => (state.Lanes & (1 << lane)) != 0;

    private void Label(DrawingContext dc, string text, double x, double y, double size, Brush color)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal),
            size, color, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(formatted, new Point(x - formatted.Width / 2, y));
    }

    private static void Box(DrawingContext dc, double x, double y, double width, double height, Brush fill, Brush stroke, double corner) =>
        dc.DrawRoundedRectangle(fill, new Pen(stroke, 2), new Rect(x, y, width, height), corner, corner);

    private static Brush Paint(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
