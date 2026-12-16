namespace PacDancegameDemo.Models;

public sealed class SongItem
{
    public required string Name { get; init; }
    public required string FilePath { get; init; }
    public string? ChartPath { get; init; }
    public double PracticeBpm { get; init; } = 120;
    public double FirstBeat { get; init; }
    public bool IsDemo { get; init; }
    public double? PreviewStart { get; init; }
    public double? PreviewLength { get; init; }
    public string? ImagePath { get; init; }
    public string? VideoPath { get; init; }
    public List<string> BackgroundImages { get; init; } = new();
}
