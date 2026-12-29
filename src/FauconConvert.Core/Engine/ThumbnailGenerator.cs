using System.Diagnostics;
using System.Text;

namespace FauconConvert.Core.Engine;

/// <summary>Frise d'images : une petite image JPEG par position choisie dans
/// la vidéo, pour repérer une section à l'œil avant de découper.</summary>
public static class ThumbnailGenerator
{
    public static async Task<IReadOnlyList<byte[]>> GenerateThumbnailsAsync(
        string path, double duration, int count, CancellationToken cancellationToken = default)
    {
        var ffmpegPath = FFmpegLocator.FfmpegPath;
        if (!File.Exists(ffmpegPath) || duration <= 0 || count <= 0)
        {
            return [];
        }

        var thumbnails = new List<byte[]>();
        for (var i = 0; i < count; i++)
        {
            // Au milieu de chaque tranche, jamais pile sur la dernière image
            // (souvent noire ou abîmée sur certains fichiers).
            var timestamp = duration * (i + 0.5) / count;
            var thumbnail = await GenerateOneAsync(ffmpegPath, path, timestamp, cancellationToken);
            if (thumbnail is not null)
            {
                thumbnails.Add(thumbnail);
            }
        }

        return thumbnails;
    }

    private static async Task<byte[]?> GenerateOneAsync(
        string ffmpegPath, string path, double timestamp, CancellationToken cancellationToken)
    {
        var tempOutput = Path.Combine(Path.GetTempPath(), $"fc-vignette-{Guid.NewGuid():N}.jpg");
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            foreach (var arg in new[]
                     {
                         "-y", "-v", "error",
                         "-ss", timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture),
                         "-i", path,
                         "-frames:v", "1",
                         "-vf", "scale=160:-1",
                         "-q:v", "5",
                         tempOutput,
                     })
            {
                startInfo.ArgumentList.Add(arg);
            }

            using var process = new Process { StartInfo = startInfo };
            process.Start();
            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            await stdoutTask;
            await stderrTask;

            if (process.ExitCode != 0 || !File.Exists(tempOutput))
            {
                return null;
            }

            return await File.ReadAllBytesAsync(tempOutput, cancellationToken);
        }
        catch
        {
            return null;
        }
        finally
        {
            try
            {
                if (File.Exists(tempOutput))
                {
                    File.Delete(tempOutput);
                }
            }
            catch
            {
                // Pas grave si le fichier temporaire ne peut pas être supprimé tout de suite.
            }
        }
    }
}
