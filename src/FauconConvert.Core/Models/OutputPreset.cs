namespace FauconConvert.Core.Models;

public enum OutputFormat
{
    Mp4,
    Mov,
    Mkv,
    WebM,
    Avi,
    Gif,
}

public enum VideoResolution
{
    Original,
    Uhd4K,
    FullHd,
    Hd,
    Sd,
}

public enum VideoCodecChoice
{
    H264,
    H265,
}

public static class OutputFormatExtensions
{
    public static string FileExtension(this OutputFormat format) => format switch
    {
        OutputFormat.Mp4 => "mp4",
        OutputFormat.Mov => "mov",
        OutputFormat.Mkv => "mkv",
        OutputFormat.WebM => "webm",
        OutputFormat.Avi => "avi",
        OutputFormat.Gif => "gif",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    public static string Title(this OutputFormat format) =>
        format == OutputFormat.WebM ? "WebM" : format.ToString().ToUpperInvariant();
}

public static class VideoResolutionExtensions
{
    /// <summary>Hauteur visée en pixels, ou nul pour garder la taille d'origine.</summary>
    public static int? TargetHeight(this VideoResolution resolution) => resolution switch
    {
        VideoResolution.Original => null,
        VideoResolution.Uhd4K => 2160,
        VideoResolution.FullHd => 1080,
        VideoResolution.Hd => 720,
        VideoResolution.Sd => 480,
        _ => throw new ArgumentOutOfRangeException(nameof(resolution)),
    };
}

/// <summary>« Conversion directe » (RG) : copie sans recompression quand le
/// format de sortie accepte les codecs d'origine, seulement si résolution,
/// codec et qualité sont restés sur « original ».</summary>
public sealed record OutputPreset
{
    public OutputFormat Format { get; init; } = OutputFormat.Mp4;
    public VideoResolution Resolution { get; init; } = VideoResolution.Original;
    public VideoCodecChoice VideoCodec { get; init; } = VideoCodecChoice.H264;
    public bool UseDirectCopyWhenPossible { get; init; } = true;
}
