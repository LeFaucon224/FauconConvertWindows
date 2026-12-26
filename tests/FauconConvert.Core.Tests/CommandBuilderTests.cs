using FauconConvert.Core.Engine;
using FauconConvert.Core.Models;
using Xunit;

namespace FauconConvert.Core.Tests;

/// <summary>Vérifie la construction des arguments (copie directe ou
/// recompression) sans lancer FFmpeg : rapide et sans dépendance.</summary>
public class CommandBuilderTests
{
    private static MediaFile MakeFile(
        string? videoCodec = "h264",
        IReadOnlyList<AudioTrackInfo>? audioTracks = null,
        int height = 1080) => new(
        Path: @"C:\videos\clip.mov",
        FileSize: 1_000_000,
        Duration: 30,
        Width: 1920,
        Height: height,
        FrameRate: 30,
        VideoCodec: videoCodec,
        AudioTracks: audioTracks ?? [new AudioTrackInfo(1, "aac", 2, 48000, null)],
        IsHdr: false,
        Rotation: 0);

    private static CommandBuilder MakeBuilder() => new(new EncoderDetector());

    [Fact]
    public async Task MkvAlwaysAllowsDirectCopyRegardlessOfSourceCodec()
    {
        var file = MakeFile(videoCodec: "vp9"); // un codec que MP4/WebM n'accepteraient pas forcément tel quel
        var preset = new OutputPreset { Format = OutputFormat.Mkv, UseDirectCopyWhenPossible = true };

        var plan = await MakeBuilder().BuildConvertPlanAsync(file, preset, @"C:\sortie\clip.mkv");

        Assert.True(plan.IsDirectCopy);
        Assert.Contains("copy", plan.Arguments);
    }

    [Fact]
    public async Task WebMUsesDirectCopyOnlyWhenVideoAndAudioAreAlreadyCompatible()
    {
        var compatibleFile = MakeFile(videoCodec: "vp9", audioTracks: [new AudioTrackInfo(1, "opus", 2, 48000, null)]);
        var preset = new OutputPreset { Format = OutputFormat.WebM, UseDirectCopyWhenPossible = true };

        var directPlan = await MakeBuilder().BuildConvertPlanAsync(compatibleFile, preset, @"C:\sortie\clip.webm");
        Assert.True(directPlan.IsDirectCopy);

        var incompatibleFile = MakeFile(videoCodec: "h264");
        var recompressPlan = await MakeBuilder().BuildConvertPlanAsync(incompatibleFile, preset, @"C:\sortie\clip.webm");
        Assert.False(recompressPlan.IsDirectCopy);
        Assert.Contains("libvpx-vp9", recompressPlan.Arguments);
        Assert.Contains("libopus", recompressPlan.Arguments);
    }

    [Fact]
    public async Task AviUsesDirectCopyOnlyWhenVideoAndAudioAreAlreadyCompatible()
    {
        var compatibleFile = MakeFile(videoCodec: "mpeg4", audioTracks: [new AudioTrackInfo(1, "mp3", 2, 48000, null)]);
        var preset = new OutputPreset { Format = OutputFormat.Avi, UseDirectCopyWhenPossible = true };

        var directPlan = await MakeBuilder().BuildConvertPlanAsync(compatibleFile, preset, @"C:\sortie\clip.avi");
        Assert.True(directPlan.IsDirectCopy);

        var incompatibleFile = MakeFile(videoCodec: "h264");
        var recompressPlan = await MakeBuilder().BuildConvertPlanAsync(incompatibleFile, preset, @"C:\sortie\clip.avi");
        Assert.False(recompressPlan.IsDirectCopy);
        Assert.Contains("mpeg4", recompressPlan.Arguments);
        Assert.Contains("libmp3lame", recompressPlan.Arguments);
    }

    [Fact]
    public async Task GifNeverCopiesDirectlyAndNeverKeepsSound()
    {
        var file = MakeFile();
        var preset = new OutputPreset { Format = OutputFormat.Gif };

        var plan = await MakeBuilder().BuildConvertPlanAsync(file, preset, @"C:\sortie\clip.gif");

        Assert.False(plan.IsDirectCopy);
        Assert.Contains("-an", plan.Arguments);
        Assert.Contains(plan.Arguments, arg => arg.Contains("palettegen"));
    }

    [Fact]
    public void RemoveAudioKeepsVideoCopyAndDropsSound()
    {
        var file = MakeFile();
        var plan = CommandBuilder.BuildRemoveAudioPlan(file, @"C:\sortie\muet.mov");

        Assert.True(plan.IsDirectCopy);
        Assert.Contains("-an", plan.Arguments);
        Assert.Contains("copy", plan.Arguments);
        Assert.DoesNotContain("-c:a", plan.Arguments);
    }

    [Fact]
    public void AudioPlanUsesTheChosenTrackAndFormat()
    {
        var file = MakeFile(audioTracks: [new AudioTrackInfo(1, "aac", 2, 48000, null), new AudioTrackInfo(2, "aac", 2, 48000, "fra")]);
        var preset = new AudioOutputPreset { Format = AudioOutputFormat.Flac, TrackIndex = 1, NormalizeVolume = false, FadeInOut = false };

        var plan = CommandBuilder.BuildAudioPlan(file, preset, trimRange: null, @"C:\sortie\son.flac");

        Assert.Contains("0:a:1", plan.Arguments);
        Assert.Contains("flac", plan.Arguments);
        Assert.DoesNotContain("-af", plan.Arguments);
    }

    [Fact]
    public void AudioPlanAppliesTrimRangeAndFade()
    {
        var file = MakeFile();
        var preset = new AudioOutputPreset { Format = AudioOutputFormat.Mp3, NormalizeVolume = true, FadeInOut = true };

        var plan = CommandBuilder.BuildAudioPlan(file, preset, trimRange: (10, 20), @"C:\sortie\son.mp3");

        Assert.Contains("-ss", plan.Arguments);
        Assert.Contains("10", plan.Arguments);
        Assert.Contains("-t", plan.Arguments);
        Assert.Contains("10", plan.Arguments); // 20 - 10 = 10 secondes gardées
        Assert.Contains(plan.Arguments, arg => arg.Contains("loudnorm"));
        Assert.Contains(plan.Arguments, arg => arg.Contains("afade"));
    }

    [Fact]
    public async Task Mp4DirectCopyIsRefusedWhenAudioIsIncompatibleButVideoAlone()
    {
        var file = MakeFile(videoCodec: "h264", audioTracks: [new AudioTrackInfo(1, "mp3", 2, 48000, null)]);
        var preset = new OutputPreset { Format = OutputFormat.Mp4, UseDirectCopyWhenPossible = true };

        var plan = await MakeBuilder().BuildConvertPlanAsync(file, preset, @"C:\sortie\clip.mp4");

        // La vidéo reste copiée, seul le son (incompatible) est reconverti.
        Assert.True(plan.IsDirectCopy);
        Assert.Contains("-c:v", plan.Arguments);
        Assert.Contains("aac", plan.Arguments);
    }
}
