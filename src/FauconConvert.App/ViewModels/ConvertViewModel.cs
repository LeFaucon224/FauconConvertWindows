using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using FauconConvert.Core.Storage;
using Microsoft.Win32;

namespace FauconConvert.App.ViewModels;

public partial class ConvertViewModel : ObservableObject
{
    private static readonly string[] AcceptedExtensions =
        [".mov", ".mp4", ".m4v", ".mkv", ".avi", ".webm", ".flv", ".wmv", ".3gp", ".mpg", ".mpeg", ".ts"];

    private readonly FFprobeService _ffprobe = new();
    private readonly EncoderDetector _encoderDetector = new();
    private readonly CommandBuilder _commandBuilder;
    private readonly Dictionary<Guid, FFmpegRunner> _runners = new();

    private OutputPreset _sharedPreset = new();

    public ObservableCollection<ConvertJobViewModel> Jobs { get; } = [];

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private bool isProbing;

    public ConvertViewModel()
    {
        _commandBuilder = new CommandBuilder(_encoderDetector);
    }

    public bool HasJobs => Jobs.Count > 0;

    // Seuls MP4 et MOV sont déjà pris en charge par CommandBuilder (étape 3) ;
    // les autres formats arrivent à l'étape 5 du plan de développement.
    public static IReadOnlyList<EnumOption<OutputFormat>> FormatOptions { get; } =
    [
        new(OutputFormat.Mp4, "MP4"),
        new(OutputFormat.Mov, "MOV"),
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
            }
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
        jobViewModel.State = new ConversionState.Waiting();

        var preset = ((ConversionOperation.Convert)jobViewModel.Job.Operation).Preset;
        var outputDirectory = OutputNamer.DefaultVideoOutputDirectory();
        var finalPath = OutputNamer.AvailablePath(
            jobViewModel.Job.Operation.BaseName(jobViewModel.Source),
            preset.Format.FileExtension(),
            outputDirectory);
        var tempPath = OutputNamer.TemporaryPath(finalPath);

        using var runner = new FFmpegRunner();
        _runners[jobViewModel.Job.Id] = runner;

        try
        {
            var plan = await _commandBuilder.BuildConvertPlanAsync(jobViewModel.Source, preset, tempPath);
            jobViewModel.State = new ConversionState.Running(0);

            await runner.RunAsync(plan.Arguments, jobViewModel.Source.Duration, progress =>
            {
                Application.Current?.Dispatcher.Invoke(() => jobViewModel.State = new ConversionState.Running(progress));
            });

            File.Move(tempPath, finalPath, overwrite: false);
            jobViewModel.State = new ConversionState.Completed(finalPath);
        }
        catch (FFmpegCancelledException)
        {
            TryDelete(tempPath);
            jobViewModel.State = new ConversionState.Cancelled();
        }
        catch (FFmpegNotFoundException ex)
        {
            TryDelete(tempPath);
            jobViewModel.State = new ConversionState.Failed(ex.Message);
        }
        catch (Exception ex)
        {
            TryDelete(tempPath);
            var detail = ex is FFmpegFailedException failed ? failed.Message : ex.Message;
            jobViewModel.State = new ConversionState.Failed(
                $"La conversion a échoué. Réessayez avec un autre codec.\n\nDétails : {detail}");
        }
        finally
        {
            _runners.Remove(jobViewModel.Job.Id);
        }
    }

    [RelayCommand]
    private void CancelJob(ConvertJobViewModel? jobViewModel)
    {
        if (jobViewModel is not null && _runners.TryGetValue(jobViewModel.Job.Id, out var runner))
        {
            runner.Cancel();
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

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Pas grave si le fichier temporaire ne peut pas être supprimé tout de suite.
        }
    }
}
