using System.Diagnostics;
using System.Text;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using Xunit;

namespace FauconConvert.Core.Tests;

/// <summary>Convertit vraiment une petite vidéo de bout en bout (copie
/// directe, puis recompression) avec le FFmpeg téléchargé par
/// scripts/get-ffmpeg.ps1. Se passe tout seul si FFmpeg n'est pas encore là.</summary>
public class ConvertIntegrationTests
{
    [Theory]
    [InlineData(OutputFormat.Mkv, "mkv")]
    [InlineData(OutputFormat.WebM, "webm")]
    [InlineData(OutputFormat.Avi, "avi")]
    [InlineData(OutputFormat.Gif, "gif")]
    public async Task EachFormatProducesARealFile(OutputFormat format, string expectedExtension)
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-sortie-{Guid.NewGuid():N}.{expectedExtension}");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libopenh264", withAudio: format != OutputFormat.Gif);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);

            // Forcer la recompression (plutôt que la copie directe) pour que
            // le test exerce vraiment libvpx-vp9 / mpeg4 / la palette GIF.
            var preset = new OutputPreset { Format = format, UseDirectCopyWhenPossible = false, VideoCodec = VideoCodecChoice.H264 };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildConvertPlanAsync(source, preset, outputPath);
            Assert.False(plan.IsDirectCopy);

            using var runner = new FFmpegRunner();
            await runner.RunAsync(plan.Arguments, source.Duration, _ => { });

            Assert.True(File.Exists(outputPath));
            Assert.True(new FileInfo(outputPath).Length > 0);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task WaveformGeneratorReadsRealAudioFromAVideo()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-son-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libopenh264", withAudio: true, durationSeconds: 2);

            var peaks = await WaveformGenerator.GeneratePeaksAsync(sourcePath, trackIndex: 0, sampleCount: 40);

            Assert.Equal(40, peaks.Length);
            Assert.Contains(peaks, p => p > 0.05f); // un bip à 1000 Hz ne doit pas donner une forme d'onde plate
        }
        finally
        {
            File.Delete(sourcePath);
        }
    }

    [Fact]
    public async Task RemoveAudioKeepsTheImageAndDropsTheSound()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-muet-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libopenh264", withAudio: true);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);

            var plan = CommandBuilder.BuildRemoveAudioPlan(source, outputPath);
            using var runner = new FFmpegRunner();
            await runner.RunAsync(plan.Arguments, source.Duration, _ => { });

            var result = await probe.ProbeAsync(outputPath);
            Assert.False(result.HasAudio);
            Assert.Equal(source.VideoCodec, result.VideoCodec);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task ExtractAudioProducesAnMp3WithTheTrimmedDuration()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-son-{Guid.NewGuid():N}.mp3");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libopenh264", withAudio: true, durationSeconds: 6);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);

            var preset = new AudioOutputPreset { Format = AudioOutputFormat.Mp3, NormalizeVolume = false };
            var plan = CommandBuilder.BuildAudioPlan(source, preset, (1, 4), outputPath);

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
    public async Task DirectCopyProducesAPlayableMp4WithTheSameDuration()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-sortie-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libopenh264", withAudio: true);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);
            Assert.Equal("h264", source.VideoCodec);

            var preset = new OutputPreset { Format = OutputFormat.Mp4, UseDirectCopyWhenPossible = true };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildConvertPlanAsync(source, preset, outputPath);
            Assert.True(plan.IsDirectCopy);

            using var runner = new FFmpegRunner();
            double lastProgress = 0;
            await runner.RunAsync(plan.Arguments, source.Duration, p => lastProgress = p);

            Assert.True(File.Exists(outputPath));
            var result = await probe.ProbeAsync(outputPath);
            Assert.Equal(source.VideoCodec, result.VideoCodec);
            Assert.InRange(result.Duration, source.Duration - 0.1, source.Duration + 0.1);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RecompressesWhenDirectCopyIsNotPossible()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        // Un conteneur WebM (VP9) force la recompression vers H.264/MP4.
        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.webm");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-sortie-{Guid.NewGuid():N}.mp4");
        try
        {
            await CreateTestVideoAsync(sourcePath, "libvpx-vp9", withAudio: false);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);
            Assert.Equal("vp9", source.VideoCodec);

            var preset = new OutputPreset { Format = OutputFormat.Mp4, UseDirectCopyWhenPossible = true, VideoCodec = VideoCodecChoice.H264 };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildConvertPlanAsync(source, preset, outputPath);
            Assert.False(plan.IsDirectCopy);

            using var runner = new FFmpegRunner();
            var progressValues = new List<double>();
            await runner.RunAsync(plan.Arguments, source.Duration, p => progressValues.Add(p));

            Assert.True(File.Exists(outputPath));
            var result = await probe.ProbeAsync(outputPath);
            Assert.Equal("h264", result.VideoCodec);
            Assert.NotEmpty(progressValues);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task CancellingStopsFFmpegAndThrows()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var sourcePath = Path.Combine(Path.GetTempPath(), $"fc-source-{Guid.NewGuid():N}.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"fc-sortie-{Guid.NewGuid():N}.mp4");
        try
        {
            // Une source assez longue et grande pour que la recompression
            // prenne clairement plus d'une seconde (sans ça, libopenh264 sur
            // un si petit essai peut finir avant qu'on ait eu le temps d'annuler).
            await CreateTestVideoAsync(
                sourcePath, "libopenh264", withAudio: false, durationSeconds: 20, width: 1280, height: 720, frameRate: 30);

            var probe = new FFprobeService();
            var source = await probe.ProbeAsync(sourcePath);

            var preset = new OutputPreset { Format = OutputFormat.Mp4, UseDirectCopyWhenPossible = false, VideoCodec = VideoCodecChoice.H264 };
            var builder = new CommandBuilder(new EncoderDetector());
            var plan = await builder.BuildConvertPlanAsync(source, preset, outputPath);

            using var runner = new FFmpegRunner();
            var runTask = runner.RunAsync(plan.Arguments, source.Duration, _ => { });

            await Task.Delay(1000);
            runner.Cancel();

            await Assert.ThrowsAsync<FFmpegCancelledException>(() => runTask);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(outputPath);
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
