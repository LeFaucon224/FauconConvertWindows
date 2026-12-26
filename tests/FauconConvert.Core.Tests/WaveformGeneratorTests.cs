using FauconConvert.Core.Engine;
using Xunit;

namespace FauconConvert.Core.Tests;

public class WaveformGeneratorTests
{
    [Fact]
    public void SilenceProducesZeroPeaks()
    {
        var silence = new byte[2000]; // tout à zéro : du silence en PCM 16 bits
        var peaks = WaveformGenerator.Peaks(silence, sampleCount: 10);

        Assert.Equal(10, peaks.Length);
        Assert.All(peaks, p => Assert.Equal(0f, p));
    }

    [Fact]
    public void FullScaleSampleProducesAPeakOfOne()
    {
        var data = new byte[4];
        BitConverter.GetBytes(short.MinValue).CopyTo(data, 0); // le cas qui peut déborder si mal géré
        var peaks = WaveformGenerator.Peaks(data, sampleCount: 1);

        Assert.Single(peaks);
        Assert.Equal(1f, peaks[0], 3);
    }

    [Fact]
    public void EmptyDataProducesNoPeaks()
    {
        var peaks = WaveformGenerator.Peaks([], sampleCount: 10);
        Assert.Empty(peaks);
    }
}
