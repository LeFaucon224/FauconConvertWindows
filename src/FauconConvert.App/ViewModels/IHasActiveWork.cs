namespace FauconConvert.App.ViewModels;

/// <summary>RG9 : savoir si un écran a une conversion en cours, pour
/// confirmer avant de quitter le logiciel.</summary>
public interface IHasActiveWork
{
    bool HasActiveWork { get; }
}
