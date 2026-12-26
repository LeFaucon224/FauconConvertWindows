using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FauconConvert.App.ViewModels;

/// <summary>Navigation entre les écrans. L'étape 1 n'a que des écrans provisoires :
/// chaque fonction réelle arrive à son étape dans docs/CAHIER_DES_CHARGES.md.</summary>
public partial class MainViewModel : ObservableObject
{
    private readonly Dictionary<NavigationItem, object> _screenViewModels;
    private readonly AboutViewModel _aboutViewModel = new();

    [ObservableProperty]
    private NavigationItem selectedItem = NavigationItem.Convert;

    [ObservableProperty]
    private bool showingAbout;

    [ObservableProperty]
    private object currentViewModel;

    public MainViewModel()
    {
        _screenViewModels = new Dictionary<NavigationItem, object>
        {
            [NavigationItem.Convert] = new PlaceholderViewModel("Convertir"),
            [NavigationItem.Compress] = new PlaceholderViewModel("Compresser"),
            [NavigationItem.Trim] = new PlaceholderViewModel("Découper"),
            [NavigationItem.Merge] = new PlaceholderViewModel("Fusionner"),
            [NavigationItem.ExtractAudio] = new PlaceholderViewModel("Extraire le son"),
            [NavigationItem.RemoveAudio] = new PlaceholderViewModel("Retirer le son"),
            [NavigationItem.History] = new PlaceholderViewModel("Historique"),
            [NavigationItem.Settings] = new PlaceholderViewModel("Réglages"),
        };
        currentViewModel = _screenViewModels[SelectedItem];
    }

    [RelayCommand]
    private void Navigate(NavigationItem item)
    {
        ShowingAbout = false;
        SelectedItem = item;
        CurrentViewModel = _screenViewModels[item];
    }

    [RelayCommand]
    private void ShowAbout()
    {
        ShowingAbout = true;
        CurrentViewModel = _aboutViewModel;
    }
}
