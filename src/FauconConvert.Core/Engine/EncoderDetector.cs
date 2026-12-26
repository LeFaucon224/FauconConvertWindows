using System.Diagnostics;
using System.Text;

namespace FauconConvert.Core.Engine;

/// <summary>Essaie chaque encodeur vidéo matériel dans l'ordre du cahier des
/// charges (NVIDIA, Intel, AMD, Media Foundation, puis le logiciel) et garde
/// le premier qui réussit un essai très court. Le résultat est mis en cache ;
/// appeler <see cref="Reset"/> si la carte graphique a changé.</summary>
public sealed class EncoderDetector(string? ffmpegPath = null, bool preferHardwareAcceleration = true)
{
    private static readonly string[] H264Candidates = ["h264_nvenc", "h264_qsv", "h264_amf", "h264_mf", "libopenh264"];
    private static readonly string[] H265Candidates = ["hevc_nvenc", "hevc_qsv", "hevc_amf", "hevc_mf"];

    private readonly string _ffmpegPath = ffmpegPath ?? FFmpegLocator.FfmpegPath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private bool _detected;
    private string? _h264Encoder;
    private string? _h265Encoder;

    /// <summary>L'encodeur H.264 à utiliser. libopenh264 fonctionne toujours
    /// sans accélération, donc ceci ne devrait être nul que si FFmpeg lui-même
    /// est introuvable.</summary>
    public async Task<string?> GetH264EncoderAsync(CancellationToken cancellationToken = default)
    {
        await DetectIfNeededAsync(cancellationToken);
        return _h264Encoder;
    }

    /// <summary>L'encodeur H.265 à utiliser, ou nul si aucun ne fonctionne sur
    /// cet ordinateur (l'option doit alors être grisée dans les réglages).</summary>
    public async Task<string?> GetH265EncoderAsync(CancellationToken cancellationToken = default)
    {
        await DetectIfNeededAsync(cancellationToken);
        return _h265Encoder;
    }

    /// <summary>À appeler si la carte graphique a changé : relance l'essai au
    /// prochain appel.</summary>
    public void Reset()
    {
        _detected = false;
        _h264Encoder = null;
        _h265Encoder = null;
    }

    private async Task DetectIfNeededAsync(CancellationToken cancellationToken)
    {
        if (_detected)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_detected)
            {
                return;
            }

            if (preferHardwareAcceleration)
            {
                foreach (var candidate in H264Candidates)
                {
                    if (await CanEncodeAsync(candidate, cancellationToken))
                    {
                        _h264Encoder = candidate;
                        break;
                    }
                }
            }
            else
            {
                // Réglages : « Utiliser la carte graphique » désactivé. H.264 a
                // un repli logiciel (libopenh264) ; le prendre directement
                // évite même d'essayer le matériel.
                _h264Encoder = "libopenh264";
            }

            // H.265 n'a pas de repli logiciel : même réglage désactivé, il
            // faut quand même essayer le matériel, sinon aucun encodeur H.265
            // n'est disponible du tout.
            foreach (var candidate in H265Candidates)
            {
                if (await CanEncodeAsync(candidate, cancellationToken))
                {
                    _h265Encoder = candidate;
                    break;
                }
            }

            _detected = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> CanEncodeAsync(string encoder, CancellationToken cancellationToken)
    {
        if (!File.Exists(_ffmpegPath))
        {
            return false;
        }

        var tempOutput = Path.Combine(Path.GetTempPath(), $"fc-encodeur-essai-{Guid.NewGuid():N}.mp4");
        try
        {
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

            foreach (var arg in new[]
                     {
                         "-y", "-v", "error",
                         "-f", "lavfi", "-i", "testsrc=duration=1:size=320x240:rate=5",
                         "-c:v", encoder,
                     })
            {
                startInfo.ArgumentList.Add(arg);
            }

            if (encoder == "libopenh264")
            {
                startInfo.ArgumentList.Add("-pix_fmt");
                startInfo.ArgumentList.Add("yuv420p");
            }

            startInfo.ArgumentList.Add(tempOutput);

            using var process = new Process { StartInfo = startInfo };
            process.Start();

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryKill(process);
                return false;
            }

            await stdoutTask;
            await stderrTask;

            return process.ExitCode == 0 && File.Exists(tempOutput) && new FileInfo(tempOutput).Length > 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (File.Exists(tempOutput))
            {
                try
                {
                    File.Delete(tempOutput);
                }
                catch
                {
                    // Un fichier temporaire non supprimé n'est pas grave.
                }
            }
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch
        {
            // Le processus est peut-être déjà terminé.
        }
    }
}
