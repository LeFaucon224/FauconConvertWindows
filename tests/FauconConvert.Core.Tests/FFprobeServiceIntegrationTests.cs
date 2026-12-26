using System.Diagnostics;
using System.Text;
using FauconConvert.Core.Engine;
using Xunit;

namespace FauconConvert.Core.Tests;

/// <summary>Teste FFprobeService sur une vraie petite vidéo créée par FFmpeg
/// (cahier des charges : tests d'intégration). Se passe tout seul si FFmpeg
/// n'a pas encore été téléchargé (scripts/get-ffmpeg.ps1), pour ne pas
/// bloquer un poste de développement qui ne l'a pas encore lancé.</summary>
public class FFprobeServiceIntegrationTests
{
    [Fact]
    public async Task ProbesARealShortTestVideo()
    {
        var ffmpegPath = FFmpegLocator.FfmpegPath;
        if (!File.Exists(ffmpegPath))
        {
            return;
        }

        var tempVideo = Path.Combine(Path.GetTempPath(), $"fc-essai-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(ffmpegPath, tempVideo);
            Assert.True(File.Exists(tempVideo));

            var service = new FFprobeService();
            var file = await service.ProbeAsync(tempVideo);

            Assert.Equal(320, file.Width);
            Assert.Equal(240, file.Height);
            Assert.InRange(file.Duration, 0.8, 1.3);
            Assert.Equal("h264", file.VideoCodec);
            Assert.True(file.HasAudio);
            Assert.Equal("aac", file.AudioTracks[0].Codec);
        }
        finally
        {
            if (File.Exists(tempVideo))
            {
                File.Delete(tempVideo);
            }
        }
    }

    private static async Task CreateTestVideoAsync(string ffmpegPath, string outputPath)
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

        // libopenh264 : le seul encodeur garanti présent sur n'importe quel
        // ordinateur (sans accélération matérielle), idéal pour un essai.
        foreach (var arg in new[]
                 {
                     "-y", "-v", "error",
                     "-f", "lavfi", "-i", "testsrc=duration=1:size=320x240:rate=10",
                     "-f", "lavfi", "-i", "sine=frequency=1000:duration=1",
                     "-c:v", "libopenh264", "-pix_fmt", "yuv420p",
                     "-c:a", "aac",
                     outputPath,
                 })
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
