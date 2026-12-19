using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace PacDancegameDemo;

// Presentation only: the main window owns the clock, input and the independent rounds.
internal sealed class DuoDeck
{
    private const double HeaderHeight = 46, FooterHeight = 43;
    private static readonly double[] Angles = [-90, 180, 0, 90];
    private static readonly Brush[] StreakColors = [Brushes.Transparent, Brushes.Aqua, Brushes.GreenYellow, Brushes.Orange, Brushes.HotPink];
    private static readonly Brush Dark = Paint(221, 13, 11, 31);
    private readonly Canvas field = new() { ClipToBounds = true, UseLayoutRounding = false };
    private readonly Canvas notes = new() { IsHitTestVisible = false, UseLayoutRounding = false };
    private readonly Canvas targets = new() { IsHitTestVisible = false };
    private readonly Rectangle[] lanes = new Rectangle[4];
    private readonly Path[] receptors = new Path[4];
    private readonly bool[] down = new bool[4];
    private readonly Border frame = new() { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), IsHitTestVisible = false };
    private readonly Rectangle rail = new() { Height = 4, Opacity = 0 };
    private readonly Rectangle targetLine = new() { Height = 2 };
    private readonly StackPanel scorePanel = new();
    private readonly Border footer = new() { Height = FooterHeight, Background = Dark,
        BorderBrush = Brushes.SandyBrown, BorderThickness = new Thickness(0, 2, 0, 0) };
    private readonly TextBlock player = Label(16);
    private readonly TextBlock chart = Label(14);
    private readonly CabinetType score = new();
    private readonly TextBlock arcadeCaption = Label(11);
    private readonly TextBlock grooveStatus = Label(12);
    private readonly bool demoCaption;
    private readonly CabinetCombo combo = new() { Width = 288, Height = 64 };
    private readonly TextBlock timingCue = Label(16);
    private readonly CabinetType feedback = new() { GlyphHeight = 39, Height = 50 };
    private readonly Path feedbackBurst = new()
    {
        Data = ComicArt.Burst, Stretch = Stretch.Fill, Stroke = Brushes.Gold,
        StrokeThickness = 1.8, Fill = Paint(112, 37, 15, 51), Height = 55, IsHitTestVisible = false
    };
    private readonly CabinetType cue = new() { GlyphHeight = 18, Height = 26 };
    private readonly ProgressBar life = new() { Minimum = 0, Maximum = 1, Height = 6 };
    private readonly Dictionary<PlayStep, Note> visible = new();
    private readonly List<PlayStep> expired = new();
    private readonly Streak streak = new();
    private readonly MilestoneBurst streakBurst = new();
    private readonly LaneStreakParticles laneStreak = new() { Name = "DeckLaneStreak" };
    private readonly HitParticleLayer particles = new();
    public bool HitParticles { get; set; } = true;
    private readonly Brush accent;
    private readonly Rectangle backgroundShade = new() { IsHitTestVisible = false };
    private PlayerOptions modifiers = new();
    private LaneLayout layout;
    private Round? round;
    private int nextVisible;
    private bool failed, showStreakEffects;
    private double feedbackUntil, cueAt = -1;

    public Canvas View { get; } = new() { ClipToBounds = true, IsHitTestVisible = false, UseLayoutRounding = false };

    private sealed class Note
    {
        public required Path Head { get; init; }
        public required RotateTransform Rotation { get; init; }
        public TranslateTransform Motion { get; } = new();
        public HoldTrail? Tail { get; init; }
        public StreakArrowTrail? StreakTrail;
    }

    public DuoDeck(int playerNumber, string? caption = null)
    {
        demoCaption = caption is not null;
        accent = playerNumber == 1 ? ComicArt.Lane(0) : ComicArt.Lane(3);
        foreach (var label in new[] { player, chart, timingCue }) ComicArt.Lettering(label);
        player.Text = caption ?? $"PLAYER {playerNumber:00}";
        player.Foreground = accent;
        chart.Foreground = playerNumber == 1 ? Brushes.LightPink : Brushes.GreenYellow;
        score.Foreground = playerNumber == 1 ? Brushes.Cyan : Brushes.Orange;
        score.GlyphHeight = demoCaption ? 21 : 36;
        arcadeCaption.TextAlignment = TextAlignment.Right;
        chart.TextTrimming = TextTrimming.CharacterEllipsis;
        arcadeCaption.Text = "ARCADE SCORE";
        arcadeCaption.Foreground = Brushes.LightSteelBlue;
        arcadeCaption.Margin = new Thickness(0, 2, 0, 0);
        cue.Opacity = 0;
        timingCue.TextAlignment = TextAlignment.Center;
        scorePanel.Children.Add(new Viewbox { Child = score, Height = demoCaption ? 26 : 40,
            StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right });
        if (demoCaption) scorePanel.Children.Add(arcadeCaption);
        grooveStatus.TextAlignment = TextAlignment.Right;
        Canvas.SetRight(grooveStatus, 12);
        Canvas.SetTop(grooveStatus, 5);
        life.Foreground = accent;
        life.Background = Paint(255, 39, 49, 76);
        View.Children.Add(new Border { Background = Dark, BorderBrush = Brushes.SandyBrown, BorderThickness = new Thickness(0, 0, 0, 2), CornerRadius = new CornerRadius(12, 12, 0, 0), Child = new Canvas { Children = { player, grooveStatus, life } }, Name = "DeckHeader", Height = HeaderHeight });
        View.Children.Add(field);
        footer.Child = new Canvas { Children = { chart, scorePanel } };
        View.Children.Add(footer);
        field.Background = Brushes.Transparent;
        field.Children.Add(backgroundShade);
        for (int i = 0; i < 4; i++)
        {
            lanes[i] = new Rectangle { Fill = Paint((byte)(i % 2 == 0 ? 8 : 3), 122, 157, 224), Stroke = Paint(38, 168, 186, 234), StrokeThickness = .5 };
            field.Children.Add(lanes[i]);
            receptors[i] = ComicArt.NewArrow(i, true);
            targets.Children.Add(receptors[i]);
        }
        targetLine.Fill = accent;
        targetLine.Opacity = .32;
        field.Children.Add(laneStreak);
        field.Children.Add(targetLine);
        field.Children.Add(rail);
        field.Children.Add(streakBurst);
        field.Children.Add(particles);
        field.Children.Add(notes);
        field.Children.Add(targets);
        field.Children.Add(feedbackBurst);
        field.Children.Add(feedback);
        feedbackBurst.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(TextBlock.Text))
        {
            Source = feedback, Converter = ComicArt.NonemptyText
        });
        field.Children.Add(combo);
        field.Children.Add(timingCue);
        field.Children.Add(cue);
        frame.BorderBrush = Paint(64, 180, 171, 220);
        View.Children.Add(frame);
    }

    public void Begin(Round round, string chartLabel, PlayerOptions? options = null)
    {
        Clear();
        this.round = round;
        modifiers = options ?? new();
        backgroundShade.Fill = Paint(modifiers.BackgroundAlpha, 5, 8, 19);
        chart.Text = chartLabel;
        WriteScore();
    }

    public void Resize(double width, double height)
    {
        width = Math.Max(0, width);
        height = Math.Max(0, height);
        View.Width = frame.Width = width;
        View.Height = frame.Height = height;
        ((FrameworkElement)View.Children[0]).Width = width;
        field.Width = width;
        field.Height = Math.Max(0, height - HeaderHeight - FooterHeight);
        footer.Width = width;
        Canvas.SetTop(footer, Math.Max(0, height - FooterHeight));
        Canvas.SetTop(field, HeaderHeight);
        Canvas.SetLeft(player, 12);
        Canvas.SetTop(player, 4);
        life.Width = Math.Max(0, width - 24);
        Canvas.SetLeft(life, 12);
        Canvas.SetTop(life, 26);
        Canvas.SetTop(chart, 10);
        Canvas.SetLeft(chart, 12);
        chart.Width = Math.Max(0, width * .39 - 12);
        scorePanel.Width = Math.Max(0, width * .59 - 12);
        Canvas.SetLeft(scorePanel, width * .41);
        Canvas.SetTop(scorePanel, 0);
        notes.Width = targets.Width = streakBurst.Width = laneStreak.Width = particles.Width = field.Width;
        notes.Height = targets.Height = streakBurst.Height = laneStreak.Height = particles.Height = field.Height;
        layout = new(field.Width, field.Height, modifiers.Reverse);
        backgroundShade.Width = field.Width;
        backgroundShade.Height = field.Height;
        double laneWidth = width / 4;
        for (int i = 0; i < 4; i++)
        {
            lanes[i].Width = laneWidth;
            lanes[i].Height = field.Height;
            Canvas.SetLeft(lanes[i], i * laneWidth);
            receptors[i].Width = receptors[i].Height = layout.ArrowSize;
            receptors[i].RenderTransform = new RotateTransform(Angles[i], layout.ArrowSize / 2, layout.ArrowSize / 2);
            Canvas.SetLeft(receptors[i], layout.Center(i) - layout.ArrowSize / 2);
            Canvas.SetTop(receptors[i], layout.Target - layout.ArrowSize / 2);
        }
        rail.Width = targetLine.Width = timingCue.Width = cue.Width = width;
        Canvas.SetTop(targetLine, layout.TargetBeam);
        Canvas.SetTop(rail, layout.Reverse ? field.Height - rail.Height : 0);
        feedbackBurst.Width = Math.Min(288, width * .85);
        Canvas.SetLeft(feedbackBurst, (width - feedbackBurst.Width) / 2);
        feedback.Width = Math.Min(width, 268);
        Canvas.SetLeft(feedback, (width - feedback.Width) / 2);
        var hud = PlayfieldReadouts.At(layout);
        Canvas.SetTop(feedbackBurst, hud.Judgment - 3);
        Canvas.SetTop(feedback, hud.Judgment + 3);
        combo.Width = Math.Min(width, 288);
        Canvas.SetLeft(combo, (width - combo.Width) / 2);
        Canvas.SetTop(combo, hud.Combo);
        Canvas.SetTop(timingCue, hud.Timing);
        Canvas.SetTop(cue, hud.Milestone);
        foreach (var pair in visible) Place(pair.Key.Note.Lane, pair.Value);
    }

    public void Render(double visualTime, double approach, double wallTime)
    {
        if (round is null || !layout.Ready || failed) return;
        particles.Tick(layout, wallTime, HitParticles);
        if (wallTime >= feedbackUntil) feedback.Text = timingCue.Text = "";
        bool active = showStreakEffects && streak.Tier > 0;
        int effectTier = active && SystemParameters.ClientAreaAnimation ? streak.Tier : 0;
        double elapsed = wallTime - cueAt;
        laneStreak.Paint(layout, active ? streak.Tier : 0, streak.Count, wallTime);
        streakBurst.Paint(layout, streak.Tier, elapsed, active && cueAt >= 0);
        cue.Opacity = active && cueAt >= 0 ? Math.Clamp((1.2 - elapsed) / .4, 0, 1) : 0;
        rail.Opacity = active ? .55 + .35 * Math.Clamp(1 - elapsed / .6, 0, 1) : 0;
        approach = Math.Max(.15, approach);
        while (nextVisible < round.Steps.Count && round.Steps[nextVisible].Note.Time <= visualTime + approach)
        {
            PlayStep step = round.Steps[nextVisible++];
            if (step.State == StepState.Done) continue;
            int lane = step.Note.Lane;
            var visual = new Note
            {
                Head = ComicArt.NewArrow(lane, false),
                Rotation = new RotateTransform(Angles[lane]),
                Tail = step.Note.Tail.HasValue ? new HoldTrail(lane) : null
            };
            visual.Head.RenderTransform = new TransformGroup { Children = { visual.Rotation, visual.Motion } };
            if (visual.Tail is { } tail) notes.Children.Add(tail);
            notes.Children.Add(visual.Head);
            visible.Add(step, visual);
            Place(lane, visual);
        }
        expired.Clear();
        foreach (var (step, visual) in visible)
        {
            if (step.State == StepState.Done)
            {
                notes.Children.Remove(visual.Head);
                if (visual.StreakTrail is { } trail) notes.Children.Remove(trail);
                if (visual.Tail is { } tail) notes.Children.Remove(tail);
                expired.Add(step);
                continue;
            }
            double center = step.State == StepState.Holding ? layout.StandardTarget : layout.StandardNote(step.Note.Time - visualTime, approach);
            visual.Motion.Y = layout.Present(center) - layout.ArrowSize / 2;
            StreakArrowTrail.Update(notes, ref visual.StreakTrail, visual.Head, visual.Motion,
                step.Note.Lane, effectTier, wallTime, step.Note.Time, layout.Reverse, streak.Count);
            if (visual.Tail is { } ribbon && step.Note.Tail is { } end)
                ribbon.Paint(visual.Head, center, layout.StandardNote(end - visualTime, approach),
                    step.State == StepState.Holding, visualTime, layout.Reverse, effectTier > 0 ? streak.Count : 0);
        }
        foreach (var step in expired) visible.Remove(step);
    }

    public void SetPressed(int lane, bool pressed)
    {
        if (lane < 0 || lane >= 4 || down[lane] == pressed) return;
        down[lane] = pressed;
        ComicArt.Light(receptors[lane], lane, pressed && !failed);
    }

    public void Judged(Judge judge, bool hold, bool streakEffects, double wallTime, bool showHit = true)
    {
        if (round is null || failed) return;
        showStreakEffects = streakEffects;
        if (HitParticles && showHit) particles.Emit(round.LastJudgedLane, judge, hold, wallTime, round.LastTimingError);
        feedback.Text = hold ? "HOLD OK" : judge.ToString().ToUpperInvariant();
        feedback.Foreground = ComicArt.Judgment(judge);
        feedbackUntil = wallTime + .62;
        bool milestone = streak.Update(round.Combo);
        combo.Count = round.Combo;
        timingCue.Text = round.LastTimingError is double delta && Math.Abs(delta) >= Round.TimingReadoutWindow
            ? $"{(delta < 0 ? "EARLY" : "LATE")} {Math.Abs(delta * 1000):0} ms" : "";
        if (milestone)
        {
            cueAt = wallTime;
            cue.Text = streak.Tier == 4 ? "100 COMBO FEVER" : $"{streak.Milestone} STREAK";
            cue.Foreground = rail.Fill = StreakColors[streak.Tier];
        }
        else if (streak.Tier == 0) { cueAt = -1; streakBurst.Clear(); laneStreak.Clear(); }
        WriteScore();
    }

    public void ClearHitParticles() => particles.Clear();

    public void MarkFailed()
    {
        failed = true;
        particles.Clear();
        notes.Children.Clear();
        visible.Clear();
        for (int i = 0; i < 4; i++) SetPressed(i, false);
        feedback.Text = "FAILED";
        feedback.Foreground = Brushes.HotPink;
        combo.Count = 0;
        timingCue.Text = "";
        rail.Opacity = cue.Opacity = 0;
        streakBurst.Clear();
        laneStreak.Clear();
        WriteScore();
    }

    public void Clear()
    {
        failed = false;
        particles.Clear();
        round = null;
        nextVisible = 0;
        notes.Children.Clear();
        visible.Clear();
        expired.Clear();
        for (int i = 0; i < 4; i++) SetPressed(i, false);
        combo.Count = 0;
        feedback.Text = timingCue.Text = cue.Text = chart.Text = "";
        streak.Update(0);
        showStreakEffects = false;
        rail.Opacity = cue.Opacity = 0;
        streakBurst.Clear();
        laneStreak.Clear();
        cueAt = -1;
        SetGrooveReaction(GrooveFrame.Normal);
        WriteScore();
    }

    private void WriteScore()
    {
        score.Text = (round?.ArcadeScore ?? 0).ToString("00000000");
        if (demoCaption)
        {
            string tag = MultiplierPresentation.Tag(round, true);
            arcadeCaption.Text = tag.Length == 0 ? "ARCADE SCORE" : $"{tag} COMBO";
            arcadeCaption.Foreground = tag.Length == 0 ? Brushes.LightSteelBlue : Brushes.Gold;
        }
        life.Value = round?.Life ?? .65;
        if (demoCaption) life.Foreground = life.Value < .25 ? Brushes.HotPink : accent;
    }

    public void SetGrooveReaction(GrooveFrame reaction)
    {
        // The autoplay demo owns its score caption; these are live-player cues.
        if (demoCaption) return;
        life.Opacity = reaction.Opacity;
        (grooveStatus.Text, grooveStatus.Foreground, life.Foreground) = reaction.Moment switch
        {
            GrooveMoment.Danger => ("DANGER", Brushes.HotPink, Brushes.HotPink),
            GrooveMoment.Comeback => ("YOU'RE BACK!", Brushes.Gold, Brushes.Gold),
            _ => ("", Brushes.LightSteelBlue, accent)
        };
    }

    private void Place(int lane, Note note)
    {
        double size = layout.ArrowSize;
        note.Head.Width = note.Head.Height = size;
        note.Rotation.CenterX = note.Rotation.CenterY = size / 2;
        double left = layout.Center(lane) - size / 2;
        Canvas.SetLeft(note.Head, left);
        note.StreakTrail?.Resize(size, left);
        if (note.Tail is not { } tail) return;
        tail.Width = size;
        tail.Height = layout.Height;
        Canvas.SetLeft(tail, layout.Center(lane) - size / 2);
    }

    private static TextBlock Label(double size) => new()
    {
        FontSize = size,
        FontWeight = FontWeights.Bold,
        Foreground = Brushes.White,
        TextTrimming = TextTrimming.CharacterEllipsis,
        FontFamily = new FontFamily("Bahnschrift, Segoe UI")
    };

    private static Brush Paint(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }
}
