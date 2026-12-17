namespace PacDancegameDemo;

public partial class MainWindow
{
    private RunCallout? pendingRunResult, pendingVoicedResult;
    private double lastRunWarning = double.NegativeInfinity;

    private void PlayRunCallout(string key)
    {
        if (RunCallout.Find(key) is not { } cue) return;
        if (cue.ResultRank > 0)
        {
            pendingRunResult = RunCallout.Prefer(pendingRunResult, cue);
            if (callouts.Run(cue) is not null) pendingVoicedResult = RunCallout.Prefer(pendingVoicedResult, cue);
            return;
        }

        double now = interfaceClock.Elapsed.TotalSeconds;
        if (!IsActive || now - lastRunWarning < .65) return; // One cabinet, even when both pads hit danger together.
        lastRunWarning = now;
        cabinetSounds.Play(cue.Sound);
        announcer.Play(callouts.Run(cue));
    }

    private void PlayResultsAudio()
    {
        var result = resultFailed ? null : pendingRunResult;
        var voice = resultFailed ? null : pendingVoicedResult;
        pendingRunResult = pendingVoicedResult = null;
        cabinetSounds.Play(extraEarned ? CabinetCue.Extra : result?.Sound ?? (resultFailed ? CabinetCue.Fail : CabinetCue.Clear));
        announcer.Play((voice is null ? null : callouts.Run(voice)) ?? callouts.Result(resultFailed));
    }
}
