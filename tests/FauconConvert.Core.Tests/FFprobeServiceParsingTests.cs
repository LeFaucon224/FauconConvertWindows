using FauconConvert.Core.Engine;
using Xunit;

namespace FauconConvert.Core.Tests;

public class FFprobeServiceParsingTests
{
    private const string SampleJson = """
    {
      "streams": [
        {
          "index": 0,
          "codec_name": "h264",
          "codec_type": "video",
          "width": 1920,
          "height": 1080,
          "r_frame_rate": "30/1",
          "tags": { "rotate": "90" }
        },
        {
          "index": 1,
          "codec_name": "aac",
          "codec_type": "audio",
          "channels": 2,
          "sample_rate": "48000",
          "tags": { "language": "eng" }
        }
      ],
      "format": {
        "duration": "12.345000",
        "size": "1048576"
      }
    }
    """;

    [Fact]
    public void ParsesVideoAndAudioInformation()
    {
        var file = FFprobeService.Parse(@"C:\videos\clip.mov", SampleJson);

        Assert.Equal(1920, file.Width);
        Assert.Equal(1080, file.Height);
        Assert.Equal("h264", file.VideoCodec);
        Assert.Equal(90, file.Rotation);
        Assert.Equal(30, file.FrameRate, 1);
        Assert.Equal(12.345, file.Duration, 3);
        Assert.Equal(1048576, file.FileSize);
        Assert.True(file.HasAudio);
        Assert.Equal("aac", file.AudioTracks[0].Codec);
        Assert.Equal(2, file.AudioTracks[0].Channels);
        Assert.Equal(48000, file.AudioTracks[0].SampleRate);
        Assert.Equal("eng", file.AudioTracks[0].Language);
    }

    [Fact]
    public void ReportsNoAudioWhenThereIsNoAudioStream()
    {
        const string json = """
        {
          "streams": [
            { "codec_type": "video", "codec_name": "h264", "width": 640, "height": 480 }
          ],
          "format": { "duration": "2.0", "size": "2048" }
        }
        """;

        var file = FFprobeService.Parse(@"C:\videos\muet.mp4", json);

        Assert.False(file.HasAudio);
        Assert.Empty(file.AudioTracks);
    }

    [Fact]
    public void ReadsRotationFromSideDataWhenNoTagIsPresent()
    {
        const string json = """
        {
          "streams": [
            {
              "codec_type": "video", "codec_name": "hevc", "width": 1080, "height": 1920,
              "side_data_list": [ { "side_data_type": "Display Matrix", "rotation": -90 } ]
            }
          ],
          "format": { "duration": "5.0", "size": "4096" }
        }
        """;

        var file = FFprobeService.Parse(@"C:\videos\vertical.mov", json);

        Assert.Equal(-90, file.Rotation);
    }

    [Fact]
    public void RecognizesHdrColorTransfer()
    {
        const string json = """
        {
          "streams": [
            { "codec_type": "video", "codec_name": "hevc", "width": 3840, "height": 2160, "color_transfer": "smpte2084" }
          ],
          "format": { "duration": "5.0", "size": "4096" }
        }
        """;

        var file = FFprobeService.Parse(@"C:\videos\hdr.mov", json);

        Assert.True(file.IsHdr);
    }
}
