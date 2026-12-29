using System.Diagnostics;
using System.Text;
using FauconConvert.Core.Engine;
using Xunit;

namespace FauconConvert.Core.Tests;

public class ThumbnailGeneratorTests
{
    [Fact]
    public async Task GeneratesTheRequestedNumberOfRealJpegThumbnails()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(sourcePath, durationSeconds: 4, width: 320, height: 240, frameRate: 10);

            var thumbnails = await ThumbnailGenerator.GenerateThumbnailsAsync(sourcePath, duration: 4, count: 5);

            Assert.Equal(5, thumbnails.Count);
            Assert.All(thumbnails, thumbnail =>
            {
                Assert.True(thumbnail.Length > 0);
                // En-tête JPEG (FF D8) : confirme que ce sont de vraies images, pas du vide.
                Assert.Equal(0xFF, thumbnail[0]);
                Assert.Equal(0xD8, thumbnail[1]);
            });
        }
        finally
        {
            File.Delete(sourcePath);
        }
    }

    [Fact]
    public async Task ReturnsNoThumbnailsWhenDurationIsZero()
    {
        var thumbnails = await ThumbnailGenerator.GenerateThumbnailsAsync(@"C:\videos\clip.mp4", duration: 0, count: 5);
        Assert.Empty(thumbnails);
    }

    private static async Task CreateTestVideoAsync(
        string outputPath, int durationSeconds, int width, int height, int frameRate)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = FFmpegLocator.FfmpegPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        var args = new List<string>
        {
            "-y", "-v", "error",
            "-f", "lavfi", "-i", $"testsrc=duration={durationSeconds}:size={width}x{height}:rate={frameRate}",
            "-c:v", "libopenh264", "-pix_fmt", "yuv420p",
            outputPath,
        };

        foreach (var arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = startInfo };
        process.Start();
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var stderr = await stderrTask;
        await stdoutTask;

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Échec de FFmpeg pour créer la vidéo de test : {stderr}");
        }
    }
}
