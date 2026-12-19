namespace PacDancegameDemo;

// Lane geometry comes from the field viewport, never from a moving note or the HUD.
internal readonly record struct LaneLayout(double Width, double Height, bool Reverse = false)
{
    public bool Ready => Width > 0 && Height > 80;
    public double ArrowSize => Math.Clamp(Width / 4 - 18, 25, 100);
    public double StandardTarget => Math.Clamp(Height * .14, 54, 96);
    public double Target => Present(StandardTarget);
    public double TargetBeam => Present(StandardTarget + ArrowSize * .52);
    public double Present(double standardY) => Reverse ? Height - standardY : standardY;
    public double Center(int lane) => (lane + .5) * Width / 4;
    public double Speed(double approach) => (Height - StandardTarget + ArrowSize / 2) / approach;
    public double StandardNote(double secondsToHit, double approach) => StandardTarget + secondsToHit * Speed(approach);
    public double NoteCenter(double secondsToHit, double approach) => Present(StandardNote(secondsToHit, approach));
}

// Compute the board and side readouts from the window's stage viewport only.
// No WPF DesiredSize, text width, song aspect ratio, or streak state enters here.
internal readonly record struct StageViewport(double Width, double Height)
{
    public const double MarginX = 18, MarginY = 7, Gap = 10;
    public const double BorderX = 3, BorderY = 1, MaxBoardWidth = 920, ScoreRailHeight = 43;
    public double HudWidth => Math.Min(Math.Clamp(Math.Floor(Width * .105), 108, 188), Math.Max(0, (Width - 2 * (MarginX + Gap)) / 3));
    public double BoardWidth => Math.Max(0, Math.Min(MaxBoardWidth, Width - 2 * (MarginX + Gap + HudWidth)));
    public double BoardHeight => Math.Max(0, Height - 2 * MarginY - ScoreRailHeight);
    public double ScoreTop => MarginY + BoardHeight;
    public double BoardLeft => (Width - BoardWidth) / 2;
    public double LeftHud => BoardLeft - Gap - HudWidth;
    public double RightHud => BoardLeft + BoardWidth + Gap;
    public LaneLayout Lanes => new(Math.Max(0, BoardWidth - 2 * BorderX), Math.Max(0, BoardHeight - 2 * BorderY));
    public double NoteLeft(int lane) => Lanes.Center(lane) - Lanes.ArrowSize / 2;
}

internal readonly record struct PlayfieldReadouts(double Judgment, double Combo, double Timing, double Milestone)
{
    public const double MilestoneHeight = 30;

    public static PlayfieldReadouts At(LaneLayout field)
    {
        double first = field.Height * .28;
        if (!field.Reverse)
            first = Math.Max(first, field.Target + field.ArrowSize / 2 + 5);
        first = Math.Clamp(first, 0, Math.Max(0, field.Height - 138 - MilestoneHeight));
        return new(first, first + 52, first + 118, first + 138);
    }
}

// Windows can repeat or slightly correct position samples between frames. Smooth only
// the visual clock; judgement and score still use the actual audio position.
internal sealed class ScrollClock
{
    private bool initialized;
    private double lastWall, anchorWall, audioAnchor;
    public double Time { get; private set; }

    public void Reset() => initialized = false;

    public double Advance(double audio, double wall)
    {
        if (!double.IsFinite(audio) || !double.IsFinite(wall)) return Time;
        if (!initialized)
        {
            initialized = true;
            lastWall = anchorWall = wall;
            audioAnchor = Time = audio;
            return Time;
        }
        double dt = Math.Max(0, wall - lastWall);
        lastWall = Math.Max(lastWall, wall);
        if (audio > audioAnchor + .0001)
        {
            audioAnchor = audio;
            anchorWall = wall;
        }
        // Estimate between samples; stop extrapolating after 40 ms if playback stalls.
        double estimated = audioAnchor + Math.Clamp(wall - anchorWall, 0, .040);
        double predicted = Time + dt;
        double adjustment = Math.Clamp((estimated - predicted) * .16, -dt * .50, dt * .70);
        Time = Math.Max(Time, Math.Min(predicted + adjustment, audioAnchor + .040));
        return Time;
    }
}

internal sealed class Streak
{
    private static readonly int[] Levels = [10, 25, 50, 100];
    public int Count { get; private set; }
    public int Tier { get; private set; }
    public static int MilestoneTier(int combo) => Array.IndexOf(Levels, combo) + 1;
    public int Milestone => Tier == 0 ? 0 : Levels[Tier - 1];
    public int? Next => Tier < Levels.Length ? Levels[Tier] : null;

    // The game already counts judged steps, not key presses; completed holds are
    // one step and a miss resets the chain. This is presentation state only.
    public bool Update(int combo)
    {
        int old = Tier;
        Count = Math.Max(combo, 0);
        Tier = 0;
        while (Tier < Levels.Length && Count >= Levels[Tier]) Tier++;
        return Tier > old;
    }
}

// The half-pixel inset keeps the housing's one-DIP rim inside the stage clip.
internal readonly record struct LedRailLayout(double Height, int Count)
{
    public const double RimInset = .5, Cap = 3;
    public const int LevelSteps = 128;
    public double Top => RimInset;
    public double Pitch => (Height - 2 * Cap) / Count;
    public double SegmentHeight => Pitch - 2;
    public double SegmentTop(int index) => Top + Height - Cap - (index + 1) * Pitch + 1;
    public int LitCount(int level) => (int)Math.Round(Math.Clamp(level, 0, LevelSteps) * Count / (double)LevelSteps);

    public static LedRailLayout? ForHeight(double stageHeight)
    {
        if (!double.IsFinite(stageHeight) || stageHeight < 80) return null;
        double height = stageHeight - 2 * RimInset;
        int count = (int)Math.Clamp(Math.Round((height - 2 * Cap) / 13), 4, LevelSteps);
        return new(height, count);
    }
}

// Geometry and clock for cosmetic hold trails. No scoring or lane inputs.
internal readonly record struct HoldTrailSlice(double Top, double Bottom, bool ShowCap)
{
    public double Length => Bottom - Top;

    public static HoldTrailSlice? Clip(double head, double tail, double height)
    {
        if (!double.IsFinite(head) || !double.IsFinite(tail) || !double.IsFinite(height) || height <= 0) return null;
        double start = Math.Max(0, head), end = Math.Min(height, tail);
        return end - start > .1 ? new(start, end, tail <= height) : null;
    }

    public static double SparklePhase(double time, bool held, bool motion)
    {
        double t = motion && double.IsFinite(time) ? time * (held ? .87 : .52) : 0;
        return t - Math.Floor(t);
    }
}

// Each mark is anchored to the chart tail, not to the clipping edge or
// animation phase. Mirroring changes position only, not arrow direction.
internal readonly record struct HoldArrowPattern(double Size, double Stride, double TailCenter)
{
    public static HoldArrowPattern Create(double top, double bottom, double width)
    {
        double size = Math.Min(bottom - top, width * .77);
        return new(size, size * .84, bottom - size / 2);
    }

    public double FirstVisible(HoldTrailSlice slice) =>
        Math.Max(0, Math.Ceiling((TailCenter - slice.Bottom - Size / 2) / Stride));

    public double Center(double index) => TailCenter - index * Stride;
    public static double Present(double center, double height, bool reverse) => reverse ? height - center : center;
}

// Particle coordinates are in a 100-unit arrow box. The wake stays inside
// that note's lane and mirrors behind it when the scroll direction changes.
internal readonly record struct StreakWakeParticle(double X, double Y, double Radius, double Opacity, bool Glint)
{
    public static double Intensity(int combo)
    {
        if (combo <= 10) return 0;
        if (combo <= 100) return .78 * (combo - 10) / 90;
        return .78 + .22 * (Math.Min(combo, 400) - 100) / 300;
    }

    public static IEnumerable<StreakWakeParticle> Pattern(int tier, int lane, bool reverse)
    {
        if (tier is < 1 or > 4 || lane is < 0 or > 3) yield break;
        int count = 8 + 6 * tier;
        for (int i = 0; i < count; i++)
        {
            double progress = (i + .35) / count;
            double spread = (20 + 16 * Math.Sin(i * 2.13 + lane * .73)) * (1 - .58 * progress);
            double x = 50 + (i % 2 == 0 ? spread : -spread);
            double y = 72 + progress * (54 + 17 * tier);
            double size = (2.05 + (i % 4) * .70 + tier * .30) * (1 - .50 * progress);
            yield return new(x, reverse ? 100 - y : y, size, .93 - .57 * progress, i % (tier >= 3 ? 2 : 3) == 0);
        }
    }
}

// A low-density, normalized field so ambience is independent of chart motion.
internal readonly record struct LaneStreakParticle(double X, double Y, double Radius, double Opacity, double Angle)
{
    private const int MaxPerLane = 48;
    public static int Count(int combo)
    {
        if (combo < 10) return 0;
        // Add particles between milestones and keep building after 100.
        // Limit each player to 192 small particles for long charts.
        return combo <= 100 ? 8 + (combo - 10) * 2 / 7
            : Math.Min(MaxPerLane, 33 + (combo - 100) / 20);
    }
    public static double TintOpacity(int tier) => tier switch { 1 => .12, 2 => .15, 3 => .19, 4 => .23, _ => 0 };

    public static LaneStreakParticle At(int tier, int lane, int index, double seconds, bool reverse)
    {
        if (tier is < 1 or > 4 || lane is < 0 or > 3 || index < 0 || index >= MaxPerLane || !double.IsFinite(seconds)) return default;
        double offset = index * .61803398875 + lane * .372 + .13;
        double cycle = offset + seconds * (.10 + .018 * (index % 4));
        double travel = cycle - Math.Floor(cycle);
        double y = .94 - .87 * travel;
        double sway = Math.Sin(seconds * .92 + offset * Math.Tau);
        double x = (index % 2 == 0 ? .16 : .84) + .075 * sway;
        double taper = Math.Min(1, Math.Min(travel, 1 - travel) * 5);
        double radius = (1.15 + .28 * tier + .32 * (index % 3)) * (.74 + .26 * taper);
        double opacity = (.16 + .061 * tier) * taper;
        double angle = sway * .8 + offset;
        return new(x, reverse ? 1 - y : y, radius, opacity, reverse ? -angle : angle);
    }
}

// Keep the celebration beside the hit line, where the player is looking.
internal readonly record struct MilestoneBand(double Top, double Height)
{
    public double Bottom => Top + Height;

    // Mirror placement, but keep the sprites upright in both scroll directions.
    public static MilestoneBand At(LaneLayout field)
    {
        double height = Math.Min(165, field.Height * .41);
        double top = Math.Clamp(field.StandardTarget - height * .34, 0, field.Height - height);
        return new(field.Reverse ? field.Present(top + height) : top, height);
    }
}

internal enum MilestoneMotif { Sparks, Lightning, Fire, Confetti }

internal readonly record struct MilestoneFrame(MilestoneMotif Motif, double Progress, double Opacity, bool Animated)
{
    public static MilestoneFrame? At(int tier, double elapsed, bool enabled, bool animated)
    {
        if (!enabled || tier is < 1 or > 4 || !double.IsFinite(elapsed) || elapsed < 0) return null;
        double duration = tier switch { 1 => .72, 2 => .92, 3 => 1.36, _ => 1.58 };
        double progress = elapsed / duration;
        if (progress >= 1) return null;
        if (!animated) return new((MilestoneMotif)(tier - 1), .25, .64, false);
        double fadeIn = Math.Clamp(progress / .15, 0, 1);
        double fadeOut = Math.Clamp((1 - progress) / .41, 0, 1);
        return new((MilestoneMotif)(tier - 1), progress, fadeIn * fadeOut * .84, true);
    }

    public int LampCount => Motif == MilestoneMotif.Confetti ? 11 : Motif == MilestoneMotif.Fire ? 9 : 7;

    public double LampLevel(int index)
    {
        if (index < 0 || index >= LampCount) return 0;
        if (!Animated) return .60;
        // One upward sweep, with the bulbs staying softly lit behind it.
        double distance = Math.Clamp(Progress / .69, 0, 1.1) - index / (double)(LampCount - 1);
        return .16 + .84 * Math.Clamp((distance + .06) / .16, 0, 1);
    }

    public static double EdgeWidth(double fieldWidth) =>
        double.IsFinite(fieldWidth) ? Math.Clamp(fieldWidth * .095, 0, 54) : 0;
}


internal static class MultiplierPresentation
{
    public static string Tag(Round? player, bool live) => live && player is { Failed: false } ? player.MultiplierTag : "";
}
