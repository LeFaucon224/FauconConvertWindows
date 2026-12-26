namespace FauconConvert.Core.Engine;

/// <summary>Trouve ffmpeg.exe et ffprobe.exe à côté de l'application (une fois
/// publiée), ou dans vendor/ffmpeg pendant le développement.</summary>
public static class FFmpegLocator
{
    public static string FfmpegPath => Locate("ffmpeg.exe");

    public static string FfprobePath => Locate("ffprobe.exe");

    private static string Locate(string fileName)
    {
        var baseDirectory = AppContext.BaseDirectory;
        var besideApp = Path.Combine(baseDirectory, fileName);
        if (File.Exists(besideApp))
        {
            return besideApp;
        }

        // Pendant le développement : remonte jusqu'à trouver vendor/ffmpeg
        // (le dossier de build n'est pas forcément à la racine du dépôt).
        var directory = new DirectoryInfo(baseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "vendor", "ffmpeg", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            directory = directory.Parent;
        }

        return besideApp;
    }
}
