using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.Core.Models;
using FauconConvert.Core.Storage;
using Microsoft.Win32;

namespace FauconConvert.App.ViewModels;

/// <summary>Réglages généraux. Les changements sont enregistrés tout de
/// suite (pas de bouton « Enregistrer »).</summary>
public partial class SettingsViewModel : ObservableObject
{
    private AppSettings _settings = SettingsStore.Load();

    public static IReadOnlyList<EnumOption<OutputFormat>> FormatOptions { get; } =
    [
        new(OutputFormat.Mp4, "MP4"),
        new(OutputFormat.Mkv, "MKV"),
        new(OutputFormat.WebM, "WebM"),
        new(OutputFormat.Mov, "MOV"),
        new(OutputFormat.Avi, "AVI"),
        new(OutputFormat.Gif, "GIF"),
    ];

    public static IReadOnlyList<int> ConcurrencyOptions { get; } = [1, 2, 3, 4];

    public string VideoOutputDirectoryText => string.IsNullOrWhiteSpace(_settings.VideoOutputDirectory)
        ? "Vidéos › Convertis"
        : _settings.VideoOutputDirectory;

    public string AudioOutputDirectoryText => string.IsNullOrWhiteSpace(_settings.AudioOutputDirectory)
        ? "Musique › Extraits"
        : _settings.AudioOutputDirectory;

    public OutputFormat DefaultFormat
    {
        get => _settings.DefaultFormat;
        set => Update(_settings with { DefaultFormat = value });
    }

    public int MaxConcurrentConversions
    {
        get => _settings.MaxConcurrentConversions;
        set => Update(_settings with { MaxConcurrentConversions = value });
    }

    public bool UseDirectCopyWhenPossible
    {
        get => _settings.UseDirectCopyWhenPossible;
        set => Update(_settings with { UseDirectCopyWhenPossible = value });
    }

    public bool UseHardwareAcceleration
    {
        get => _settings.UseHardwareAcceleration;
        set => Update(_settings with { UseHardwareAcceleration = value });
    }

    public bool ShowNotificationOnCompletion
    {
        get => _settings.ShowNotificationOnCompletion;
        set => Update(_settings with { ShowNotificationOnCompletion = value });
    }

    public bool OpenFolderAfterCompletion
    {
        get => _settings.OpenFolderAfterCompletion;
        set => Update(_settings with { OpenFolderAfterCompletion = value });
    }

    public bool KeepHistory
    {
        get => _settings.KeepHistory;
        set => Update(_settings with { KeepHistory = value });
    }

    private void Update(AppSettings settings)
    {
        _settings = settings;
        SettingsStore.Save(_settings);
        OnPropertyChanged(nameof(DefaultFormat));
        OnPropertyChanged(nameof(MaxConcurrentConversions));
        OnPropertyChanged(nameof(UseDirectCopyWhenPossible));
        OnPropertyChanged(nameof(UseHardwareAcceleration));
        OnPropertyChanged(nameof(ShowNotificationOnCompletion));
        OnPropertyChanged(nameof(OpenFolderAfterCompletion));
        OnPropertyChanged(nameof(KeepHistory));
    }

    [RelayCommand]
    private void ChangeVideoFolder()
    {
        var dialog = new OpenFolderDialog { Multiselect = false };
        if (dialog.ShowDialog() == true)
        {
            Update(_settings with { VideoOutputDirectory = dialog.FolderName });
            OnPropertyChanged(nameof(VideoOutputDirectoryText));
        }
    }

    [RelayCommand]
    private void ChangeAudioFolder()
    {
        var dialog = new OpenFolderDialog { Multiselect = false };
        if (dialog.ShowDialog() == true)
        {
            Update(_settings with { AudioOutputDirectory = dialog.FolderName });
            OnPropertyChanged(nameof(AudioOutputDirectoryText));
        }
    }
}
