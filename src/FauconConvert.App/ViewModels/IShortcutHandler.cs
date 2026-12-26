namespace FauconConvert.App.ViewModels;

/// <summary>Raccourcis clavier globaux (Ctrl+O, Ctrl+Entrée, Échap) : chaque
/// écran les traduit vers son action équivalente. Implémenté explicitement
/// (les méthodes restent privées) ; MainWindow ne s'en sert que par ce type.</summary>
public interface IShortcutHandler
{
    /// <summary>Ctrl+O : ouvrir le sélecteur de fichiers de l'écran.</summary>
    void AddFiles();

    /// <summary>Ctrl+Entrée : lancer l'action principale de l'écran.</summary>
    void RunPrimaryAction();

    /// <summary>Échap : arrêter ce qui est en cours sur cet écran.</summary>
    void StopActiveWork();
}
