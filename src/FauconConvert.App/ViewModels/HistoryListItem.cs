using System.Globalization;
using FauconConvert.Core.Models;

namespace FauconConvert.App.ViewModels;

/// <summary>Soit un en-tête de groupe (« Aujourd'hui », « Hier »…), soit une
/// ligne : l'ItemsControl de HistoryView choisit le bon gabarit selon le type.</summary>
public abstract class HistoryListItem
{
    public static string DayLabel(DateTimeOffset date)
    {
        var today = DateTimeOffset.Now.Date;
        var day = date.Date;
        if (day == today)
        {
            return "Aujourd'hui";
        }

        if (day == today.AddDays(-1))
        {
            return "Hier";
        }

        return day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }
}

public sealed class HistoryHeaderItem(string label) : HistoryListItem
{
    public string Label { get; } = label;
}

public sealed class HistoryRowItem(HistoryEntry entry) : HistoryListItem
{
    public HistoryEntry Entry { get; } = entry;

    public string SourceName => Entry.SourceName;

    public string OperationLabel => Entry.OperationLabel;

    public string SizeText => Entry.Status == HistoryStatus.Completed && Entry.SizeAfter is { } after
        ? $"{FormatSize(Entry.SizeBefore)} → {FormatSize(after)}"
        : FormatSize(Entry.SizeBefore);

    public string StatusText => Entry.Status switch
    {
        HistoryStatus.Completed => "Terminé",
        HistoryStatus.Failed => "Échec",
        HistoryStatus.Cancelled => "Annulé",
        _ => "",
    };

    public bool IsCompleted => Entry.Status == HistoryStatus.Completed;

    public bool CanRedo => !IsCompleted && Entry.CanRedo;

    private static string FormatSize(long bytes)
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
}
