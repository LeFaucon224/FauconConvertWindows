using System.Diagnostics;
using System.Text;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using Xunit;

namespace FauconConvert.Core.Tests;

/// <summary>Compresse, découpe et fusionne vraiment de petites vidéos de bout
/// en bout avec le FFmpeg téléchargé par scripts/get-ffmpeg.ps1. Se passe
/// tout seul si FFmpeg n'est pas encore là.</summary>
public class CompressTrimMergeIntegrationTests
{
    [Fact]
    public async Task CompressProducesASmallerPlayableFile()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-compresse-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(
                sourcePath, "libopenh264", withAudio: true, durationSeconds: 3, width: 640, height: 480, frameRate: 25);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);

            var preset = new CompressionPreset { Level = CompressionLevel.Strong, VideoCodec = VideoCodecChoice.H264 };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildCompressPlanAsync(source, preset, outputPath);

            using var runner = new FFmpegRunner();
            await runner.RunAsync(plan.Arguments, source.Duration, _ => { });

            Assert.True(File.Exists(outputPath));
            var result = await probe.ProbeAsync(outputPath);
            Assert.InRange(result.Duration, source.Duration - 0.2, source.Duration + 0.2);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task FastTrimProducesTheExactRequestedDuration()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-decoupe-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libopenh264", withAudio: true, durationSeconds: 6);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);

            var preset = new TrimPreset { Range = (1, 4), CutType = TrimCutType.Fast };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildTrimPlanAsync(source, preset, outputPath);
            Assert.True(plan.IsDirectCopy);

            using var runner = new FFmpegRunner();
            await runner.RunAsync(plan.Arguments, 3, _ => { });

            Assert.True(File.Exists(outputPath));
            var result = await probe.ProbeAsync(outputPath);
            Assert.InRange(result.Duration, 2.5, 3.5);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task PreciseTrimRecompressesToTheExactRequestedDuration()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-decoupe-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libopenh264", withAudio: true, durationSeconds: 6);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);

            var preset = new TrimPreset { Range = (1, 4), CutType = TrimCutType.Precise };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildTrimPlanAsync(source, preset, outputPath);
            Assert.False(plan.IsDirectCopy);

            using var runner = new FFmpegRunner();
            await runner.RunAsync(plan.Arguments, 3, _ => { });

            Assert.True(File.Exists(outputPath));
            var result = await probe.ProbeAsync(outputPath);
            Assert.InRange(result.Duration, 2.5, 3.5);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task MergeConcatenatesTwoMatchingClipsDirectly()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var firstPath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var secondPath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-fusion-{Guid.NewGuid():N}.mp4");
        var concatListPath = Path.Combine(Path.GetTempPath(), $"fc-liste-{Guid.NewGuid():N}.txt");
        try
        {
            await CreateTestVideoAsync(firstPath, "libopenh264", withAudio: true, durationSeconds: 2);
            await CreateTestVideoAsync(secondPath, "libopenh264", withAudio: true, durationSeconds: 2);

            var probe = new FFprobeService();
            var first = await probe.ProbeAsync(firstPath);
            var second = await probe.ProbeAsync(secondPath);
            Assert.True(MergeCompatibility.CanConcatenateDirectly([first, second]));

            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildMergePlanAsync([first, second], new MergePreset(), outputPath, concatListPath);
            Assert.True(plan.IsDirectCopy);

            using var runner = new FFmpegRunner();
            await runner.RunAsync(plan.Arguments, first.Duration + second.Duration, _ => { });

            Assert.True(File.Exists(outputPath));
            var result = await probe.ProbeAsync(outputPath);
            Assert.InRange(result.Duration, 3.5, 4.5);
        }
        finally
        {
            File.Delete(firstPath);
            File.Delete(secondPath);
            File.Delete(outputPath);
            File.Delete(concatListPath);
        }
    }

    [Fact]
    public async Task MergeRecompressesAndScalesMismatchedClips()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var firstPath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var secondPath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-fusion-{Guid.NewGuid():N}.mp4");
        var concatListPath = Path.Combine(Path.GetTempPath(), $"fc-liste-{Guid.NewGuid():N}.txt");
        try
        {
            await CreateTestVideoAsync(firstPath, "libopenh264", withAudio: true, durationSeconds: 2, width: 640, height: 480);
            await CreateTestVideoAsync(secondPath, "libopenh264", withAudio: true, durationSeconds: 2, width: 320, height: 240);

            var probe = new FFprobeService();
            var first = await probe.ProbeAsync(firstPath);
            var second = await probe.ProbeAsync(secondPath);
            Assert.False(MergeCompatibility.CanConcatenateDirectly([first, second]));

            var preset = new MergePreset { Resolution = VideoResolution.Sd };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildMergePlanAsync([first, second], preset, outputPath, concatListPath);
            Assert.False(plan.IsDirectCopy);

            using var runner = new FFmpegRunner();
            await runner.RunAsync(plan.Arguments, first.Duration + second.Duration, _ => { });

            Assert.True(File.Exists(outputPath));
            var result = await probe.ProbeAsync(outputPath);
            Assert.InRange(result.Duration, 3.5, 4.5);
            Assert.Equal(480, result.Height);
        }
        finally
        {
            File.Delete(firstPath);
            File.Delete(secondPath);
            File.Delete(outputPath);
            File.Delete(concatListPath);
        }
    }

    private static async Task CreateTestVideoAsync(
        string outputPath,
        string videoCodec,
        bool withAudio,
        int durationSeconds = 1,
        int width = 320,
        int height = 240,
        int frameRate = 10)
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
        };
        if (withAudio)
        {
            args.AddRange(["-f", "lavfi", "-i", $"sine=frequency=1000:duration={durationSeconds}"]);
        }

        args.AddRange(["-c:v", videoCodec]);
        if (videoCodec is "libopenh264")
        {
            args.AddRange(["-pix_fmt", "yuv420p"]);
        }
        if (withAudio)
        {
            args.AddRange(["-c:a", "aac"]);
        }
        args.Add(outputPath);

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
