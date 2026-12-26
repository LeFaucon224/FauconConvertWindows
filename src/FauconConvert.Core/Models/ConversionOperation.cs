namespace FauconConvert.Core.Models;

/// <summary>Ce que doit faire une tâche. À l'étape 3, seule la conversion de
/// format existe ; les autres (compresser, découper, fusionner, son) arrivent
/// à leurs étapes respectives du plan de développement.</summary>
public abstract record ConversionOperation
{
    private ConversionOperation()
    {
    }

    public sealed record Convert(OutputPreset Preset) : ConversionOperation;

    public string FileExtension(MediaFile source) => this switch
    {
        Convert convert => convert.Preset.Format.FileExtension(),
        _ => throw new InvalidOperationException("Opération inconnue."),
    };

    public string BaseName(MediaFile source) => System.IO.Path.GetFileNameWithoutExtension(source.Name);
}
