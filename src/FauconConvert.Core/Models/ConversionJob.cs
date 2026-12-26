namespace FauconConvert.Core.Models;

public sealed class ConversionJob
{
    public Guid Id { get; } = Guid.NewGuid();

    public required MediaFile Source { get; init; }

    public required ConversionOperation Operation { get; set; }

    /// <summary>Nul : jamais envoyée à la file. Une fois envoyée, la file
    /// publie son premier état (En attente) ; cette distinction évite
    /// d'envoyer deux fois la même tâche si on reclique sur « Convertir ».</summary>
    public ConversionState? State { get; set; }
}
