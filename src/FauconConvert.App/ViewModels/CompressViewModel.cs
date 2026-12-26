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

public partial class CompressViewModel : ObservableObject, IHasActiveWork, IShortcutHandler
{
    private static readonly string[] AcceptedExtensions =
        [".mov", ".mp4", ".m4v", ".mkv", ".avi", ".webm", ".flv", ".wmv", ".3gp", ".mpg", ".mpeg", ".ts"];

    private readonly FFprobeService _ffprobe = new();
    private readonly JobQueue _queue;

    private CompressionPreset _sharedPreset = new();

    public ObservableCollection<ConvertJobViewModel> Jobs { get; } = [];

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private bool isProbing;

    [ObservableProperty]
    private string targetMegabytesText = "500";

    public CompressViewModel()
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

    public CompressionPreset SharedPreset
    {
        get => _sharedPreset;
        private set
        {
            if (SetProperty(ref _sharedPreset, value))
            {
                OnPropertyChanged(nameof(Level));
                OnPropertyChanged(nameof(UsesTargetMegabytes));
                OnPropertyChanged(nameof(Resolution));
                OnPropertyChanged(nameof(VideoCodec));
            }
        }
    }

    public CompressionLevel? Level => SharedPreset.Level;

    public bool UsesTargetMegabytes => SharedPreset.TargetMegabytes is not null;

    public VideoResolution Resolution
    {
        get => SharedPreset.Resolution;
        set => SharedPreset = SharedPreset with { Resolution = value };
    }

    public VideoCodecChoice VideoCodec
    {
        get => SharedPreset.VideoCodec;
        set => SharedPreset = SharedPreset with { VideoCodec = value };
    }

    public static IReadOnlyList<EnumOption<VideoResolution>> ResolutionOptions { get; } =
    [
        new(VideoResolution.Original, "Comme l'original"),
        new(VideoResolution.Uhd4K, "4K"),
        new(VideoResolution.FullHd, "1080p"),
        new(VideoResolution.Hd, "720p"),
        new(VideoResolution.Sd, "480p"),
    ];

    public static IReadOnlyList<EnumOption<VideoCodecChoice>> CodecOptions { get; } =
    [
        new(VideoCodecChoice.H264, "H.264"),
        new(VideoCodecChoice.H265, "H.265"),
    ];

    [RelayCommand]
    private void SelectLevel(CompressionLevel level)
    {
        SharedPreset = SharedPreset with { Level = level, TargetMegabytes = null };
        ApplyToIdleJobs();
    }

    [RelayCommand]
    private void CommitTargetMegabytes()
    {
        if (!int.TryParse(TargetMegabytesText, out var megabytes) || megabytes <= 0)
        {
            return;
        }

        SharedPreset = SharedPreset with { TargetMegabytes = megabytes, Level = null };
        ApplyToIdleJobs();
    }

    /// <summary>Les réglages choisis s'appliquent aux vidéos encore en
    /// attente (pas celles déjà en cours ou terminées).</summary>
    private void ApplyToIdleJobs()
    {
        foreach (var jobViewModel in Jobs.Where(j => j.IsIdle))
        {
            jobViewModel.UpdateOperation(new ConversionOperation.Compress(SharedPreset));
        }
    }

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
                var job = new ConversionJob { Source = source, Operation = new ConversionOperation.Compress(SharedPreset) };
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
    private void CompressAll()
    {
        foreach (var jobViewModel in Jobs.Where(j => j.IsIdle))
        {
            _ = RunJobAsync(jobViewModel);
        }
    }

    private async Task RunJobAsync(ConvertJobViewModel jobViewModel)
    {
        await foreach (var state in _queue.RunAsync(jobViewModel.Job))
        {
            var capturedState = state;
            Application.Current?.Dispatcher.Invoke(() => jobViewModel.State = capturedState);
            PostJobActions.Handle(HistoryOperationKind.Compress, jobViewModel.Source, "Compression", capturedState);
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
        if (!string.IsNullOrEmpty(path))
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
    }

    void IShortcutHandler.AddFiles() => ChooseVideos();

    void IShortcutHandler.RunPrimaryAction() => CompressAll();

    void IShortcutHandler.StopActiveWork()
    {
        foreach (var jobViewModel in Jobs.Where(j => j.IsActive))
        {
            CancelJob(jobViewModel);
        }
    }
}
