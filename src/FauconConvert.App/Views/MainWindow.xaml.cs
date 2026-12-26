using System.Windows;
using System.Windows.Shell;
using FauconConvert.App.ViewModels;

namespace FauconConvert.App.Views;

public partial class MainWindow : Window
{
    // Segoe Fluent Icons : E922 = ChromeMaximize, E923 = ChromeRestore.
    private const string MaximizeGlyph = "";
    private const string RestoreGlyph = "";

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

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
}
