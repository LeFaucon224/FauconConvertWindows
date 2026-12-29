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

public partial class ConvertViewModel : ObservableObject, IHasActiveWork, IShortcutHandler
{
    private static readonly string[] AcceptedExtensions =
        [".mov", ".mp4", ".m4v", ".mkv", ".avi", ".webm", ".flv", ".wmv", ".3gp", ".mpg", ".mpeg", ".ts"];

    private readonly FFprobeService _ffprobe = new();
    private readonly EncoderDetector _encoderDetector;
    private readonly JobQueue _queue;

    private OutputPreset _sharedPreset;

    public ObservableCollection<ConvertJobViewModel> Jobs { get; } = [];

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private bool isProbing;

    public ConvertViewModel()
    {
        var settings = SettingsStore.Load();
        _sharedPreset = new OutputPreset { Format = settings.DefaultFormat, UseDirectCopyWhenPossible = settings.UseDirectCopyWhenPossible };
        _encoderDetector = new EncoderDetector(preferHardwareAcceleration: settings.UseHardwareAcceleration);
        _queue = new JobQueue(
            new CommandBuilder(_encoderDetector),
            settings.MaxConcurrentConversions,
            settings.VideoOutputDirectory,
            settings.AudioOutputDirectory);
    }

    public bool HasJobs => Jobs.Count > 0;

    public bool HasActiveWork => Jobs.Any(j => j.IsActive);

    public static IReadOnlyList<EnumOption<OutputFormat>> FormatOptions { get; } =
    [
        new(OutputFormat.Mp4, "MP4"),
        new(OutputFormat.Mkv, "MKV"),
        new(OutputFormat.WebM, "WebM"),
        new(OutputFormat.Mov, "MOV"),
        new(OutputFormat.Avi, "AVI"),
        new(OutputFormat.Gif, "GIF"),
    ];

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

    public OutputPreset SharedPreset
    {
        get => _sharedPreset;
        private set
        {
            if (SetProperty(ref _sharedPreset, value))
            {
                OnPropertyChanged(nameof(Format));
                OnPropertyChanged(nameof(FormatTitle));
                OnPropertyChanged(nameof(Resolution));
                OnPropertyChanged(nameof(VideoCodec));
                OnPropertyChanged(nameof(UseDirectCopyWhenPossible));
                ApplyToIdleJobs();
            }
        }
    }

    /// <summary>RG : le format choisi à droite s'applique aux vidéos déjà
    /// ajoutées (pas celles déjà en cours ou terminées) — sinon changer de
    /// format après avoir ajouté une vidéo n'avait aucun effet dessus.</summary>
    private void ApplyToIdleJobs()
    {
        foreach (var jobViewModel in Jobs.Where(j => j.IsIdle))
        {
            jobViewModel.UpdateOperation(new ConversionOperation.Convert(SharedPreset));
        }
    }

    public OutputFormat Format
    {
        get => SharedPreset.Format;
        set => SharedPreset = SharedPreset with { Format = value };
    }

    public string FormatTitle => Format.Title();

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

    public bool UseDirectCopyWhenPossible
    {
        get => SharedPreset.UseDirectCopyWhenPossible;
        set => SharedPreset = SharedPreset with { UseDirectCopyWhenPossible = value };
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
                var job = new ConversionJob { Source = source, Operation = new ConversionOperation.Convert(SharedPreset) };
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

    /// <summary>RG6/RG7 : la file d'attente limite les conversions en même
    /// temps, mais chaque vidéo tourne dans son propre processus ; l'échec de
    /// l'une n'arrête pas les autres.</summary>
    [RelayCommand]
    private void ConvertAll()
    {
        foreach (var jobViewModel in Jobs.Where(j => j.IsIdle))
        {
            _ = RunJobAsync(jobViewModel);
        }
    }

    private async Task RunJobAsync(ConvertJobViewModel jobViewModel)
    {
        var operationLabel = $"{Path.GetExtension(jobViewModel.Source.Path).TrimStart('.').ToUpperInvariant()} vers " +
            $"{jobViewModel.Job.Operation.FileExtension(jobViewModel.Source).ToUpperInvariant()}";

        await foreach (var state in _queue.RunAsync(jobViewModel.Job))
        {
            var capturedState = state;
            Application.Current?.Dispatcher.Invoke(() => jobViewModel.State = capturedState);
            PostJobActions.Handle(HistoryOperationKind.Convert, jobViewModel.Source, operationLabel, capturedState);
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
    private void PauseJob(ConvertJobViewModel? jobViewModel)
    {
        if (jobViewModel is not null)
        {
            _queue.Pause(jobViewModel.Job.Id);
        }
    }

    [RelayCommand]
    private void ResumeJob(ConvertJobViewModel? jobViewModel)
    {
        if (jobViewModel is not null)
        {
            _queue.Resume(jobViewModel.Job.Id);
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

    void IShortcutHandler.RunPrimaryAction() => ConvertAll();

    void IShortcutHandler.StopActiveWork()
    {
        foreach (var jobViewModel in Jobs.Where(j => j.IsActive))
        {
            CancelJob(jobViewModel);
        }
    }
}
