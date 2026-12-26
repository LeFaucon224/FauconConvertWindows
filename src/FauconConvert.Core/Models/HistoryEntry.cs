namespace FauconConvert.Core.Models;

public enum HistoryOperationKind
{
    Convert,
    Compress,
    Trim,
    Merge,
    ExtractAudio,
    RemoveAudio,
}

public enum HistoryStatus
{
    Completed,
    Failed,
    Cancelled,
}

/// <summary>Une ligne de l'historique (RG : jamais la suppression de fichiers,
/// seulement de l'entrée elle-même). Sérialisé tel quel en JSON.</summary>
public sealed record HistoryEntry
{
    public required DateTimeOffset Date { get; init; }
    public required HistoryOperationKind Kind { get; init; }
    public required string SourceName { get; init; }
    public required string SourcePath { get; init; }

    /// <summary>Texte affiché dans la colonne « Opération » (« MOV vers MP4 »,
    /// « Compression », « Fusion de 3 vidéos »…).</summary>
    public required string OperationLabel { get; init; }

    public required long SizeBefore { get; init; }
    public long? SizeAfter { get; init; }
    public required HistoryStatus Status { get; init; }
    public string? OutputPath { get; init; }
    public string? ErrorMessage { get; init; }

    /// <summary>« Refaire » n'a de sens que pour une seule source d'origine
    /// encore présente sur le disque ; la fusion (plusieurs sources) ne le propose pas.</summary>
    public bool CanRedo => Kind != HistoryOperationKind.Merge && File.Exists(SourcePath);
}
