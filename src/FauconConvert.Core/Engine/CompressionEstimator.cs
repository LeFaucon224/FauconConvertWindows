using FauconConvert.Core.Models;

namespace FauconConvert.Core.Engine;

/// <summary>Calcule la taille visée et le débit vidéo correspondant.
/// Taille visée : débit vidéo = (taille × 8 ÷ durée) − débit du son, avec 3 % de marge.</summary>
public static class CompressionEstimator
{
    private const double AssumedAudioBitrateBitsPerSecond = 256_000.0;
    private const double MinimumVideoBitrateBitsPerSecond = 150_000.0;

    public static long EstimatedOutputSize(MediaFile source, CompressionPreset preset)
    {
        if (preset.TargetMegabytes is { } megabytes)
        {
            return (long)megabytes * 1_000_000;
        }

        if (preset.Level is { } level)
        {
            var fraction = (100 - level.ReductionPercent()) / 100.0;
            return (long)(source.FileSize * fraction);
        }

        return source.FileSize;
    }

    public static double TargetVideoBitrateBitsPerSecond(MediaFile source, CompressionPreset preset)
    {
        var targetBytes = EstimatedOutputSize(source, preset);
        var targetBits = targetBytes * 8.0;
        var audioBits = source.HasAudio ? AssumedAudioBitrateBitsPerSecond : 0.0;
        var duration = Math.Max(source.Duration, 1);
        var rawBitrate = targetBits / duration - audioBits;
        var withMargin = rawBitrate * 0.97;
        return Math.Max(withMargin, MinimumVideoBitrateBitsPerSecond);
    }

    /// <summary>Repère si la taille demandée donnerait une image trop dégradée
    /// (peu de bits par pixel), pour proposer une résolution plus basse.</summary>
    public static bool IsLikelyTooDegraded(MediaFile source, CompressionPreset preset)
    {
        if (source.Width <= 0 || source.Height <= 0 || source.FrameRate <= 0)
        {
            return false;
        }

        var bitrate = TargetVideoBitrateBitsPerSecond(source, preset);
        var pixelsPerSecond = source.Width * source.Height * source.FrameRate;
        var bitsPerPixel = bitrate / pixelsPerSecond;
        return bitsPerPixel < 0.03;
    }
}
