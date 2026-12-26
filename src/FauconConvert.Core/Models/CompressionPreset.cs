namespace FauconConvert.Core.Models;

public enum CompressionLevel
{
    Light,
    Balanced,
    Strong,
}

public static class CompressionLevelExtensions
{
    public static string Title(this CompressionLevel level) => level switch
    {
        CompressionLevel.Light => "Légère",
        CompressionLevel.Balanced => "Équilibrée",
        CompressionLevel.Strong => "Forte",
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };

    public static int ReductionPercent(this CompressionLevel level) => level switch
    {
        CompressionLevel.Light => 40,
        CompressionLevel.Balanced => 70,
        CompressionLevel.Strong => 85,
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };
}

/// <summary>L'un ou l'autre : un niveau, ou une taille maximale par vidéo (en Mo).</summary>
public sealed record CompressionPreset
{
    public CompressionLevel? Level { get; init; } = CompressionLevel.Balanced;
    public int? TargetMegabytes { get; init; }
    public VideoResolution Resolution { get; init; } = VideoResolution.Original;
    public VideoCodecChoice VideoCodec { get; init; } = VideoCodecChoice.H264;
}
