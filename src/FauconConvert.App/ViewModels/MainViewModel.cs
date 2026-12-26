using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.Core.Models;

namespace FauconConvert.App.ViewModels;

/// <summary>Navigation entre les écrans.</summary>
public partial class MainViewModel : ObservableObject
{
    private readonly Dictionary<NavigationItem, object> _screenViewModels;
    private readonly AboutViewModel _aboutViewModel = new();
    private readonly HistoryViewModel _historyViewModel;

    [ObservableProperty]
    private NavigationItem selectedItem = NavigationItem.Convert;

    [ObservableProperty]
    private bool showingAbout;

    [ObservableProperty]
    private object currentViewModel;

    public MainViewModel()
    {
        _historyViewModel = new HistoryViewModel(RedoHistoryEntry);
        _screenViewModels = new Dictionary<NavigationItem, object>
        {
            [NavigationItem.Convert] = new ConvertViewModel(),
            [NavigationItem.Compress] = new CompressViewModel(),
            [NavigationItem.Trim] = new TrimViewModel(),
            [NavigationItem.Merge] = new MergeViewModel(),
            [NavigationItem.ExtractAudio] = new ExtractAudioViewModel(),
            [NavigationItem.RemoveAudio] = new RemoveAudioViewModel(),
            [NavigationItem.History] = _historyViewModel,
            [NavigationItem.Settings] = new SettingsViewModel(),
        };
        currentViewModel = _screenViewModels[SelectedItem];
    }

    /// <summary>Un écran a-t-il une conversion en cours ? (RG9 : confirmer
    /// avant de quitter si c'est le cas.)</summary>
    public bool HasActiveWork() => _screenViewModels.Values.OfType<IHasActiveWork>().Any(vm => vm.HasActiveWork);

    /// <summary>« Ouvrir avec Faucon Convert » depuis l'Explorateur : ouvre
    /// sur Convertir avec le(s) fichier(s) déjà ajoutés.</summary>
    public void OpenFilesFromExplorer(IEnumerable<string> paths)
    {
        Navigate(NavigationItem.Convert);
        if (_screenViewModels[NavigationItem.Convert] is ConvertViewModel vm)
        {
            _ = vm.AddVideosAsync(paths);
        }
    }

    [RelayCommand]
    private void Navigate(NavigationItem item)
    {
        ShowingAbout = false;
        SelectedItem = item;
        if (item == NavigationItem.History)
        {
            _historyViewModel.Refresh();
        }

        CurrentViewModel = _screenViewModels[item];
    }

    [RelayCommand]
    private void ShowAbout()
    {
        ShowingAbout = true;
        CurrentViewModel = _aboutViewModel;
    }

    /// <summary>« Réessayer » depuis l'Historique : rouvre l'écran concerné
    /// avec la même source (la fusion n'est jamais proposée ici, voir
    /// HistoryEntry.CanRedo).</summary>
    private void RedoHistoryEntry(HistoryEntry entry)
    {
        var target = entry.Kind switch
        {
            HistoryOperationKind.Convert => NavigationItem.Convert,
            HistoryOperationKind.Compress => NavigationItem.Compress,
            HistoryOperationKind.Trim => NavigationItem.Trim,
            HistoryOperationKind.ExtractAudio => NavigationItem.ExtractAudio,
            HistoryOperationKind.RemoveAudio => NavigationItem.RemoveAudio,
            HistoryOperationKind.Merge => NavigationItem.Merge,
            _ => NavigationItem.Convert,
        };

        Navigate(target);

        switch (_screenViewModels[target])
        {
            case ConvertViewModel vm:
                _ = vm.AddVideosAsync([entry.SourcePath]);
                break;
            case CompressViewModel vm:
                _ = vm.AddVideosAsync([entry.SourcePath]);
                break;
            case TrimViewModel vm:
                _ = vm.LoadAsync(entry.SourcePath);
                break;
            case ExtractAudioViewModel vm:
                _ = vm.LoadAsync(entry.SourcePath);
                break;
            case RemoveAudioViewModel vm:
                _ = vm.AddVideosAsync([entry.SourcePath]);
                break;
        }
    }
}
