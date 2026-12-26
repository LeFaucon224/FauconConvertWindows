namespace FauconConvert.Core.Storage;

/// <summary>RG12 : prévenir si le fichier dépassera 4 Go sur une clé USB en FAT32
/// (limite par fichier du système de fichiers, quelle que soit la place libre).</summary>
public static class FatLimitChecker
{
    private const long Fat32MaxFileSize = 4_294_967_295; // 4 Go moins 1 octet

    public static bool ExceedsFatLimit(string directory, long estimatedBytes)
    {
        if (estimatedBytes <= Fat32MaxFileSize)
        {
            return false;
        }

        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(directory) ?? directory);
            return string.Equals(drive.DriveFormat, "FAT32", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
