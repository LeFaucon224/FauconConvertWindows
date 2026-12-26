using System.Diagnostics;
using System.IO;
using FauconConvert.Core.Models;
using FauconConvert.Core.Storage;

namespace FauconConvert.App.Services;

/// <summary>Ce qui doit se passer une fois une tâche terminée (succès, échec
/// ou annulation) : historique, ouverture du dossier et notification, selon
/// les réglages. Appelé par chaque écran à chaque changement d'état.</summary>
internal static class PostJobActions
{
    public static void Handle(HistoryOperationKind kind, MediaFile source, string operationLabel, ConversionState state) =>
        Handle(kind, source.Name, source.Path, source.FileSize, operationLabel, state);

    public static void Handle(
        HistoryOperationKind kind, string sourceName, string sourcePath, long sizeBefore, string operationLabel, ConversionState state)
    {
        if (state is not (ConversionState.Completed or ConversionState.Failed or ConversionState.Cancelled))
        {
            return;
        }

        var settings = SettingsStore.Load();

        if (settings.KeepHistory)
        {
            HistoryStore.Append(BuildEntry(kind, sourceName, sourcePath, sizeBefore, operationLabel, state));
        }

        if (state is ConversionState.Completed completed)
        {
            if (settings.OpenFolderAfterCompletion)
            {
                TryRevealInExplorer(completed.OutputPath);
            }

            if (settings.ShowNotificationOnCompletion)
            {
                NotificationService.ShowCompleted(sourceName);
            }
        }
    }

    private static HistoryEntry BuildEntry(
        HistoryOperationKind kind, string sourceName, string sourcePath, long sizeBefore, string operationLabel, ConversionState state) =>
        state switch
        {
            ConversionState.Completed completed => new HistoryEntry
            {
                Date = DateTimeOffset.Now,
                Kind = kind,
                SourceName = sourceName,
                SourcePath = sourcePath,
                OperationLabel = operationLabel,
                SizeBefore = sizeBefore,
                SizeAfter = TryGetFileSize(completed.OutputPath),
                Status = HistoryStatus.Completed,
                OutputPath = completed.OutputPath,
            },
            ConversionState.Failed failed => new HistoryEntry
            {
                Date = DateTimeOffset.Now,
                Kind = kind,
                SourceName = sourceName,
                SourcePath = sourcePath,
                OperationLabel = operationLabel,
                SizeBefore = sizeBefore,
                Status = HistoryStatus.Failed,
                ErrorMessage = failed.Message,
            },
            _ => new HistoryEntry
            {
                Date = DateTimeOffset.Now,
                Kind = kind,
                SourceName = sourceName,
                SourcePath = sourcePath,
                OperationLabel = operationLabel,
                SizeBefore = sizeBefore,
                Status = HistoryStatus.Cancelled,
            },
        };

    private static long? TryGetFileSize(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch
        {
            return null;
        }
    }

    private static void TryRevealInExplorer(string path)
    {
        try
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
        catch
        {
            // Pas grave si l'Explorateur ne peut pas être ouvert automatiquement.
        }
    }
}
