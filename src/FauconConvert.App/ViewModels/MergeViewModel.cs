using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.App.Services;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Engine.Win32;
using FauconConvert.Core.Models;
using FauconConvert.Core.Storage;
using Microsoft.Win32;

namespace FauconConvert.App.ViewModels;

/// <summary>Fusionner plusieurs vidéos. Ne passe pas par ConversionOperation
/// / JobQueue (prévus pour une seule source à la fois) : orchestre
/// directement CommandBuilder et un FFmpegRunner dédié.</summary>
public partial class MergeViewModel : ObservableObject, IHasActiveWork, IShortcutHandler
{
    private static readonly string[] AcceptedExtensions =
        [".mov", ".mp4", ".m4v", ".mkv", ".avi", ".webm", ".flv", ".wmv", ".3gp", ".mpg", ".mpeg", ".ts"];

    private readonly FFprobeService _ffprobe = new();
    private readonly CommandBuilder _commandBuilder;
    private readonly AppSettings _settings = SettingsStore.Load();
    private FFmpegRunner? _runner;
    private CancellationTokenSource? _cancellationSource;

    public MergeViewModel()
    {
        _commandBuilder = new CommandBuilder(new EncoderDetector(preferHardwareAcceleration: _settings.UseHardwareAcceleration));
    }

    private MergePreset _sharedPreset = new();

    public ObservableCollection<MediaFile> Sources { get; } = [];

    [ObservableProperty]
    private bool isProbing;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private ConversionState? conversionState;

    public bool HasSources => Sources.Count > 0;

    public bool CanMerge => Sources.Count >= 2;

    public MergePreset SharedPreset
    {
        get => _sharedPreset;
        private set
        {
            if (SetProperty(ref _sharedPreset, value))
            {
                OnPropertyChanged(nameof(Format));
                OnPropertyChanged(nameof(Resolution));
                OnPropertyChanged(nameof(VideoCodec));
                OnPropertyChanged(nameof(OutputName));
            }
        }
    }

    public OutputFormat Format
    {
        get => SharedPreset.Format;
        set => SharedPreset = SharedPreset with { Format = value };
    }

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

    public string OutputName
    {
        get => SharedPreset.OutputName;
        set => SharedPreset = SharedPreset with { OutputName = string.IsNullOrWhiteSpace(value) ? "Fusion" : value };
    }

    public static IReadOnlyList<EnumOption<OutputFormat>> FormatOptions { get; } =
    [
        new(OutputFormat.Mp4, "MP4"),
        new(OutputFormat.Mov, "MOV"),
        new(OutputFormat.Mkv, "MKV"),
    ];

    public static IReadOnlyList<EnumOption<VideoResolution>> ResolutionOptions { get; } =
    [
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

    public string StatusText => ConversionState switch
    {
        null => "",
        ConversionState.Waiting => "En attente",
        ConversionState.Running running => $"{(int)Math.Round(running.Progress * 100)} %",
        ConversionState.Completed => "Terminé",
        ConversionState.Failed => "Échec",
        ConversionState.Cancelled => "Annulé",
        _ => "",
    };

    public double ProgressValue => ConversionState switch
    {
        ConversionState.Running running => running.Progress,
        ConversionState.Completed => 1.0,
        _ => 0.0,
    };

    public bool IsBusy => ConversionState?.IsActive == true;

    public bool HasActiveWork => IsBusy;

    public string? CompletedPath => ConversionState is ConversionState.Completed completed ? completed.OutputPath : null;

    public string? FailureMessage => ConversionState is ConversionState.Failed failed ? failed.Message : null;

    partial void OnConversionStateChanged(ConversionState? value)
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ProgressValue));
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(CompletedPath));
        OnPropertyChanged(nameof(FailureMessage));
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
        var videoPaths = paths.Where(p => AcceptedExtensions.Contains(Path.GetExtension(p).ToLowerInvariant())).ToList();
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
                Sources.Add(await _ffprobe.ProbeAsync(path));
            }
            catch
            {
                // Un fichier illisible ne doit pas empêcher les autres d'être ajoutés.
            }
        }

        IsProbing = false;
        OnPropertyChanged(nameof(HasSources));
        OnPropertyChanged(nameof(CanMerge));
    }

    [RelayCommand]
    private void RemoveSource(MediaFile? file)
    {
        if (file is not null && Sources.Remove(file))
        {
            OnPropertyChanged(nameof(HasSources));
            OnPropertyChanged(nameof(CanMerge));
        }
    }

    [RelayCommand]
    private void MoveUp(MediaFile? file)
    {
        if (file is null)
        {
            return;
        }

        var index = Sources.IndexOf(file);
        if (index > 0)
        {
            Sources.Move(index, index - 1);
        }
    }

    [RelayCommand]
    private void MoveDown(MediaFile? file)
    {
        if (file is null)
        {
            return;
        }

        var index = Sources.IndexOf(file);
        if (index >= 0 && index < Sources.Count - 1)
        {
            Sources.Move(index, index + 1);
        }
    }

    [RelayCommand]
    private async Task MergeAsync()
    {
        if (!CanMerge)
        {
            return;
        }

        ErrorMessage = null;
        ConversionState = new ConversionState.Waiting();

        var outputDirectory = OutputNamer.VideoOutputDirectory(_settings.VideoOutputDirectory);
        var finalPath = OutputNamer.AvailablePath(OutputName, Format.FileExtension(), outputDirectory);
        var tempPath = OutputNamer.TemporaryPath(finalPath);
        var concatListPath = Path.Combine(Path.GetTempPath(), $"faucon-merge-{Guid.NewGuid():N}.txt");

        var sources = Sources.ToList();
        var sizeBefore = sources.Sum(s => s.FileSize);
        var operationLabel = $"Fusion de {sources.Count} vidéos";

        if (FatLimitChecker.ExceedsFatLimit(outputDirectory, sizeBefore))
        {
            ConversionState = new ConversionState.Failed(
                "Ce fichier dépassera 4 Go : le disque est en FAT32, qui ne l'accepte pas. " +
                "Choisissez un disque en NTFS ou exFAT.");
            PostJobActions.Handle(
                HistoryOperationKind.Merge, Path.GetFileName(finalPath), finalPath, sizeBefore, operationLabel, ConversionState!);
            return;
        }

        _cancellationSource = new CancellationTokenSource();
        _runner = new FFmpegRunner();
        PowerManagement.PreventSleep();

        try
        {
            var plan = await _commandBuilder.BuildMergePlanAsync(
                sources, SharedPreset, tempPath, concatListPath, _cancellationSource.Token);

            ConversionState = new ConversionState.Running(0);
            var totalDuration = sources.Sum(s => s.Duration);

            await _runner.RunAsync(
                plan.Arguments,
                totalDuration,
                progress => Application.Current?.Dispatcher.Invoke(() => ConversionState = new ConversionState.Running(progress)),
                _cancellationSource.Token);

            File.Move(tempPath, finalPath, overwrite: false);
            ConversionState = new ConversionState.Completed(finalPath);
        }
        catch (FFmpegCancelledException)
        {
            TryDelete(tempPath);
            ConversionState = new ConversionState.Cancelled();
        }
        catch (FFmpegNotFoundException ex)
        {
            TryDelete(tempPath);
            ConversionState = new ConversionState.Failed(ex.Message);
        }
        catch (Exception ex)
        {
            TryDelete(tempPath);
            var detail = ex is FFmpegFailedException failed ? failed.Message : ex.Message;
            ConversionState = new ConversionState.Failed($"La fusion a échoué.\n\nDétails : {detail}");
        }
        finally
        {
            TryDelete(concatListPath);
            _runner.Dispose();
            _runner = null;
            _cancellationSource.Dispose();
            _cancellationSource = null;
            PowerManagement.AllowSleep();
            PostJobActions.Handle(
                HistoryOperationKind.Merge, Path.GetFileName(finalPath), finalPath, sizeBefore, operationLabel, ConversionState!);
        }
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

    [RelayCommand]
    private void Cancel() => _runner?.Cancel();

    [RelayCommand]
    private void RevealInExplorer(string? path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
    }

    void IShortcutHandler.AddFiles() => ChooseVideos();

    void IShortcutHandler.RunPrimaryAction() => _ = MergeAsync();

    void IShortcutHandler.StopActiveWork() => Cancel();
}
