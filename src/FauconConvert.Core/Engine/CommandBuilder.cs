using System.Globalization;
using FauconConvert.Core.Models;

namespace FauconConvert.Core.Engine;

public sealed record FFmpegPlan(IReadOnlyList<string> Arguments, bool IsDirectCopy);

/// <summary>Construit le tableau d'arguments FFmpeg pour une conversion,
/// jamais une ligne de commande (RG : ArgumentList uniquement, pour que les
/// noms de fichiers avec espaces, accents ou lettres russes fonctionnent).
/// Décide seul de la conversion directe (copie) ou de la recompression.</summary>
public sealed class CommandBuilder(EncoderDetector encoderDetector)
{
    private static readonly HashSet<string> Mp4CompatibleVideoCodecs = ["h264", "hevc"];
    private static readonly HashSet<string> AacCodecs = ["aac"];
    private static readonly HashSet<string> WebMCompatibleVideoCodecs = ["vp8", "vp9"];
    private static readonly HashSet<string> WebMCompatibleAudioCodecs = ["opus", "vorbis"];
    private static readonly HashSet<string> AviCompatibleAudioCodecs = ["mp3"];

    public async Task<FFmpegPlan> BuildConvertPlanAsync(
        MediaFile source,
        OutputPreset preset,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        return preset.Format switch
        {
            OutputFormat.Mp4 or OutputFormat.Mov =>
                await BuildQuickTimeFamilyPlanAsync(source, preset, outputPath, cancellationToken),
            OutputFormat.Mkv => await BuildMkvPlanAsync(source, preset, outputPath, cancellationToken),
            OutputFormat.WebM => BuildWebMPlan(source, preset, outputPath),
            OutputFormat.Avi => BuildAviPlan(source, preset, outputPath),
            OutputFormat.Gif => BuildGifPlan(source, outputPath),
            _ => throw new NotSupportedException(
                $"Le format {preset.Format} n'est pas encore pris en charge (voir le plan de développement)."),
        };
    }

    /// <summary>MP4 et MOV : même famille de conteneur (H.264 ou H.265, AAC).</summary>
    private async Task<FFmpegPlan> BuildQuickTimeFamilyPlanAsync(
        MediaFile source,
        OutputPreset preset,
        string outputPath,
        CancellationToken cancellationToken)
    {
        var videoIsCompatible = source.VideoCodec is not null && Mp4CompatibleVideoCodecs.Contains(source.VideoCodec);

        if (preset.UseDirectCopyWhenPossible && videoIsCompatible)
        {
            var directArgs = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
            var audioIsCompatible = !source.HasAudio || source.AudioTracks.All(track => AacCodecs.Contains(track.Codec));

            if (source.HasAudio)
            {
                directArgs.Add("-map");
                directArgs.Add("0:a?");
            }

            if (audioIsCompatible)
            {
                directArgs.Add("-c");
                directArgs.Add("copy");
            }
            else
            {
                directArgs.AddRange(["-c:v", "copy", "-c:a", "aac", "-b:a", "256k"]);
            }

            if (source.VideoCodec == "hevc")
            {
                directArgs.AddRange(["-tag:v", "hvc1"]);
            }

            directArgs.AddRange(["-movflags", "+faststart", outputPath]);
            return new FFmpegPlan(directArgs, true);
        }

        var args = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
        if (source.HasAudio)
        {
            args.Add("-map");
            args.Add("0:a?");
        }

        var encoder = await ResolveEncoderAsync(preset.VideoCodec, cancellationToken);
        var targetHeight = EffectiveHeight(source, preset.Resolution);

        args.Add("-c:v");
        args.Add(encoder);
        args.Add("-b:v");
        args.Add(Bitrate(targetHeight));
        args.Add("-pix_fmt");
        args.Add(encoder == "libopenh264" ? "yuv420p" : "nv12");

        if (preset.VideoCodec == VideoCodecChoice.H265 && encoder != "libopenh264")
        {
            args.AddRange(["-tag:v", "hvc1"]);
        }

        if (ScaleFilter(source, preset.Resolution) is { } scale)
        {
            args.Add("-vf");
            args.Add(scale);
        }

        if (source.HasAudio)
        {
            args.AddRange(["-c:a", "aac", "-b:a", "256k"]);
        }

        args.AddRange(["-movflags", "+faststart", outputPath]);
        return new FFmpegPlan(args, false);
    }

    /// <summary>MKV accepte presque n'importe quel codec : la copie directe
    /// est donc toujours possible, quelle que soit la vidéo d'origine.</summary>
    private async Task<FFmpegPlan> BuildMkvPlanAsync(
        MediaFile source,
        OutputPreset preset,
        string outputPath,
        CancellationToken cancellationToken)
    {
        if (preset.UseDirectCopyWhenPossible)
        {
            var directArgs = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
            if (source.HasAudio)
            {
                directArgs.Add("-map");
                directArgs.Add("0:a?");
            }

            directArgs.AddRange(["-c", "copy", outputPath]);
            return new FFmpegPlan(directArgs, true);
        }

        var args = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
        if (source.HasAudio)
        {
            args.Add("-map");
            args.Add("0:a?");
        }

        var encoder = await ResolveEncoderAsync(preset.VideoCodec, cancellationToken);
        var targetHeight = EffectiveHeight(source, preset.Resolution);

        args.AddRange(["-c:v", encoder, "-b:v", Bitrate(targetHeight)]);
        args.Add("-pix_fmt");
        args.Add(encoder == "libopenh264" ? "yuv420p" : "nv12");

        if (preset.VideoCodec == VideoCodecChoice.H265 && encoder != "libopenh264")
        {
            args.AddRange(["-tag:v", "hvc1"]);
        }

        if (ScaleFilter(source, preset.Resolution) is { } scale)
        {
            args.Add("-vf");
            args.Add(scale);
        }

        if (source.HasAudio)
        {
            args.AddRange(["-c:a", "aac", "-b:a", "256k"]);
        }

        args.Add(outputPath);
        return new FFmpegPlan(args, false);
    }

    /// <summary>WebM : VP9 et Opus uniquement.</summary>
    private static FFmpegPlan BuildWebMPlan(MediaFile source, OutputPreset preset, string outputPath)
    {
        var videoIsCompatible = source.VideoCodec is not null && WebMCompatibleVideoCodecs.Contains(source.VideoCodec);

        if (preset.UseDirectCopyWhenPossible && videoIsCompatible)
        {
            var directArgs = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
            var audioIsCompatible = !source.HasAudio || source.AudioTracks.All(track => WebMCompatibleAudioCodecs.Contains(track.Codec));

            if (source.HasAudio)
            {
                directArgs.Add("-map");
                directArgs.Add("0:a?");
            }

            if (audioIsCompatible)
            {
                directArgs.AddRange(["-c", "copy"]);
            }
            else
            {
                directArgs.AddRange(["-c:v", "copy", "-c:a", "libopus", "-b:a", "128k"]);
            }

            directArgs.Add(outputPath);
            return new FFmpegPlan(directArgs, true);
        }

        var args = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
        if (source.HasAudio)
        {
            args.Add("-map");
            args.Add("0:a?");
        }

        args.AddRange(["-c:v", "libvpx-vp9", "-crf", "32", "-b:v", "0", "-row-mt", "1"]);

        if (ScaleFilter(source, preset.Resolution) is { } scale)
        {
            args.Add("-vf");
            args.Add(scale);
        }

        if (source.HasAudio)
        {
            args.AddRange(["-c:a", "libopus", "-b:a", "128k"]);
        }

        args.Add(outputPath);
        return new FFmpegPlan(args, false);
    }

    /// <summary>AVI : MPEG-4 et MP3, pour les anciens lecteurs.</summary>
    private static FFmpegPlan BuildAviPlan(MediaFile source, OutputPreset preset, string outputPath)
    {
        var videoIsCompatible = source.VideoCodec == "mpeg4";

        if (preset.UseDirectCopyWhenPossible && videoIsCompatible)
        {
            var directArgs = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
            var audioIsCompatible = !source.HasAudio || source.AudioTracks.All(track => AviCompatibleAudioCodecs.Contains(track.Codec));

            if (source.HasAudio)
            {
                directArgs.Add("-map");
                directArgs.Add("0:a?");
            }

            if (audioIsCompatible)
            {
                directArgs.AddRange(["-c", "copy"]);
            }
            else
            {
                directArgs.AddRange(["-c:v", "copy", "-c:a", "libmp3lame", "-b:a", "192k"]);
            }

            directArgs.Add(outputPath);
            return new FFmpegPlan(directArgs, true);
        }

        var args = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0" };
        if (source.HasAudio)
        {
            args.Add("-map");
            args.Add("0:a?");
        }

        args.AddRange(["-c:v", "mpeg4", "-q:v", "4"]);

        if (ScaleFilter(source, preset.Resolution) is { } scale)
        {
            args.Add("-vf");
            args.Add(scale);
        }

        if (source.HasAudio)
        {
            args.AddRange(["-c:a", "libmp3lame", "-b:a", "192k"]);
        }

        args.Add(outputPath);
        return new FFmpegPlan(args, false);
    }

    /// <summary>GIF : palette de 256 couleurs, jamais de son.</summary>
    private static FFmpegPlan BuildGifPlan(MediaFile source, string outputPath)
    {
        const string filter = "fps=12,scale=480:-1:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse";
        var args = new List<string> { "-y", "-i", source.Path, "-vf", filter, "-an", outputPath };
        return new FFmpegPlan(args, false);
    }

    /// <summary>Retirer le son : crée une copie muette, sans jamais
    /// recompresser l'image (le conteneur de sortie reste celui d'origine).</summary>
    public static FFmpegPlan BuildRemoveAudioPlan(MediaFile source, string outputPath)
    {
        var args = new List<string> { "-y", "-i", source.Path, "-map", "0:v:0", "-c", "copy", "-an", outputPath };
        return new FFmpegPlan(args, true);
    }

    /// <summary>Extraire le son : la piste choisie, éventuellement découpée,
    /// avec équilibrage du volume et fondu facultatifs.</summary>
    public static FFmpegPlan BuildAudioPlan(
        MediaFile source,
        AudioOutputPreset preset,
        (double Start, double End)? trimRange,
        string outputPath)
    {
        var args = new List<string> { "-y" };

        if (trimRange is { } range)
        {
            args.Add("-ss");
            args.Add(range.Start.ToString(CultureInfo.InvariantCulture));
        }

        args.Add("-i");
        args.Add(source.Path);

        if (trimRange is { } sameRange)
        {
            args.Add("-t");
            args.Add((sameRange.End - sameRange.Start).ToString(CultureInfo.InvariantCulture));
        }

        args.AddRange(["-vn", "-map", $"0:a:{preset.TrackIndex}"]);

        var filters = new List<string>();
        if (preset.NormalizeVolume)
        {
            filters.Add("loudnorm=I=-16:TP=-1.5:LRA=11");
        }

        if (preset.FadeInOut)
        {
            var duration = trimRange is { } fadeRange ? fadeRange.End - fadeRange.Start : source.Duration;
            var fadeOutStart = Math.Max(duration - 2, 0).ToString(CultureInfo.InvariantCulture);
            filters.Add("afade=t=in:st=0:d=2");
            filters.Add($"afade=t=out:st={fadeOutStart}:d=2");
        }

        if (filters.Count > 0)
        {
            args.Add("-af");
            args.Add(string.Join(',', filters));
            args.AddRange(["-ar", "48000"]);
        }

        switch (preset.Format)
        {
            case AudioOutputFormat.Mp3:
                args.AddRange(["-c:a", "libmp3lame", "-b:a", $"{preset.BitrateKbps}k"]);
                break;
            case AudioOutputFormat.M4a:
            case AudioOutputFormat.Aac:
                args.AddRange(["-c:a", "aac", "-b:a", $"{preset.BitrateKbps}k"]);
                break;
            case AudioOutputFormat.Wav:
                args.AddRange(["-c:a", preset.BitDepth >= 24 ? "pcm_s24le" : "pcm_s16le"]);
                break;
            case AudioOutputFormat.Flac:
                args.AddRange(["-c:a", "flac"]);
                break;
            case AudioOutputFormat.Ogg:
                args.AddRange(["-c:a", "libvorbis", "-q:a", "6"]);
                break;
        }

        args.Add(outputPath);
        return new FFmpegPlan(args, false);
    }

    private async Task<string> ResolveEncoderAsync(VideoCodecChoice codec, CancellationToken cancellationToken)
    {
        if (codec == VideoCodecChoice.H265)
        {
            var h265 = await encoderDetector.GetH265EncoderAsync(cancellationToken);
            if (h265 is not null)
            {
                return h265;
            }
        }

        var h264 = await encoderDetector.GetH264EncoderAsync(cancellationToken);
        return h264 ?? throw new InvalidOperationException("Aucun encodeur vidéo disponible sur cet ordinateur.");
    }

    /// <summary>L'image n'est jamais agrandie au-delà de sa taille d'origine.</summary>
    private static string? ScaleFilter(MediaFile source, VideoResolution resolution)
    {
        var targetHeight = resolution.TargetHeight();
        if (targetHeight is null || source.Height <= targetHeight)
        {
            return null;
        }

        return $"scale=-2:{targetHeight}";
    }

    private static int EffectiveHeight(MediaFile source, VideoResolution resolution)
    {
        var targetHeight = resolution.TargetHeight();
        if (targetHeight is null || source.Height <= targetHeight)
        {
            return source.Height > 0 ? source.Height : 1080;
        }

        return targetHeight.Value;
    }

    private static string Bitrate(int height) => height switch
    {
        >= 2161 => "35M",
        >= 1081 => "16M",
        >= 721 => "8M",
        >= 481 => "5M",
        _ => "2500k",
    };
}
