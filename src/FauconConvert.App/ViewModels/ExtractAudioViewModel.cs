using System.Diagnostics;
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

public partial class ExtractAudioViewModel : ObservableObject, IHasActiveWork, IShortcutHandler
{
    private static readonly string[] AcceptedExtensions =
        [".mov", ".mp4", ".m4v", ".mkv", ".avi", ".webm", ".flv", ".wmv", ".3gp", ".mpg", ".mpeg", ".ts"];

    private readonly FFprobeService _ffprobe = new();
    private readonly JobQueue _queue;
    private Guid? _currentJobId;

    public ExtractAudioViewModel()
    {
        var settings = SettingsStore.Load();
        _queue = new JobQueue(
            new CommandBuilder(new EncoderDetector(preferHardwareAcceleration: settings.UseHardwareAcceleration)),
            settings.MaxConcurrentConversions,
            settings.VideoOutputDirectory,
            settings.AudioOutputDirectory);
    }

    [ObservableProperty]
    private MediaFile? sourceFile;

    [ObservableProperty]
    private double trimStart;

    [ObservableProperty]
    private double trimEnd;

    [ObservableProperty]
    private float[] waveformPeaks = [];

    [ObservableProperty]
    private bool isProbing;

    [ObservableProperty]
    private bool isGeneratingWaveform;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private ConversionState? conversionState;

    [ObservableProperty]
    private int trackIndex;

    [ObservableProperty]
    private AudioOutputFormat format = AudioOutputFormat.Mp3;

    [ObservableProperty]
    private int bitrateKbps = 320;

    [ObservableProperty]
    private bool normalizeVolume = true;

    [ObservableProperty]
    private bool fadeInOut;

    public bool HasAudio => SourceFile?.HasAudio == true;

    public IReadOnlyList<AudioTrackInfo> Tracks => SourceFile?.AudioTracks ?? [];

    public bool HasMultipleTracks => Tracks.Count > 1;

    public static IReadOnlyList<EnumOption<AudioOutputFormat>> FormatOptions { get; } =
    [
        new(AudioOutputFormat.Mp3, "MP3"),
        new(AudioOutputFormat.M4a, "M4A"),
        new(AudioOutputFormat.Aac, "AAC"),
        new(AudioOutputFormat.Wav, "WAV"),
        new(AudioOutputFormat.Flac, "FLAC"),
        new(AudioOutputFormat.Ogg, "OGG"),
    ];

    public string StatusText => ConversionState switch
    {
        null => "",
        ConversionState.Waiting => "En attente",
        ConversionState.Running running => $"{(int)Math.Round(running.Progress * 100)} %",
        ConversionState.Paused => "En pause",
        ConversionState.Completed => "Terminé",
        ConversionState.Failed => "Échec",
        ConversionState.Cancelled => "Annulé",
        _ => "",
    };

    public double ProgressValue => ConversionState switch
    {
        ConversionState.Running running => running.Progress,
        ConversionState.Paused paused => paused.Progress,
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
    private void ChooseVideo()
    {
        var dialog = new OpenFileDialog
        {
            Multiselect = false,
            Filter = "Vidéos|*.mov;*.mp4;*.m4v;*.mkv;*.avi;*.webm;*.flv;*.wmv;*.3gp;*.mpg;*.mpeg;*.ts|Tous les fichiers|*.*",
        };
        if (dialog.ShowDialog() == true)
        {
            _ = LoadAsync(dialog.FileName);
        }
    }

    public async Task LoadAsync(string path)
    {
        var extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (!AcceptedExtensions.Contains(extension))
        {
            return;
        }

        ErrorMessage = null;
        IsProbing = true;
        ConversionState = null;

        try
        {
            var file = await _ffprobe.ProbeAsync(path);
            SourceFile = file;
            TrimStart = 0;
            TrimEnd = file.Duration;
            TrackIndex = 0;
            OnPropertyChanged(nameof(HasAudio));
            OnPropertyChanged(nameof(Tracks));
            OnPropertyChanged(nameof(HasMultipleTracks));

            if (file.HasAudio)
            {
                await GenerateWaveformAsync();
            }
        }
        catch (FFprobeNotFoundException)
        {
            ErrorMessage = "FFmpeg n'est pas encore inclus dans cette version de test.";
        }
        catch
        {
            ErrorMessage = "Ce fichier est illisible ou incomplet.";
        }
        finally
        {
            IsProbing = false;
        }
    }

    private async Task GenerateWaveformAsync()
    {
        if (SourceFile is null)
        {
            return;
        }

        IsGeneratingWaveform = true;
        WaveformPeaks = await WaveformGenerator.GeneratePeaksAsync(SourceFile.Path, TrackIndex, sampleCount: 80);
        IsGeneratingWaveform = false;
    }

    /// <summary>Changer de piste (ComboBox) : on redessine la forme d'onde
    /// pour celle choisie. Ne se déclenche que sur un vrai changement, donc
    /// le premier chargement (où TrackIndex est déjà à 0 par défaut) passe
    /// par l'appel explicite dans LoadAsync, pas par ce déclencheur.</summary>
    partial void OnTrackIndexChanged(int value)
    {
        _ = GenerateWaveformAsync();
    }

    [RelayCommand]
    private void Extract()
    {
        if (SourceFile is not { } source || TrimEnd <= TrimStart)
        {
            return;
        }

        var preset = new AudioOutputPreset
        {
            Format = Format,
            BitrateKbps = BitrateKbps,
            TrackIndex = TrackIndex,
            NormalizeVolume = NormalizeVolume,
            FadeInOut = FadeInOut,
        };
        var job = new ConversionJob
        {
            Source = source,
            Operation = new ConversionOperation.ExtractAudio(preset, (TrimStart, TrimEnd)),
        };
        _currentJobId = job.Id;
        _ = RunAsync(job);
    }

    private async Task RunAsync(ConversionJob job)
    {
        await foreach (var state in _queue.RunAsync(job))
        {
            var captured = state;
            Application.Current?.Dispatcher.Invoke(() => ConversionState = captured);
            PostJobActions.Handle(HistoryOperationKind.ExtractAudio, job.Source, "Son extrait", captured);
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        if (_currentJobId is { } id)
        {
            _queue.Cancel(id);
        }
    }

    [RelayCommand]
    private void RevealInExplorer(string? path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
    }

    void IShortcutHandler.AddFiles() => ChooseVideo();

    void IShortcutHandler.RunPrimaryAction() => Extract();

    void IShortcutHandler.StopActiveWork() => Cancel();
}
