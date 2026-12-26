using FauconConvert.Core.Queue;

namespace FauconConvert.Core.Models;

/// <summary>Réglages généraux, gardés tels quels (JSON) sous
/// %LocalAppData%\FauconConvert\settings.json.</summary>
public sealed record AppSettings
{
    /// <summary>Nul = dossier par défaut (Vidéos › Convertis).</summary>
    public string? VideoOutputDirectory { get; init; }

    /// <summary>Nul = dossier par défaut (Musique › Extraits).</summary>
    public string? AudioOutputDirectory { get; init; }

    public OutputFormat DefaultFormat { get; init; } = OutputFormat.Mp4;

    /// <summary>RG6 : 1 à 4, réglable ; la valeur de départ suit déjà la règle
    /// (1 par défaut, 2 si l'ordinateur a au moins 8 cœurs).</summary>
    public int MaxConcurrentConversions { get; init; } = JobQueue.DefaultConcurrency();

    public bool UseDirectCopyWhenPossible { get; init; } = true;

    public bool UseHardwareAcceleration { get; init; } = true;

    public bool ShowNotificationOnCompletion { get; init; } = true;

    public bool OpenFolderAfterCompletion { get; init; }

    public bool KeepHistory { get; init; } = true;
}
