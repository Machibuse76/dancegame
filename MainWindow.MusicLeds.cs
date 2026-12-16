using System.Windows;

namespace PacDancegameDemo;

public partial class MainWindow
{
    private const int OptionMusicLeds = 24;
    private readonly SongLedReader stageLedReader = new();
    private readonly LedResponse stageLedResponse = new();

    private void OpenStageLeds(string actualSource, double length)
    {
        if (timing.MusicLeds && SystemParameters.ClientAreaAnimation)
            stageLedReader.Begin(actualSource, length);
    }

    private void UpdateStageLeds(double position)
    {
        var sample = started && IsActive ? stageLedReader.At(position) : default;
        var levels = stageLedResponse.Update(sample, interfaceClock.Elapsed.TotalSeconds);
        StageLeds.Paint(levels.Bass, levels.Music, timing.MusicLeds);
    }

    private void StopStageLeds()
    {
        stageLedReader.Dispose();
        stageLedResponse.Reset();
        StageLeds.Paint(0, 0, timing.MusicLeds);
    }

    private void SetMusicLeds(bool enabled)
    {
        timing.MusicLeds = enabled;
        timing.Save();
        attractDemo.MusicLeds = enabled;
    }
}
