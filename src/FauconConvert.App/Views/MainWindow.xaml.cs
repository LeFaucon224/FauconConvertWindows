using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;
using FauconConvert.App.ViewModels;

namespace FauconConvert.App.Views;

public partial class MainWindow : Window
{
    private MainViewModel ViewModel => (MainViewModel)DataContext;

    // Segoe Fluent Icons : E922 = ChromeMaximize, E923 = ChromeRestore.
    private const string MaximizeGlyph = "";
    private const string RestoreGlyph = "";

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
        CenterOnWorkArea();
    }

    /// <summary>Centre la fenêtre nous-mêmes : WindowStartupLocation="CenterScreen"
    /// combiné à WindowChrome place la fenêtre trop haut (la barre de titre
    /// personnalisée se retrouve au-dessus de l'écran visible) sur certains
    /// PC à une échelle Windows différente de 100 % (125 %, 150 %…).
    /// SystemParameters.WorkArea tient déjà compte de l'échelle, donc ce
    /// calcul reste correct quelle que soit la mise à l'échelle.</summary>
    private void CenterOnWorkArea()
    {
        var workArea = SystemParameters.WorkArea;
        var left = workArea.Left + ((workArea.Width - Width) / 2);
        var top = workArea.Top + ((workArea.Height - Height) / 2);

        Left = Math.Max(workArea.Left, left);
        Top = Math.Max(workArea.Top, top);
    }

    /// <summary>« Ouvrir avec Faucon Convert » : ouvre sur Convertir avec le
    /// fichier déjà ajouté.</summary>
    public void LoadFromCommandLine(string[] args) => ViewModel.OpenFilesFromExplorer(args);

    private void OnMinimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximizeRestore(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        MaximizeRestoreButton.Content = WindowState == WindowState.Maximized ? RestoreGlyph : MaximizeGlyph;
    }

    /// <summary>RG9 : confirmer avant de quitter si une conversion est en cours.</summary>
    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!ViewModel.HasActiveWork())
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "Une conversion est en cours. Voulez-vous vraiment quitter ? Elle sera arrêtée.",
            "Faucon Convert",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (result != MessageBoxResult.Yes)
        {
            e.Cancel = true;
        }
    }

    /// <summary>Raccourcis : Ctrl+O ajouter, Ctrl+Entrée lancer, Échap arrêter
    /// (avec confirmation), Ctrl+, réglages.</summary>
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;

        if (ctrl && e.Key == Key.OemComma)
        {
            ViewModel.NavigateCommand.Execute(NavigationItem.Settings);
            e.Handled = true;
            return;
        }

        if (ViewModel.CurrentViewModel is not IShortcutHandler handler)
        {
            return;
        }

        if (ctrl && e.Key == Key.O)
        {
            handler.AddFiles();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.Enter)
        {
            handler.RunPrimaryAction();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (ViewModel.CurrentViewModel is IHasActiveWork { HasActiveWork: true })
            {
                var result = MessageBox.Show(
                    this,
                    "Voulez-vous arrêter la conversion en cours ?",
                    "Faucon Convert",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question,
                    MessageBoxResult.No);

                if (result == MessageBoxResult.Yes)
                {
                    handler.StopActiveWork();
                }
            }

            e.Handled = true;
        }
    }
}
