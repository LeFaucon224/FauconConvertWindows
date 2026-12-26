using System.Globalization;

namespace FauconConvert.Core.Models;

public sealed record AudioTrackInfo(
    int Index,
    string Codec,
    int Channels,
    int SampleRate,
    string? Language);

/// <summary>Informations lues par ffprobe sur une vidéo. Jamais modifié : le
/// fichier d'origine n'est jamais touché.</summary>
public sealed record MediaFile(
    string Path,
    long FileSize,
    double Duration,
    int Width,
    int Height,
    double FrameRate,
    string? VideoCodec,
    IReadOnlyList<AudioTrackInfo> AudioTracks,
    bool IsHdr,
    int Rotation)
{
    public string Name => System.IO.Path.GetFileName(Path);

    public bool HasAudio => AudioTracks.Count > 0;

    public string ResolutionText => Width > 0 && Height > 0 ? $"{Width} × {Height}" : "—";

    public string DurationText
    {
        get
        {
            var totalSeconds = (int)Math.Round(Duration);
            var hours = totalSeconds / 3600;
            var minutes = totalSeconds % 3600 / 60;
            var seconds = totalSeconds % 60;
            return hours > 0
                ? $"{hours}:{minutes:D2}:{seconds:D2}"
                : $"{minutes}:{seconds:D2}";
        }
    }

    public string FileSizeText => FormatFileSize(FileSize);

    private static string FormatFileSize(long bytes)
    {
        string[] units = ["o", "Ko", "Mo", "Go", "To"];
        double size = bytes;
        var unitIndex = 0;
        while (size >= 1000 && unitIndex < units.Length - 1)
        {
            size /= 1000;
            unitIndex++;
        }
        var format = unitIndex == 0 ? "0" : "0.#";
        return $"{size.ToString(format, CultureInfo.InvariantCulture)} {units[unitIndex]}";
    }
}
