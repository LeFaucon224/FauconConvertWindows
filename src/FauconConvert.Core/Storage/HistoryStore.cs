using System.Text.Json;
using FauconConvert.Core.Models;

namespace FauconConvert.Core.Storage;

/// <summary>Historique des conversions, gardé dans un fichier JSON sous
/// %LocalAppData%\FauconConvert. Effacer l'historique n'efface aucun fichier.</summary>
public static class HistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string FilePath()
    {
        var directory = AppDataDirectory();
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "history.json");
    }

    private static string AppDataDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FauconConvert");

    public static IReadOnlyList<HistoryEntry> Load()
    {
        var path = FilePath();
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<List<HistoryEntry>>(json, JsonOptions) ?? [];
        }
        catch
        {
            // Un fichier corrompu ne doit pas empêcher le logiciel de démarrer.
            return [];
        }
    }

    public static void Save(IReadOnlyList<HistoryEntry> entries) =>
        File.WriteAllText(FilePath(), JsonSerializer.Serialize(entries, JsonOptions));

    /// <summary>Ajoute une ligne et garde les 500 dernières pour éviter
    /// qu'un fichier illimité ralentisse le logiciel avec le temps.</summary>
    public static void Append(HistoryEntry entry)
    {
        var entries = Load().ToList();
        entries.Add(entry);
        if (entries.Count > 500)
        {
            entries = entries.Skip(entries.Count - 500).ToList();
        }

        Save(entries);
    }
}
