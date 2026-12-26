using System.Text.Json;
using FauconConvert.Core.Models;

namespace FauconConvert.Core.Storage;

/// <summary>Réglages généraux, gardés dans un fichier JSON sous
/// %LocalAppData%\FauconConvert. Les changements sont enregistrés tout de suite.</summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string FilePath()
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FauconConvert");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "settings.json");
    }

    public static AppSettings Load()
    {
        var path = FilePath();
        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            // Un fichier corrompu ne doit pas empêcher le logiciel de démarrer.
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings) =>
        File.WriteAllText(FilePath(), JsonSerializer.Serialize(settings, JsonOptions));
}
