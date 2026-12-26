namespace FauconConvert.Core.Models;

/// <summary>Ce que doit faire une tâche sur un seul fichier (la fusion prend
/// plusieurs sources à la fois, donc elle ne passe pas par ce modèle : voir
/// MergePreset et CommandBuilder.BuildMergePlanAsync).</summary>
public abstract record ConversionOperation
{
    private ConversionOperation()
    {
    }

    public sealed record Convert(OutputPreset Preset) : ConversionOperation;

    public sealed record ExtractAudio(AudioOutputPreset Preset, (double Start, double End)? TrimRange) : ConversionOperation;

    /// <summary>Garde toujours le conteneur d'origine (jamais de recompression de l'image).</summary>
    public sealed record RemoveAudio(string NameSuffix) : ConversionOperation;

    /// <summary>Le conteneur de sortie reste celui d'origine.</summary>
    public sealed record Compress(CompressionPreset Preset) : ConversionOperation;

    public sealed record Trim(TrimPreset Preset) : ConversionOperation;

    public string FileExtension(MediaFile source) => this switch
    {
        Convert convert => convert.Preset.Format.FileExtension(),
        ExtractAudio extract => extract.Preset.Format.FileExtension(),
        RemoveAudio => System.IO.Path.GetExtension(source.Path).TrimStart('.').ToLowerInvariant(),
        Compress => System.IO.Path.GetExtension(source.Path).TrimStart('.').ToLowerInvariant(),
        Trim trim => trim.Preset.Format.FileExtension(),
        _ => throw new InvalidOperationException("Opération inconnue."),
    };

    public string BaseName(MediaFile source)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(source.Name);
        return this is RemoveAudio removeAudio ? name + removeAudio.NameSuffix : name;
    }
}
