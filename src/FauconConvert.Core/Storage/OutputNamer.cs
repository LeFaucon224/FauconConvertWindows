namespace FauconConvert.Core.Storage;

/// <summary>RG1 (dossier de sortie par défaut), RG2 (jamais écraser un
/// fichier existant), RG3 (écrire dans un fichier temporaire puis le
/// renommer une fois terminé).</summary>
public static class OutputNamer
{
    public static string DefaultVideoOutputDirectory()
    {
        var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        var directory = Path.Combine(videos, "Convertis");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public static string DefaultAudioOutputDirectory()
    {
        var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        var directory = Path.Combine(music, "Extraits");
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>Réglages : dossier choisi par l'utilisateur, sinon le dossier par défaut.</summary>
    public static string VideoOutputDirectory(string? overrideDirectory)
    {
        if (string.IsNullOrWhiteSpace(overrideDirectory))
        {
            return DefaultVideoOutputDirectory();
        }

        Directory.CreateDirectory(overrideDirectory);
        return overrideDirectory;
    }

    /// <summary>Réglages : dossier choisi par l'utilisateur, sinon le dossier par défaut.</summary>
    public static string AudioOutputDirectory(string? overrideDirectory)
    {
        if (string.IsNullOrWhiteSpace(overrideDirectory))
        {
            return DefaultAudioOutputDirectory();
        }

        Directory.CreateDirectory(overrideDirectory);
        return overrideDirectory;
    }

    /// <summary>Ajoute « (2) », « (3) »... si le nom existe déjà ; n'écrase jamais.</summary>
    public static string AvailablePath(string baseName, string extension, string directory)
    {
        var candidate = Path.Combine(directory, $"{baseName}.{extension}");
        var counter = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, $"{baseName} ({counter}).{extension}");
            counter++;
        }

        return candidate;
    }

    /// <summary>Garde l'extension finale : FFmpeg devine le format de sortie
    /// d'après l'extension du nom de fichier, un nom sans extension le ferait échouer.</summary>
    public static string TemporaryPath(string finalPath)
    {
        var directory = Path.GetDirectoryName(finalPath) ?? "";
        var name = Path.GetFileNameWithoutExtension(finalPath);
        var extension = Path.GetExtension(finalPath).TrimStart('.');
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return Path.Combine(directory, $".{name}-{suffix}.{extension}");
    }
}
