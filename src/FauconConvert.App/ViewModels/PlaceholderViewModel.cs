namespace FauconConvert.App.ViewModels;

/// <summary>Écran provisoire pour les fonctions qui arrivent dans une étape suivante
/// du plan de développement (voir docs/CAHIER_DES_CHARGES.md).</summary>
public sealed class PlaceholderViewModel
{
    public string Title { get; }
    public string Message { get; } = "Cet écran arrive à une prochaine étape.";

    public PlaceholderViewModel(string title)
    {
        Title = title;
    }
}
