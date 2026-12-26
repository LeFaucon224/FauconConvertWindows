using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.App.Services;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using FauconConvert.Core.Queue;
using FauconConvert.Core.Storage;
using Microsoft.Win32;

namespace FauconConvert.App.ViewModels;

public partial class RemoveAudioViewModel : ObservableObject, IHasActiveWork, IShortcutHandler
{
    private static readonly string[] AcceptedExtensions =
        [".mov", ".mp4", ".m4v", ".mkv", ".avi", ".webm", ".flv", ".wmv", ".3gp", ".mpg", ".mpeg", ".ts"];

    private readonly FFprobeService _ffprobe = new();
    private readonly JobQueue _queue;

    public ObservableCollection<ConvertJobViewModel> Jobs { get; } = [];

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private bool isProbing;

    [ObservableProperty]
    private string nameSuffix = "_sans_son";

    public RemoveAudioViewModel()
    {
        var settings = SettingsStore.Load();
        _queue = new JobQueue(
            new CommandBuilder(new EncoderDetector(preferHardwareAcceleration: settings.UseHardwareAcceleration)),
            settings.MaxConcurrentConversions,
            settings.VideoOutputDirectory,
            settings.AudioOutputDirectory);
    }

    public bool HasJobs => Jobs.Count > 0;

    public bool HasActiveWork => Jobs.Any(j => j.IsActive);

    [RelayCommand]
    private void ChooseVideos()
    {
        var dialog = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "Vidéos|*.mov;*.mp4;*.m4v;*.mkv;*.avi;*.webm;*.flv;*.wmv;*.3gp;*.mpg;*.mpeg;*.ts|Tous les fichiers|*.*",
        };
        if (dialog.ShowDialog() == true)
        {
            _ = AddVideosAsync(dialog.FileNames);
        }
    }

    public async Task AddVideosAsync(IEnumerable<string> paths)
    {
        var videoPaths = CollectVideoFiles(paths);
        if (videoPaths.Count == 0)
        {
            ErrorMessage = "Aucune vidéo trouvée parmi les éléments ajoutés.";
            return;
        }

        ErrorMessage = null;
        IsProbing = true;

        foreach (var path in videoPaths)
        {
            try
            {
                var source = await _ffprobe.ProbeAsync(path);
                var job = new ConversionJob { Source = source, Operation = new ConversionOperation.RemoveAudio(NameSuffix) };
                Jobs.Add(new ConvertJobViewModel(job));
            }
            catch
            {
                // Un fichier illisible ne doit pas empêcher les autres d'être ajoutés.
            }
        }

        IsProbing = false;
        OnPropertyChanged(nameof(HasJobs));
    }

    private static List<string> CollectVideoFiles(IEnumerable<string> paths)
    {
        var result = new List<string>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                result.AddRange(Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Where(IsVideoFile));
            }
            else if (File.Exists(path) && IsVideoFile(path))
            {
                result.Add(path);
            }
        }

        return result;
    }

    private static bool IsVideoFile(string path) =>
        AcceptedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    [RelayCommand]
    private void RemoveAudioFromAll()
    {
        // Le suffixe appliqué est celui affiché au moment de lancer, pas
        // celui qui était dans le champ quand la vidéo a été ajoutée.
        foreach (var jobViewModel in Jobs.Where(j => j.IsIdle))
        {
            jobViewModel.Job.Operation = new ConversionOperation.RemoveAudio(NameSuffix);
            _ = RunJobAsync(jobViewModel);
        }
    }

    private async Task RunJobAsync(ConvertJobViewModel jobViewModel)
    {
        await foreach (var state in _queue.RunAsync(jobViewModel.Job))
        {
            var capturedState = state;
            Application.Current?.Dispatcher.Invoke(() => jobViewModel.State = capturedState);
            PostJobActions.Handle(HistoryOperationKind.RemoveAudio, jobViewModel.Source, "Son retiré", capturedState);
        }
    }

    [RelayCommand]
    private void CancelJob(ConvertJobViewModel? jobViewModel)
    {
        if (jobViewModel is not null)
        {
            _queue.Cancel(jobViewModel.Job.Id);
        }
    }

    [RelayCommand]
    private void RemoveJob(ConvertJobViewModel? jobViewModel)
    {
        if (jobViewModel is null)
        {
            return;
        }

        if (jobViewModel.State?.IsActive == true)
        {
            CancelJob(jobViewModel);
        }

        Jobs.Remove(jobViewModel);
        OnPropertyChanged(nameof(HasJobs));
    }

    [RelayCommand]
    private void RevealInExplorer(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        Process.Start("explorer.exe", $"/select,\"{path}\"");
    }

    void IShortcutHandler.AddFiles() => ChooseVideos();

    void IShortcutHandler.RunPrimaryAction() => RemoveAudioFromAll();

    void IShortcutHandler.StopActiveWork()
    {
        foreach (var jobViewModel in Jobs.Where(j => j.IsActive))
        {
            CancelJob(jobViewModel);
        }
    }
}
