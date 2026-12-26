using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using Xunit;

namespace FauconConvert.Core.Tests;

public class CompressionEstimatorTests
{
    private static MediaFile MakeFile(long fileSize = 100_000_000, double duration = 60) => new(
        Path: @"C:\videos\clip.mp4",
        FileSize: fileSize,
        Duration: duration,
        Width: 1920,
        Height: 1080,
        FrameRate: 30,
        VideoCodec: "h264",
        AudioTracks: [new AudioTrackInfo(1, "aac", 2, 48000, null)],
        IsHdr: false,
        Rotation: 0);

    [Fact]
    public void EstimatedSizeAppliesTheLevelsReductionPercent()
    {
        var file = MakeFile(fileSize: 100_000_000);
        var preset = new CompressionPreset { Level = CompressionLevel.Strong }; // 85 % de réduction

        var size = CompressionEstimator.EstimatedOutputSize(file, preset);

        Assert.Equal(15_000_000, size);
    }

    [Fact]
    public void EstimatedSizeUsesTheTargetMegabytesWhenSet()
    {
        var file = MakeFile();
        var preset = new CompressionPreset { Level = null, TargetMegabytes = 25 };

        var size = CompressionEstimator.EstimatedOutputSize(file, preset);

        Assert.Equal(25_000_000, size);
    }

    [Fact]
    public void TargetBitrateNeverGoesBelowTheFloor()
    {
        var file = MakeFile(fileSize: 1_000, duration: 600); // minuscule taille visée sur une longue durée
        var preset = new CompressionPreset { TargetMegabytes = 1 };

        var bitrate = CompressionEstimator.TargetVideoBitrateBitsPerSecond(file, preset);

        Assert.Equal(150_000.0, bitrate);
    }

    [Fact]
    public void TargetBitrateSubtractsTheAssumedAudioBitrateWhenSourceHasSound()
    {
        var withAudio = MakeFile();
        var withoutAudio = withAudio with { AudioTracks = [] };
        var preset = new CompressionPreset { TargetMegabytes = 50 };

        var bitrateWithAudio = CompressionEstimator.TargetVideoBitrateBitsPerSecond(withAudio, preset);
        var bitrateWithoutAudio = CompressionEstimator.TargetVideoBitrateBitsPerSecond(withoutAudio, preset);

        Assert.True(bitrateWithoutAudio > bitrateWithAudio);
    }
}
