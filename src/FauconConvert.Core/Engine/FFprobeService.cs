using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using FauconConvert.Core.Models;

namespace FauconConvert.Core.Engine;

public sealed class FFprobeNotFoundException() : Exception("ffprobe.exe est introuvable.");

public sealed class FFprobeFailedException(string message) : Exception(message);

/// <summary>Lit les informations d'une vidéo avec ffprobe. N'écrit jamais, ne
/// modifie jamais le fichier d'origine.</summary>
public sealed class FFprobeService(string? ffprobePath = null)
{
    private readonly string _ffprobePath = ffprobePath ?? FFmpegLocator.FfprobePath;

    public async Task<MediaFile> ProbeAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_ffprobePath))
        {
            throw new FFprobeNotFoundException();
        }

        if (!File.Exists(path))
        {
            throw new FFprobeFailedException("Ce fichier est illisible ou incomplet.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = _ffprobePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in new[] { "-v", "error", "-print_format", "json", "-show_format", "-show_streams", path })
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(stdout))
        {
            throw new FFprobeFailedException(
                string.IsNullOrWhiteSpace(stderr) ? "Ce fichier est illisible ou incomplet." : stderr.Trim());
        }

        try
        {
            return Parse(path, stdout);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new FFprobeFailedException("Ce fichier est illisible ou incomplet.");
        }
    }

    internal static MediaFile Parse(string path, string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var format = root.GetProperty("format");

        var duration = format.TryGetProperty("duration", out var durationProp)
            && double.TryParse(durationProp.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? d
            : 0.0;

        var size = format.TryGetProperty("size", out var sizeProp) && long.TryParse(sizeProp.GetString(), out var s)
            ? s
            : SafeFileLength(path);

        string? videoCodec = null;
        var width = 0;
        var height = 0;
        var rotation = 0;
        var frameRate = 0.0;
        var isHdr = false;
        var audioTracks = new List<AudioTrackInfo>();

        if (root.TryGetProperty("streams", out var streams))
        {
            foreach (var stream in streams.EnumerateArray())
            {
                var codecType = stream.TryGetProperty("codec_type", out var ct) ? ct.GetString() : null;
                if (codecType == "video" && videoCodec is null)
                {
                    videoCodec = stream.TryGetProperty("codec_name", out var cn) ? cn.GetString() : null;
                    width = stream.TryGetProperty("width", out var w) ? w.GetInt32() : 0;
                    height = stream.TryGetProperty("height", out var h) ? h.GetInt32() : 0;
                    frameRate = ParseFrameRate(stream);
                    rotation = ParseRotation(stream);
                    isHdr = ParseIsHdr(stream);
                }
                else if (codecType == "audio")
                {
                    var index = stream.TryGetProperty("index", out var idx) ? idx.GetInt32() : audioTracks.Count;
                    var codec = stream.TryGetProperty("codec_name", out var acn) ? acn.GetString() ?? "" : "";
                    var channels = stream.TryGetProperty("channels", out var ch) ? ch.GetInt32() : 0;
                    var sampleRate = stream.TryGetProperty("sample_rate", out var sr)
                        && int.TryParse(sr.GetString(), out var sri)
                        ? sri
                        : 0;
                    string? language = null;
                    if (stream.TryGetProperty("tags", out var audioTags) && audioTags.TryGetProperty("language", out var lang))
                    {
                        language = lang.GetString();
                    }
                    audioTracks.Add(new AudioTrackInfo(index, codec, channels, sampleRate, language));
                }
            }
        }

        return new MediaFile(path, size, duration, width, height, frameRate, videoCodec, audioTracks, isHdr, rotation);
    }

    private static long SafeFileLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch
        {
            return 0;
        }
    }

    private static double ParseFrameRate(JsonElement stream)
    {
        if (!stream.TryGetProperty("r_frame_rate", out var prop))
        {
            return 0;
        }

        var text = prop.GetString();
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var parts = text.Split('/');
        if (parts.Length == 2
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var num)
            && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var den)
            && den != 0)
        {
            return num / den;
        }

        return 0;
    }

    /// <summary>La rotation vient soit d'un tag (anciens fichiers), soit de la
    /// matrice d'affichage dans side_data_list (fichiers récents, dont iPhone).</summary>
    private static int ParseRotation(JsonElement stream)
    {
        if (stream.TryGetProperty("tags", out var tags)
            && tags.TryGetProperty("rotate", out var rotate)
            && int.TryParse(rotate.GetString(), out var tagRotation))
        {
            return tagRotation;
        }

        if (stream.TryGetProperty("side_data_list", out var sideDataList))
        {
            foreach (var sideData in sideDataList.EnumerateArray())
            {
                if (sideData.TryGetProperty("rotation", out var rot))
                {
                    return (int)rot.GetDouble();
                }
            }
        }

        return 0;
    }

    private static bool ParseIsHdr(JsonElement stream)
    {
        if (stream.TryGetProperty("color_transfer", out var ct))
        {
            var value = ct.GetString();
            return value is "smpte2084" or "arib-std-b67";
        }

        return false;
    }
}
