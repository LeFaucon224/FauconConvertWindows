namespace FauconConvert.Core.Models;

public sealed record MergePreset
{
    public OutputFormat Format { get; init; } = OutputFormat.Mp4;
    public VideoResolution Resolution { get; init; } = VideoResolution.FullHd;
    public VideoCodecChoice VideoCodec { get; init; } = VideoCodecChoice.H264;
    public string OutputName { get; init; } = "Fusion";
}

public static class MergeCompatibility
{
    /// <summary>Même codec, même taille, même cadence : assemblage direct possible.</summary>
    public static bool CanConcatenateDirectly(IReadOnlyList<MediaFile> sources)
    {
        if (sources.Count == 0)
        {
            return false;
        }

        var first = sources[0];
        return sources.All(source =>
            source.VideoCodec == first.VideoCodec
            && source.Width == first.Width
            && source.Height == first.Height
            && Math.Abs(source.FrameRate - first.FrameRate) < 0.1);
    }

    /// <summary>La vidéo (parmi plusieurs) dont la résolution diffère de la première, s'il y en a une.</summary>
    public static MediaFile? FirstMismatchedSize(IReadOnlyList<MediaFile> sources)
    {
        if (sources.Count == 0)
        {
            return null;
        }

        var first = sources[0];
        return sources.FirstOrDefault(source => source.Width != first.Width || source.Height != first.Height);
    }
}
