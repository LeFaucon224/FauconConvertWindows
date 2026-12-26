namespace FauconConvert.Core.Models;

public enum AudioOutputFormat
{
    Mp3,
    M4a,
    Aac,
    Wav,
    Flac,
    Ogg,
}

public static class AudioOutputFormatExtensions
{
    public static string FileExtension(this AudioOutputFormat format) => format switch
    {
        AudioOutputFormat.Mp3 => "mp3",
        AudioOutputFormat.M4a => "m4a",
        AudioOutputFormat.Aac => "aac",
        AudioOutputFormat.Wav => "wav",
        AudioOutputFormat.Flac => "flac",
        AudioOutputFormat.Ogg => "ogg",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    public static string Title(this AudioOutputFormat format) => format.ToString().ToUpperInvariant();

    public static bool UsesBitrate(this AudioOutputFormat format) =>
        format is AudioOutputFormat.Mp3 or AudioOutputFormat.M4a or AudioOutputFormat.Aac or AudioOutputFormat.Ogg;

    public static IReadOnlyList<int> BitrateOptions(this AudioOutputFormat format) => format switch
    {
        AudioOutputFormat.Mp3 or AudioOutputFormat.Ogg => [128, 192, 320],
        AudioOutputFormat.M4a or AudioOutputFormat.Aac => [128, 256],
        _ => [],
    };
}

public sealed record AudioOutputPreset
{
    public AudioOutputFormat Format { get; init; } = AudioOutputFormat.Mp3;
    public int BitrateKbps { get; init; } = 320;
    public int BitDepth { get; init; } = 16;
    public int TrackIndex { get; init; }
    public bool NormalizeVolume { get; init; } = true;
    public bool FadeInOut { get; init; }
}
