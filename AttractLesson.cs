namespace PacDancegameDemo;

internal enum AttractLessonFeedback { None, Perfect, Holding, HoldOk }

internal readonly record struct AttractLessonFrame(int Scene, int Lanes, bool Held, bool Hit, double Approach, double Tail = 1)
{
    public AttractLessonFeedback Feedback => Scene == 3 || Approach > 0 ? AttractLessonFeedback.None
        : !Held ? AttractLessonFeedback.Perfect
        : Tail <= 0 ? AttractLessonFeedback.HoldOk : AttractLessonFeedback.Holding;
}

internal static class AttractLesson
{
    public const double Duration = 11;
    public static AttractLessonFrame At(double elapsed, bool animated)
    {
        double time = double.IsFinite(elapsed) ? Math.Clamp(elapsed, 0, Duration) : 0;
        if (time >= 9) return new(3, 0, false, false, 0);
        int scene = (int)(time / 3);
        double local = time - 3 * scene;
        int lanes = scene switch { 0 => 4, 1 => 2, _ => 9 };
        bool hit = !animated || (local >= 1.45 && local < (scene == 1 ? 2.55 : 1.97));
        return new(scene, lanes, scene == 1, hit, animated ? Math.Max(0, 1 - local / 1.45) : 0,
            animated ? Math.Clamp(1 - (local - 1.45) / 1.1, 0, 1) : 1);
    }
}


// At startup the lesson plays before any candidate. A candidate repeating marks the next lap;
// failed candidates get skipped by the playlist, so they cannot cause repeated instruction cards.
internal sealed class AttractLessonCycle
{
    private readonly HashSet<AttractCandidate> shown = [];
    public bool Before(AttractCandidate candidate)
    {
        if (shown.Add(candidate)) return false;
        shown.Clear();
        shown.Add(candidate);
        return true;
    }

    public void Reset() => shown.Clear();
}
