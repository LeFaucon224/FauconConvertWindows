using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using FauconConvert.Core.Engine;
using FauconConvert.Core.Engine.Win32;
using FauconConvert.Core.Models;
using FauconConvert.Core.Storage;

namespace FauconConvert.Core.Queue;

/// <summary>Sépare l'interface de FFmpeg : l'interface ajoute des tâches ici
/// et observe leur état, le moteur (FFmpegRunner) s'exécute dans des
/// processus séparés. RG6 : 1 conversion en même temps par défaut, 2 si
/// l'ordinateur a au moins 8 cœurs ; réglable de 1 à 4. RG7 : l'échec d'une
/// vidéo n'arrête pas les autres, chaque tâche a son propre processus et son
/// propre résultat.</summary>
public sealed class JobQueue(
    CommandBuilder commandBuilder,
    int? maxConcurrent = null,
    string? videoOutputDirectory = null,
    string? audioOutputDirectory = null) : IDisposable
{
    private const int MaxAllowedConcurrency = 4;

    private readonly SemaphoreSlim _semaphore = new(
        Math.Clamp(maxConcurrent ?? DefaultConcurrency(), 1, MaxAllowedConcurrency),
        MaxAllowedConcurrency);

    private readonly ConcurrentDictionary<Guid, FFmpegRunner> _runners = new();
    private readonly ConcurrentDictionary<Guid, ChannelWriter<ConversionState>> _writers = new();
    private readonly ConcurrentDictionary<Guid, double> _lastProgress = new();
    private int _activeJobCount;

    /// <summary>RG6 : 1 par défaut, 2 si l'ordinateur a au moins 8 cœurs.</summary>
    public static int DefaultConcurrency() => Environment.ProcessorCount >= 8 ? 2 : 1;

    public async IAsyncEnumerable<ConversionState> RunAsync(
        ConversionJob job,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        yield return new ConversionState.Waiting();

        await _semaphore.WaitAsync(cancellationToken);
        if (Interlocked.Increment(ref _activeJobCount) == 1)
        {
            PowerManagement.PreventSleep();
        }

        try
        {
            var channel = Channel.CreateUnbounded<ConversionState>(new UnboundedChannelOptions { SingleReader = true });
            _writers[job.Id] = channel.Writer;

            var runner = new FFmpegRunner();
            _runners[job.Id] = runner;

            var executionTask = ExecuteAsync(job, runner, channel.Writer, cancellationToken);

            await foreach (var state in channel.Reader.ReadAllAsync(CancellationToken.None))
            {
                yield return state;
            }

            await executionTask;
            runner.Dispose();
        }
        finally
        {
            _runners.TryRemove(job.Id, out _);
            _writers.TryRemove(job.Id, out _);
            _lastProgress.TryRemove(job.Id, out _);
            _semaphore.Release();

            // RG8 : laisser l'ordinateur se mettre en veille de nouveau une
            // fois la dernière conversion en cours terminée.
            if (Interlocked.Decrement(ref _activeJobCount) == 0)
            {
                PowerManagement.AllowSleep();
            }
        }
    }

    public void Cancel(Guid jobId)
    {
        if (_runners.TryGetValue(jobId, out var runner))
        {
            runner.Cancel();
        }
    }

    public void Pause(Guid jobId)
    {
        if (!_runners.TryGetValue(jobId, out var runner))
        {
            return;
        }

        runner.Pause();
        if (_writers.TryGetValue(jobId, out var writer))
        {
            writer.TryWrite(new ConversionState.Paused(_lastProgress.GetValueOrDefault(jobId)));
        }
    }

    public void Resume(Guid jobId)
    {
        if (!_runners.TryGetValue(jobId, out var runner))
        {
            return;
        }

        runner.Resume();
        if (_writers.TryGetValue(jobId, out var writer))
        {
            writer.TryWrite(new ConversionState.Running(_lastProgress.GetValueOrDefault(jobId)));
        }
    }

    private async Task ExecuteAsync(
        ConversionJob job,
        FFmpegRunner runner,
        ChannelWriter<ConversionState> writer,
        CancellationToken cancellationToken)
    {
        var outputDirectory = job.Operation is ConversionOperation.ExtractAudio
            ? OutputNamer.AudioOutputDirectory(audioOutputDirectory)
            : OutputNamer.VideoOutputDirectory(videoOutputDirectory);
        var finalPath = OutputNamer.AvailablePath(
            job.Operation.BaseName(job.Source), job.Operation.FileExtension(job.Source), outputDirectory);
        var tempPath = OutputNamer.TemporaryPath(finalPath);

        if (!HasEnoughDiskSpace(job.Source.FileSize, outputDirectory))
        {
            writer.TryWrite(new ConversionState.Failed(
                "Il manque de la place sur le disque. Libérez de la place ou changez de dossier."));
            writer.Complete();
            return;
        }

        var estimatedOutputSize = job.Operation switch
        {
            ConversionOperation.Compress compress => CompressionEstimator.EstimatedOutputSize(job.Source, compress.Preset),
            ConversionOperation.Trim trim => (long)(job.Source.FileSize *
                (trim.Preset.Range.End - trim.Preset.Range.Start) / Math.Max(job.Source.Duration, 1)),
            _ => job.Source.FileSize,
        };

        if (FatLimitChecker.ExceedsFatLimit(outputDirectory, estimatedOutputSize))
        {
            writer.TryWrite(new ConversionState.Failed(
                "Ce fichier dépassera 4 Go : le disque est en FAT32, qui ne l'accepte pas. " +
                "Choisissez un disque en NTFS ou exFAT, ou réduisez la taille visée."));
            writer.Complete();
            return;
        }

        try
        {
            var plan = job.Operation switch
            {
                ConversionOperation.Convert convert =>
                    await commandBuilder.BuildConvertPlanAsync(job.Source, convert.Preset, tempPath, cancellationToken),
                ConversionOperation.ExtractAudio extract =>
                    CommandBuilder.BuildAudioPlan(job.Source, extract.Preset, extract.TrimRange, tempPath),
                ConversionOperation.RemoveAudio =>
                    CommandBuilder.BuildRemoveAudioPlan(job.Source, tempPath),
                ConversionOperation.Compress compress =>
                    await commandBuilder.BuildCompressPlanAsync(job.Source, compress.Preset, tempPath, cancellationToken),
                ConversionOperation.Trim trim =>
                    await commandBuilder.BuildTrimPlanAsync(job.Source, trim.Preset, tempPath, cancellationToken),
                _ => throw new InvalidOperationException("Opération inconnue."),
            };
            writer.TryWrite(new ConversionState.Running(0));

            var expectedDuration = job.Operation switch
            {
                ConversionOperation.ExtractAudio { TrimRange: { } audioTrimRange } => audioTrimRange.End - audioTrimRange.Start,
                ConversionOperation.Trim trim => trim.Preset.Range.End - trim.Preset.Range.Start,
                _ => job.Source.Duration,
            };

            await runner.RunAsync(
                plan.Arguments,
                expectedDuration,
                progress =>
                {
                    _lastProgress[job.Id] = progress;
                    writer.TryWrite(new ConversionState.Running(progress));
                },
                cancellationToken);

            File.Move(tempPath, finalPath, overwrite: false);
            writer.TryWrite(new ConversionState.Completed(finalPath));
        }
        catch (FFmpegCancelledException)
        {
            TryDelete(tempPath);
            writer.TryWrite(new ConversionState.Cancelled());
        }
        catch (FFmpegNotFoundException ex)
        {
            TryDelete(tempPath);
            writer.TryWrite(new ConversionState.Failed(ex.Message));
        }
        catch (Exception ex)
        {
            TryDelete(tempPath);
            var detail = ex is FFmpegFailedException failed ? failed.Message : ex.Message;
            writer.TryWrite(new ConversionState.Failed(
                $"La conversion a échoué. Réessayez avec un autre codec.\n\nDétails : {detail}"));
        }
        finally
        {
            writer.Complete();
        }
    }

    private static bool HasEnoughDiskSpace(long sourceFileSize, string outputDirectory)
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(outputDirectory) ?? outputDirectory);
            return drive.AvailableFreeSpace > sourceFileSize;
        }
        catch
        {
            return true;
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
            // Pas grave si le fichier temporaire ne peut pas être supprimé tout de suite.
        }
    }

    public void Dispose() => _semaphore.Dispose();
}
