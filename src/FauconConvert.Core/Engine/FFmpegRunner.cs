using System.Diagnostics;
using System.Text;
using FauconConvert.Core.Engine.Win32;

namespace FauconConvert.Core.Engine;

public sealed class FFmpegNotFoundException() : Exception("FFmpeg n'est pas encore inclus dans cette version de test.");

public sealed class FFmpegCancelledException() : Exception("La conversion a été annulée.");

public sealed class FFmpegFailedException(string detail) : Exception(detail);

/// <summary>Lance FFmpeg dans un processus séparé (jamais de fenêtre noire,
/// jamais de ligne de commande assemblée à la main) et lit sa progression.
/// Le processus est rattaché à un Job Object Windows : si l'application se
/// ferme ou plante, FFmpeg s'arrête avec elle.</summary>
public sealed class FFmpegRunner(string? ffmpegPath = null) : IDisposable
{
    private readonly string _ffmpegPath = ffmpegPath ?? FFmpegLocator.FfmpegPath;
    private readonly JobObject _jobObject = new();
    private Process? _process;
    private bool _cancelRequested;

    public async Task RunAsync(
        IReadOnlyList<string> arguments,
        double totalDurationSeconds,
        Action<double> onProgress,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_ffmpegPath))
        {
            throw new FFmpegNotFoundException();
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = _ffmpegPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        startInfo.ArgumentList.Add("-progress");
        startInfo.ArgumentList.Add("pipe:1");
        startInfo.ArgumentList.Add("-nostats");
        foreach (var arg in arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process = process;

        var stderrLines = new List<string>();
        var stderrLock = new object();

        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            // Le fichier existe (vérifié plus haut) mais n'a pas pu être
            // lancé : le cas le plus courant est un antivirus ou le
            // SmartScreen de Windows qui bloque ffmpeg.exe, un exécutable
            // non signé, sans le supprimer.
            throw new FFmpegFailedException(
                "Windows ou l'antivirus a empêché FFmpeg de se lancer. Dans Windows Defender, " +
                "ouvrez « Protection contre les virus et menaces » › « Historique des protections » " +
                $"et autorisez ffmpeg.exe, puis réessayez.\n\nDétails techniques : {ex.Message}");
        }

        _jobObject.Assign(process.Handle);

        var stderrTask = Task.Run(async () =>
        {
            string? line;
            while ((line = await process.StandardError.ReadLineAsync()) is not null)
            {
                lock (stderrLock)
                {
                    stderrLines.Add(line);
                }
            }
        });

        var progressTask = ReadProgressAsync(process.StandardOutput, totalDurationSeconds, onProgress);

        using var registration = cancellationToken.Register(() => Cancel());

        await process.WaitForExitAsync(CancellationToken.None);
        await Task.WhenAll(stderrTask, progressTask);

        if (_cancelRequested)
        {
            throw new FFmpegCancelledException();
        }

        if (process.ExitCode != 0)
        {
            string detail;
            lock (stderrLock)
            {
                var relevant = stderrLines.Where(l => !string.IsNullOrWhiteSpace(l)).TakeLast(5);
                detail = string.Join('\n', relevant);
            }

            throw new FFmpegFailedException(string.IsNullOrWhiteSpace(detail) ? "Code de sortie " + process.ExitCode : detail);
        }
    }

    /// <summary>Arrête FFmpeg (et tout son arbre de processus) immédiatement.</summary>
    public void Cancel()
    {
        _cancelRequested = true;
        if (_process is { HasExited: false } process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Le processus est peut-être déjà en train de se terminer.
            }
        }
    }

    public void Pause()
    {
        if (_process is { HasExited: false } process)
        {
            ProcessSuspender.Suspend(process.Handle);
        }
    }

    public void Resume()
    {
        if (_process is { HasExited: false } process)
        {
            ProcessSuspender.Resume(process.Handle);
        }
    }

    private static async Task ReadProgressAsync(StreamReader reader, double totalDurationSeconds, Action<double> onProgress)
    {
        long? lastOutTimeUs = null;
        string? line;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            if (line.StartsWith("out_time_us=", StringComparison.Ordinal))
            {
                if (long.TryParse(line.AsSpan("out_time_us=".Length), out var microseconds))
                {
                    lastOutTimeUs = microseconds;
                }
            }
            else if (line.StartsWith("progress=", StringComparison.Ordinal))
            {
                if (lastOutTimeUs is { } microseconds && totalDurationSeconds > 0)
                {
                    var fraction = microseconds / 1_000_000.0 / totalDurationSeconds;
                    onProgress(Math.Clamp(fraction, 0, 1));
                }

                if (line == "progress=end")
                {
                    onProgress(1.0);
                }
            }
        }
    }

    public void Dispose()
    {
        _process?.Dispose();
        _jobObject.Dispose();
    }
}
