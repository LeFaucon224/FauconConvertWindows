namespace FauconConvert.Core.Models;

/// <summary>États : En attente, En cours (avec pourcentage), En pause,
/// Terminé, Échec, Annulé.</summary>
public abstract record ConversionState
{
    private ConversionState()
    {
    }

    public sealed record Waiting : ConversionState;

    public sealed record Running(double Progress) : ConversionState;

    public sealed record Paused(double Progress) : ConversionState;

    public sealed record Completed(string OutputPath) : ConversionState;

    public sealed record Failed(string Message) : ConversionState;

    public sealed record Cancelled : ConversionState;

    public bool IsActive => this is Waiting or Running or Paused;
}
