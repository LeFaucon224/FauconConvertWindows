using System.Diagnostics;
using System.Text;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using FauconConvert.Core.Queue;
using FauconConvert.Core.Storage;
using Xunit;

namespace FauconConvert.Core.Tests;

/// <summary>RG6 (limite de conversions en même temps) et RG7 (l'échec d'une
/// vidéo n'arrête pas les autres), avec le FFmpeg réel téléchargé par
/// scripts/get-ffmpeg.ps1. Se passe tout seul si FFmpeg n'est pas encore là.</summary>
public class JobQueueTests
{
    [Fact]
    public async Task LimitsHowManyConversionsRunAtOnce()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var baseName1 = $"fc-file-dattente-1-{Guid.NewGuid():N}";
        var baseName2 = $"fc-file-dattente-2-{Guid.NewGuid():N}";
        var source1Path = Path.Combine(Path.GetTempPath(), $"{baseName1}.mp4");
        var source2Path = Path.Combine(Path.GetTempPath(), $"{baseName2}.mp4");
        var outputDirectory = OutputNamer.DefaultVideoOutputDirectory();

        try
        {
            await CreateTestVideoAsync(source1Path, durationSeconds: 3, width: 640, height: 480, frameRate: 24);
            await CreateTestVideoAsync(source2Path, durationSeconds: 3, width: 640, height: 480, frameRate: 24);

            var probe = new FFprobeService();
            var source1 = await probe.ProbeAsync(source1Path);
            var source2 = await probe.ProbeAsync(source2Path);

            var preset = new OutputPreset { Format = OutputFormat.Mp4, UseDirectCopyWhenPossible = false, VideoCodec = VideoCodecChoice.H264 };
            var job1 = new ConversionJob { Source = source1, Operation = new ConversionOperation.Convert(preset) };
            var job2 = new ConversionJob { Source = source2, Operation = new ConversionOperation.Convert(preset) };

            using var queue = new JobQueue(new CommandBuilder(new EncoderDetector()), maxConcurrent: 1);

            // On ne sait pas laquelle des deux démarrera la première (les deux
            // se présentent en même temps à la file) : on vérifie seulement
            // qu'elles ne tournent jamais toutes les deux à la fois.
            DateTime? job1FirstRunningAt = null;
            DateTime? job1FinishedAt = null;
            DateTime? job2FirstRunningAt = null;
            DateTime? job2FinishedAt = null;

            var task1 = ConsumeAsync(queue, job1, state =>
            {
                if (state is ConversionState.Running)
                {
                    job1FirstRunningAt ??= DateTime.UtcNow;
                }
                else if (state is ConversionState.Completed or ConversionState.Failed or ConversionState.Cancelled)
                {
                    job1FinishedAt ??= DateTime.UtcNow;
                }
            });
            var task2 = ConsumeAsync(queue, job2, state =>
            {
                if (state is ConversionState.Running)
                {
                    job2FirstRunningAt ??= DateTime.UtcNow;
                }
                else if (state is ConversionState.Completed or ConversionState.Failed or ConversionState.Cancelled)
                {
                    job2FinishedAt ??= DateTime.UtcNow;
                }
            });

            await Task.WhenAll(task1, task2);

            Assert.NotNull(job1FirstRunningAt);
            Assert.NotNull(job1FinishedAt);
            Assert.NotNull(job2FirstRunningAt);
            Assert.NotNull(job2FinishedAt);

            var job1RanBeforeJob2 = job1FinishedAt <= job2FirstRunningAt;
            var job2RanBeforeJob1 = job2FinishedAt <= job1FirstRunningAt;
            Assert.True(
                job1RanBeforeJob2 || job2RanBeforeJob1,
                "Les deux conversions ont tourné en même temps alors que la limite était à 1.");
        }
        finally
        {
            File.Delete(source1Path);
            File.Delete(source2Path);
            TryDelete(Path.Combine(outputDirectory, $"{baseName1}.mp4"));
            TryDelete(Path.Combine(outputDirectory, $"{baseName2}.mp4"));
        }
    }

    [Fact]
    public async Task OneFailingJobDoesNotStopTheOthers()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var goodBaseName = $"fc-ok-{Guid.NewGuid():N}";
        var goodSourcePath = Path.Combine(Path.GetTempPath(), $"{goodBaseName}.mp4");
        var outputDirectory = OutputNamer.DefaultVideoOutputDirectory();

        try
        {
            await CreateTestVideoAsync(goodSourcePath, durationSeconds: 1, width: 320, height: 240, frameRate: 10);

            var probe = new FFprobeService();
            var goodSource = await probe.ProbeAsync(goodSourcePath);

            // Un fichier qui n'existe plus : FFmpeg échouera dessus, mais la
            // file doit quand même mener la bonne vidéo à terme.
            var missingSource = goodSource with { Path = Path.Combine(Path.GetTempPath(), $"fc-absent-{Guid.NewGuid():N}.mp4") };

            var preset = new OutputPreset { Format = OutputFormat.Mp4, UseDirectCopyWhenPossible = false, VideoCodec = VideoCodecChoice.H264 };
            var goodJob = new ConversionJob { Source = goodSource, Operation = new ConversionOperation.Convert(preset) };
            var badJob = new ConversionJob { Source = missingSource, Operation = new ConversionOperation.Convert(preset) };

            using var queue = new JobQueue(new CommandBuilder(new EncoderDetector()), maxConcurrent: 2);

            ConversionState? goodFinal = null;
            ConversionState? badFinal = null;

            var goodTask = ConsumeAsync(queue, goodJob, state => goodFinal = state);
            var badTask = ConsumeAsync(queue, badJob, state => badFinal = state);

            await Task.WhenAll(goodTask, badTask);

            Assert.IsType<ConversionState.Completed>(goodFinal);
            Assert.IsType<ConversionState.Failed>(badFinal);
        }
        finally
        {
            File.Delete(goodSourcePath);
            TryDelete(Path.Combine(outputDirectory, $"{goodBaseName}.mp4"));
        }
    }

    private static async Task ConsumeAsync(JobQueue queue, ConversionJob job, Action<ConversionState> onState)
    {
        await foreach (var state in queue.RunAsync(job))
        {
            onState(state);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Pas grave pour un fichier de test.
        }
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

        foreach (var arg in new[]
                 {
                     "-y", "-v", "error",
                     "-f", "lavfi", "-i", $"testsrc=duration={durationSeconds}:size={width}x{height}:rate={frameRate}",
                     "-c:v", "libopenh264", "-pix_fmt", "yuv420p",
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
