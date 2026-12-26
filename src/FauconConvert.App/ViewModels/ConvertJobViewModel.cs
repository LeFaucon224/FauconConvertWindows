using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;

namespace FauconConvert.App.ViewModels;

/// <summary>Habillage d'un ConversionJob pour l'affichage (le modèle lui-même
/// n'est pas observable, pour rester utilisable sans WPF dans FauconConvert.Core).
/// Expose des propriétés déjà calculées plutôt que l'état brut, pour éviter
/// d'avoir à reconnaître chaque cas de ConversionState directement en XAML.</summary>
public partial class ConvertJobViewModel : ObservableObject
{
    public ConversionJob Job { get; }

    public MediaFile Source => Job.Source;

    [ObservableProperty]
    private ConversionState? state;

    [ObservableProperty]
    private bool isSelected;

    public ConvertJobViewModel(ConversionJob job)
    {
        Job = job;
        state = job.State;
    }

    /// <summary>À utiliser plutôt que de modifier Job.Operation directement :
    /// prévient l'affichage (taille estimée, par exemple) du changement.</summary>
    public void UpdateOperation(ConversionOperation operation)
    {
        Job.Operation = operation;
        OnPropertyChanged(nameof(EstimatedSizeText));
    }

    public bool IsIdle => State is null or ConversionState.Cancelled or ConversionState.Failed;

    public bool IsActive => State?.IsActive == true;

    public string StatusText => State switch
    {
        null => "En attente",
        ConversionState.Waiting => "En attente",
        ConversionState.Running running => $"{(int)Math.Round(running.Progress * 100)} %",
        ConversionState.Paused => "En pause",
        ConversionState.Completed => "Terminé",
        ConversionState.Failed => "Échec",
        ConversionState.Cancelled => "Annulé",
        _ => "",
    };

    public double ProgressValue => State switch
    {
        ConversionState.Running running => running.Progress,
        ConversionState.Paused paused => paused.Progress,
        ConversionState.Completed => 1.0,
        _ => 0.0,
    };

    public bool IsRunning => State is ConversionState.Running or ConversionState.Waiting;

    public bool ShowsProgressBar => State is ConversionState.Running or ConversionState.Paused;

    public bool CanPause => State is ConversionState.Running;

    public bool CanResume => State is ConversionState.Paused;

    public bool IsCompleted => State is ConversionState.Completed;

    public string? CompletedPath => State is ConversionState.Completed completed ? completed.OutputPath : null;

    public string? FailureMessage => State is ConversionState.Failed failed ? failed.Message : null;

    /// <summary>Taille estimée après compression (si l'opération est une
    /// compression), sinon la taille d'origine.</summary>
    public string EstimatedSizeText => Job.Operation is ConversionOperation.Compress compress
        ? FormatFileSize(CompressionEstimator.EstimatedOutputSize(Source, compress.Preset))
        : Source.FileSizeText;

    private static string FormatFileSize(long bytes)
    {
        string[] units = ["o", "Ko", "Mo", "Go", "To"];
        double size = bytes;
        var unitIndex = 0;
        while (size >= 1000 && unitIndex < units.Length - 1)
        {
            size /= 1000;
            unitIndex++;
        }

        var format = unitIndex == 0 ? "0" : "0.#";
        return $"{size.ToString(format, CultureInfo.InvariantCulture)} {units[unitIndex]}";
    }

    partial void OnStateChanged(ConversionState? value)
    {
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ProgressValue));
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(ShowsProgressBar));
        OnPropertyChanged(nameof(CanPause));
        OnPropertyChanged(nameof(CanResume));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(CompletedPath));
        OnPropertyChanged(nameof(FailureMessage));
    }
}
