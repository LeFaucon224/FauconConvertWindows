using System.Diagnostics;

namespace FauconConvert.Core.Engine;

/// <summary>Dessine la forme d'onde : FFmpeg décode la piste choisie en PCM,
/// puis un petit calcul (pur, testable séparément) en tire des pics
/// d'amplitude normalisés entre 0 et 1.</summary>
public static class WaveformGenerator
{
    public static async Task<float[]> GeneratePeaksAsync(
        string path, int trackIndex, int sampleCount, CancellationToken cancellationToken = default)
    {
        var ffmpegPath = FFmpegLocator.FfmpegPath;
        if (!File.Exists(ffmpegPath))
        {
            return [];
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var arg in new[]
                 {
                     "-y", "-v", "error",
                     "-i", path,
                     "-map", $"0:a:{trackIndex}",
                     "-ac", "1", "-ar", "8000", "-f", "s16le",
                     "pipe:1",
                 })
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        using var memoryStream = new MemoryStream();
        var copyTask = process.StandardOutput.BaseStream.CopyToAsync(memoryStream, cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        await copyTask;
        await stderrTask;

        if (process.ExitCode != 0)
        {
            return [];
        }

        return Peaks(memoryStream.ToArray(), sampleCount);
    }

    /// <summary>Pur et testable : du PCM 16 bits mono vers des pics d'amplitude.</summary>
    public static float[] Peaks(byte[] pcm16Data, int sampleCount)
    {
        var totalSamples = pcm16Data.Length / 2;
        if (totalSamples == 0 || sampleCount <= 0)
        {
            return [];
        }

        const float fullScale = 32768f;
        var peaks = new float[sampleCount];
        var samplesPerBucket = Math.Max(1, totalSamples / sampleCount);

        for (var bucket = 0; bucket < sampleCount; bucket++)
        {
            var start = bucket * samplesPerBucket;
            var end = Math.Min(start + samplesPerBucket, totalSamples);
            var maxAmplitude = 0;

            for (var i = start; i < end; i++)
            {
                var sampleValue = BitConverter.ToInt16(pcm16Data, i * 2);
                var amplitude = Math.Abs((int)sampleValue);
                if (amplitude > maxAmplitude)
                {
                    maxAmplitude = amplitude;
                }
            }

            peaks[bucket] = maxAmplitude / fullScale;
        }

        return peaks;
    }
}
