using System.Windows;
using FauconConvert.App.Views;

namespace FauconConvert.App;

public partial class App : Application
{
    /// <summary>« Ouvrir avec Faucon Convert » (installateur) donne le
    /// chemin du fichier en argument de ligne de commande ; pas de
    /// StartupUri ici pour pouvoir le passer à la fenêtre avant affichage.</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var window = new MainWindow();
        if (e.Args.Length > 0)
        {
            window.LoadFromCommandLine(e.Args);
        }

        window.Show();
    }
}
