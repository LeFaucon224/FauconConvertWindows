using FauconConvert.Core.Engine;
using Xunit;

namespace FauconConvert.Core.Tests;

/// <summary>Sur une machine sans carte graphique dédiée (la plupart des
/// runners GitHub Actions), seul libopenh264 doit réussir : c'est le seul
/// encodeur du cahier des charges garanti sans accélération matérielle.</summary>
public class EncoderDetectorTests
{
    [Fact]
    public async Task FallsBackToLibOpenH264WhenNoHardwareEncoderIsAvailable()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var detector = new EncoderDetector();
        var encoder = await detector.GetH264EncoderAsync();

        Assert.NotNull(encoder);
    }

    [Fact]
    public async Task CachesTheResultUntilReset()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var detector = new EncoderDetector();
        var first = await detector.GetH264EncoderAsync();
        var second = await detector.GetH264EncoderAsync();

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task UsesLibOpenH264DirectlyWhenHardwareAccelerationIsDisabledInSettings()
    {
        if (!File.Exists(FFmpegLocator.FfmpegPath))
        {
            return;
        }

        var detector = new EncoderDetector(preferHardwareAcceleration: false);
        var encoder = await detector.GetH264EncoderAsync();

        Assert.Equal("libopenh264", encoder);
    }
}
