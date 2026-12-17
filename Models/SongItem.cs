namespace PacDancegameDemo.Models;

public sealed class SongItem
{
    public required string Name { get; init; }
    public required string FilePath { get; init; }
    public string? ChartPath { get; init; }
    public double PracticeBpm { get; init; } = 120;
    public double FirstBeat { get; init; }
    public bool ConfiguredBpm { get; init; }
    public bool ConfiguredFirstBeat { get; init; }
    internal IReadOnlyList<string> PlaybackFiles => VideoPath is { Length: > 0 } video &&
        !string.Equals(video, FilePath, StringComparison.OrdinalIgnoreCase) ? [video, FilePath] : [FilePath];
    public bool IsDemo { get; init; }
    internal IReadOnlyList<Chart>? BuiltInCharts { get; init; }
    internal string? TrainingTip { get; init; }
    public double? PreviewStart { get; init; }
    public double? PreviewLength { get; init; }
    public double? AttractStart { get; init; }
    public double? AttractLength { get; init; }
    public string? ImagePath { get; init; }
    public string? VideoPath { get; init; }
    public List<string> BackgroundImages { get; init; } = new();
}
