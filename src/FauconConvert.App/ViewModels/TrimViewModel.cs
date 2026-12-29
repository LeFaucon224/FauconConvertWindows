using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FauconConvert.App.Services;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using FauconConvert.Core.Queue;
using FauconConvert.Core.Storage;
using Microsoft.Win32;

namespace FauconConvert.App.ViewModels;

public partial class TrimViewModel : ObservableObject, IHasActiveWork, IShortcutHandler
{
    private const int ThumbnailCount = 12;

    private static readonly string[] AcceptedExtensions =
        [".mov", ".mp4", ".m4v", ".mkv", ".avi", ".webm", ".flv", ".wmv", ".3gp", ".mpg", ".mpeg", ".ts"];

    private readonly FFprobeService _ffprobe = new();
    private readonly JobQueue _queue;
    private Guid? _currentJobId;

    public ObservableCollection<BitmapImage> Thumbnails { get; } = [];

    public TrimViewModel()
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
    private bool isProbing;

    [ObservableProperty]
    private bool isGeneratingThumbnails;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private ConversionState? conversionState;

    [ObservableProperty]
    private TrimCutType cutType = TrimCutType.Fast;

    [ObservableProperty]
    private OutputFormat format = OutputFormat.Mp4;

    public static IReadOnlyList<EnumOption<TrimCutType>> CutTypeOptions { get; } =
    [
        new(TrimCutType.Fast, "Rapide, sans perte"),
        new(TrimCutType.Precise, "Précise"),
    ];

    public static IReadOnlyList<EnumOption<OutputFormat>> FormatOptions { get; } =
    [
        new(OutputFormat.Mp4, "MP4"),
        new(OutputFormat.Mov, "MOV"),
        new(OutputFormat.Mkv, "MKV"),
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
        Thumbnails.Clear();

        try
        {
            var file = await _ffprobe.ProbeAsync(path);
            SourceFile = file;
            TrimStart = 0;
            TrimEnd = file.Duration;
            IsProbing = false;

            await GenerateThumbnailsAsync();
        }
        catch (FFprobeNotFoundException)
        {
            ErrorMessage = "FFmpeg n'est pas encore inclus dans cette version de test.";
            IsProbing = false;
        }
        catch
        {
            ErrorMessage = "Ce fichier est illisible ou incomplet.";
            IsProbing = false;
        }
    }

    private async Task GenerateThumbnailsAsync()
    {
        if (SourceFile is not { } source)
        {
            return;
        }

        IsGeneratingThumbnails = true;
        var thumbnails = await ThumbnailGenerator.GenerateThumbnailsAsync(source.Path, source.Duration, ThumbnailCount);
        Thumbnails.Clear();
        foreach (var bytes in thumbnails)
        {
            Thumbnails.Add(ToBitmapImage(bytes));
        }

        IsGeneratingThumbnails = false;
    }

    private static BitmapImage ToBitmapImage(byte[] jpegBytes)
    {
        using var stream = new MemoryStream(jpegBytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    [RelayCommand]
    private void Trim()
    {
        if (SourceFile is not { } source || TrimEnd <= TrimStart)
        {
            return;
        }

        var preset = new TrimPreset
        {
            Range = (TrimStart, TrimEnd),
            CutType = CutType,
            Format = Format,
        };
        var job = new ConversionJob { Source = source, Operation = new ConversionOperation.Trim(preset) };
        _currentJobId = job.Id;
        _ = RunAsync(job);
    }

    private async Task RunAsync(ConversionJob job)
    {
        await foreach (var state in _queue.RunAsync(job))
        {
            var captured = state;
            Application.Current?.Dispatcher.Invoke(() => ConversionState = captured);
            PostJobActions.Handle(HistoryOperationKind.Trim, job.Source, "Découpe", captured);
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

    void IShortcutHandler.RunPrimaryAction() => Trim();

    void IShortcutHandler.StopActiveWork() => Cancel();
}
