using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.Core.Models;
using FauconConvert.Core.Storage;

namespace FauconConvert.App.ViewModels;

/// <summary>Historique des conversions (RG : effacer l'historique n'efface
/// aucun fichier, seulement les lignes elles-mêmes).</summary>
public partial class HistoryViewModel : ObservableObject
{
    private readonly Action<HistoryEntry> _onRedo;

    public ObservableCollection<HistoryListItem> Items { get; } = [];

    [ObservableProperty]
    private string operationsCountText = "0 opération";

    public bool HasEntries => Items.Count > 0;

    public HistoryViewModel(Action<HistoryEntry> onRedo)
    {
        _onRedo = onRedo;
        Refresh();
    }

    public void Refresh()
    {
        Items.Clear();
        var entries = HistoryStore.Load().OrderByDescending(e => e.Date).ToList();

        OperationsCountText = entries.Count switch
        {
            0 => "0 opération",
            1 => "1 opération",
            _ => $"{entries.Count} opérations",
        };

        string? currentGroup = null;
        foreach (var entry in entries)
        {
            var group = HistoryListItem.DayLabel(entry.Date);
            if (group != currentGroup)
            {
                Items.Add(new HistoryHeaderItem(group));
                currentGroup = group;
            }

            Items.Add(new HistoryRowItem(entry));
        }

        OnPropertyChanged(nameof(HasEntries));
    }

    [RelayCommand]
    private void Reveal(HistoryEntry? entry)
    {
        if (entry?.OutputPath is { } path && File.Exists(path))
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
    }

    [RelayCommand]
    private void Redo(HistoryEntry? entry)
    {
        if (entry is not null && entry.CanRedo)
        {
            _onRedo(entry);
        }
    }

    [RelayCommand]
    private void ClearAll()
    {
        HistoryStore.Save([]);
        Refresh();
    }
}
