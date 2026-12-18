using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ShapePath = System.Windows.Shapes.Path;

namespace PacDancegameDemo;

// This is a scripted preview, not a live Round. Share the real gameplay art and
// HUD controls without routing inputs, loading a song, or writing a score.
internal sealed class AttractLessonView : Grid
{
    private static readonly string[] Headlines = ["STEP ON THE BEAT", "HOLD THAT PANEL", "LAND TOGETHER"];
    private static readonly string[] Captions =
    [
        "Step when the moving arrow\nlines up with the target.",
        "Keep your foot down until the\nlast trailing arrow reaches the target.",
        "When two arrows line up,\nstep on both panels together."
    ];
    private static readonly Point[] PadOffsets = [new(0, 61), new(61, 122), new(61, 0), new(122, 61)];
    private static readonly double[] Angles = [-90, 180, 0, 90];
    private static readonly Brush Ink = Paint(236, 13, 11, 31), PanelRim = Paint(202, 87, 237, 232),
        Warm = Paint(255, 255, 220, 129), Cyan = Paint(255, 104, 241, 255), LaneRule = Paint(71, 177, 195, 245),
        PadRest = Paint(255, 23, 32, 62), PadDown = Paint(255, 48, 62, 90);
    private static readonly LaneLayout Lane = new(482, 329);
    private const double PadTile = 58;

    private readonly Canvas lesson = new();
    private readonly Canvas ready = new();
    private readonly TextBlock lessonNumber, headline, caption;
    private readonly CabinetType judgment = new() { GlyphHeight = 34 };
    private readonly CabinetType score = new() { GlyphHeight = 33, Foreground = Cyan };
    private readonly CabinetCombo combo = new() { Width = 288, Height = 62 };
    private readonly Grid judgmentBand = new() { Width = 290, Height = 52, IsHitTestVisible = false };
    private readonly ShapePath[] targets = new ShapePath[4], notes = new ShapePath[4], padArrows = new ShapePath[4];
    private readonly Border[] padTiles = new Border[4];
    private readonly TranslateTransform[] noteMotion = new TranslateTransform[4];
    private readonly HoldTrail hold = new(1) { Width = Lane.ArrowSize, Height = Lane.Height, Visibility = Visibility.Hidden };
    private AttractLessonFrame? shown;

    public AttractLessonView()
    {
        IsHitTestVisible = false;
        Focusable = false;
        ClipToBounds = true;
        var cabinet = new Canvas { Width = 948, Height = 454 };
        Children.Add(new Viewbox { Child = cabinet, Stretch = Stretch.Uniform });
        Add(cabinet, lesson, 0, 0, 948, 454);
        Add(cabinet, ready, 0, 0, 948, 454);

        Add(lesson, Panel("#E510243D", PanelRim, 12), 14, 10, 390, 434);
        Add(lesson, Rail(), 15, 10, 388, 5);
        lessonNumber = Text("", 16, Cyan);
        headline = Text("", 34, Warm, arcade: true);
        caption = Text("", 23, Brushes.White);
        Add(lesson, lessonNumber, 27, 31, 364, 23);
        Add(lesson, Fit(headline, 46), 31, 62, 356, 46);
        Add(lesson, caption, 29, 115, 360, 76);
        Add(lesson, Text("WATCH THE DANCE PAD", 15, Cyan), 27, 397, 364, 24);

        Add(lesson, Panel("#E80D0B1F", Warm, 10), 111, 202, 196, 190);
        Add(lesson, Panel("#FF152237", LaneRule, 7), 180, 269, PadTile, PadTile);
        for (int lane = 0; lane < 4; lane++)
        {
            var offset = PadOffsets[lane];
            double x = 119 + offset.X, y = 208 + offset.Y;
            var tile = padTiles[lane] = Panel("#FF17203E", LaneRule, 6);
            Add(lesson, tile, x, y, PadTile, PadTile);
            var padArrow = padArrows[lane] = ComicArt.NewArrow(lane, receptor: true);
            padArrow.RenderTransform = new RotateTransform(Angles[lane], 20, 20);
            Add(lesson, padArrow, x + 9, y + 9, 40, 40);
        }

        var field = new Canvas { Width = Lane.Width, Height = Lane.Height, ClipToBounds = true, Background = StageBackdrop() };
        Add(lesson, field, 445, 56);
        Add(lesson, Panel("#00000000", LaneRule, 5), 445, 56, Lane.Width, Lane.Height);
        PutStageLights(field);
        var shade = new Rectangle();
        shade.SetResourceReference(Shape.FillProperty, "VideoStageShade");
        Add(field, shade, 0, 0, Lane.Width, Lane.Height);

        double laneWidth = Lane.Width / 4;
        for (int lane = 0; lane < 4; lane++)
        {
            var wash = new Rectangle { Fill = ComicArt.Lane(lane), Opacity = .05 };
            Add(field, wash, lane * laneWidth, 0, laneWidth, Lane.Height);
            if (lane > 0) Add(field, new Rectangle { Fill = LaneRule }, lane * laneWidth, 0, 1, Lane.Height);
        }
        Add(field, new Rectangle { Fill = Paint(141, 217, 237, 255) }, 0, Lane.TargetBeam, Lane.Width, 2);

        Add(field, hold, Lane.Center(1) - Lane.ArrowSize / 2, 0);
        for (int lane = 0; lane < 4; lane++)
        {
            double x = Lane.Center(lane) - Lane.ArrowSize / 2;
            var receptor = targets[lane] = ComicArt.NewArrow(lane, receptor: true);
            receptor.RenderTransform = new RotateTransform(Angles[lane], Lane.ArrowSize / 2, Lane.ArrowSize / 2);
            var note = notes[lane] = ComicArt.NewArrow(lane, receptor: false);
            var transform = new TransformGroup();
            transform.Children.Add(new RotateTransform(Angles[lane], Lane.ArrowSize / 2, Lane.ArrowSize / 2));
            transform.Children.Add(noteMotion[lane] = new TranslateTransform());
            note.RenderTransform = transform;
            Add(field, note, x, 0, Lane.ArrowSize, Lane.ArrowSize);
            Add(field, receptor, x, Lane.Target - Lane.ArrowSize / 2, Lane.ArrowSize, Lane.ArrowSize);
        }

        var hud = PlayfieldReadouts.At(Lane);
        judgmentBand.Children.Add(new ShapePath { Data = ComicArt.Burst, Stretch = Stretch.Fill,
            Fill = Paint(157, 49, 19, 73), Stroke = Warm, StrokeThickness = 1.6 });
        var glyphs = Fit(judgment, 42);
        glyphs.Margin = new Thickness(13, 2, 13, 2);
        judgmentBand.Children.Add(glyphs);
        Add(field, judgmentBand, (Lane.Width - 290) / 2, hud.Judgment);
        Add(field, combo, (Lane.Width - 288) / 2, hud.Combo);

        Add(lesson, Panel("#E80D0B1F", Warm, 5), 445, 10, Lane.Width, 40);
        Add(lesson, Text("GROOVE", 15, Cyan, arcade: true), 456, 17, 90, 25);
        Add(lesson, new Rectangle { Fill = Paint(255, 40, 53, 95) }, 553, 22, 358, 14);
        Add(lesson, new Rectangle { Fill = Brushes.GreenYellow }, 553, 22, 255, 14);
        Add(lesson, Rail(), 445, 391, Lane.Width, 4);
        Add(lesson, Panel("#E80D0B1F", Warm, 5), 445, 395, Lane.Width, 47);
        Add(lesson, Text("HOW TO PLAY", 16, Warm, arcade: true), 459, 407, 148, 25);
        Add(lesson, Fit(score, 42), 645, 397, 266, 42);

        BuildReadyCard();
        PaintFrame(AttractLesson.At(0, SystemParameters.ClientAreaAnimation), 0);
    }

    public void Tick(double elapsed)
    {
        var next = AttractLesson.At(elapsed, SystemParameters.ClientAreaAnimation);
        if (shown == next) return;
        PaintFrame(next, elapsed);
    }

    private void PaintFrame(AttractLessonFrame state, double elapsed)
    {
        bool changedScene = shown?.Scene != state.Scene;
        shown = state;
        bool done = state.Scene == 3;
        if (changedScene)
        {
            lesson.Visibility = done ? Visibility.Hidden : Visibility.Visible;
            ready.Visibility = done ? Visibility.Visible : Visibility.Hidden;
            if (!done)
            {
                lessonNumber.Text = $"HOW TO PLAY   /   0{state.Scene + 1}";
                headline.Text = Headlines[state.Scene];
                caption.Text = Captions[state.Scene];
            }
        }
        if (done) return;

        double center = Lane.Target + state.Approach * (state.Held ? 177 : 230);
        for (int lane = 0; lane < 4; lane++)
        {
            bool active = (state.Lanes & (1 << lane)) != 0;
            bool pressed = active && state.Hit;
            ComicArt.Light(targets[lane], lane, pressed);
            ComicArt.Light(padArrows[lane], lane, pressed);
            padTiles[lane].BorderBrush = active ? ComicArt.Lane(lane) : LaneRule;
            padTiles[lane].Background = pressed ? PadDown : PadRest;
            notes[lane].Visibility = active && state.Approach > 0 ? Visibility.Visible : Visibility.Hidden;
            noteMotion[lane].Y = center - Lane.ArrowSize / 2;
        }

        bool showTail = state.Held && state.Tail > 0.01;
        hold.Visibility = showTail ? Visibility.Visible : Visibility.Hidden;
        // When holding, the head stays at the receptor and the last arrow catches up.
        if (showTail)
            hold.Paint(notes[1], center, center + 96 * state.Tail, state.Hit, elapsed);
        var text = state.Feedback switch
        {
            AttractLessonFeedback.Perfect => "PERFECT",
            AttractLessonFeedback.Holding => "KEEP HOLDING",
            AttractLessonFeedback.HoldOk => "HOLD OK",
            _ => ""
        };
        if (judgment.Text != text) judgment.Text = text;
        judgment.Foreground = state.Feedback == AttractLessonFeedback.Perfect ? ComicArt.Judgment(Judge.Perfect) : Cyan;
        judgmentBand.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Hidden;
        combo.Count = state.Scene == 2 && state.Feedback == AttractLessonFeedback.Perfect ? 2 : 0;
        score.Text = state.Feedback switch
        {
            AttractLessonFeedback.Perfect when state.Scene == 2 => "00002000",
            AttractLessonFeedback.Perfect or AttractLessonFeedback.HoldOk => "00001000",
            _ => "00000000"
        };
    }

    private void BuildReadyCard()
    {
        Add(ready, Panel("#E510243D", PanelRim, 13), 103, 31, 742, 391);
        Add(ready, Rail(), 104, 31, 740, 6);
        Add(ready, Text("FREE PLAY  /  READY?", 22, Cyan, arcade: true), 132, 61, 684, 33);
        Add(ready, Fit(new CabinetType { Text = "STEP ON ANY PANEL", GlyphHeight = 58, Foreground = Warm }, 72),
            132, 104, 684, 72);
        Add(ready, Text("TO START", 40, Brushes.White, arcade: true), 132, 178, 684, 62);
        for (int lane = 0; lane < 4; lane++)
        {
            var note = ComicArt.NewArrow(lane, receptor: false);
            note.RenderTransform = new RotateTransform(Angles[lane], 31, 31);
            Add(ready, note, 319 + 82 * lane, 252, 62, 62);
        }
        Add(ready, Text("NEW HERE? CHOOSE FIRST STEP ON THE SONG WHEEL.", 20, Cyan), 127, 341, 694, 37);
    }

    private static TextBlock Text(string text, double size, Brush color, bool arcade = false)
    {
        var label = new TextBlock { Text = text, FontWeight = FontWeights.Black, FontSize = size,
            Foreground = color, TextAlignment = TextAlignment.Center };
        if (arcade) ComicArt.Lettering(label);
        return label;
    }

    private static Viewbox Fit(FrameworkElement child, double height) => new()
        { Child = child, Height = height, StretchDirection = StretchDirection.DownOnly };

    private static Border Panel(string fill, Brush rim, double corner) => new()
    {
        Background = (Brush)new BrushConverter().ConvertFromString(fill)!,
        BorderBrush = rim, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(corner)
    };

    private static Rectangle Rail()
    {
        var bar = new Rectangle { Fill = Warm, RadiusX = 2, RadiusY = 2 };
        bar.SetResourceReference(Shape.FillProperty, "ArcadeRail");
        return bar;
    }

    private static Brush StageBackdrop()
    {
        var brush = new LinearGradientBrush(Color.FromRgb(11, 26, 54), Color.FromRgb(66, 22, 84), 28);
        brush.GradientStops.Insert(1, new GradientStop(Color.FromRgb(11, 65, 87), .46));
        brush.Freeze();
        return brush;
    }

    private static void PutStageLights(Canvas field)
    {
        Add(field, new ShapePath { Data = Geometry.Parse("M27,0 H96 L390,329 H275 Z"),
            Fill = Paint(37, 90, 244, 255) }, 0, 0);
        Add(field, new ShapePath { Data = Geometry.Parse("M442,0 H475 L235,329 H166 Z"),
            Fill = Paint(31, 255, 112, 224) }, 0, 0);
    }

    private static void Add(Canvas host, FrameworkElement element, double x, double y, double? width = null, double? height = null)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        if (width.HasValue) element.Width = width.Value;
        if (height.HasValue) element.Height = height.Value;
        host.Children.Add(element);
    }

    private static SolidColorBrush Paint(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
