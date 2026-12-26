namespace FauconConvert.Core.Models;

public enum TrimCutType
{
    Fast,
    Precise,
}

public static class TrimCutTypeExtensions
{
    public static string Title(this TrimCutType type) => type switch
    {
        TrimCutType.Fast => "Rapide, sans perte",
        TrimCutType.Precise => "Précise",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public static string Detail(this TrimCutType type) => type switch
    {
        TrimCutType.Fast => "Coupe à l'image clé la plus proche",
        TrimCutType.Precise => "Coupe à l'image exacte, plus lente",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}

public sealed record TrimPreset
{
    public required (double Start, double End) Range { get; init; }
    public TrimCutType CutType { get; init; } = TrimCutType.Fast;
    public OutputFormat Format { get; init; } = OutputFormat.Mp4;
}
