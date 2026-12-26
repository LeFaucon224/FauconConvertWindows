using FauconConvert.Core.Models;
using FauconConvert.Core.Storage;
using Xunit;

namespace FauconConvert.Core.Tests;

/// <summary>HistoryStore et SettingsStore lisent/écrivent le même fichier
/// JSON réel sous %LocalAppData%\FauconConvert (pas de redirection en test) :
/// ces tests s'exécutent donc dans cette classe, jamais en parallèle d'une
/// autre classe qui toucherait les mêmes fichiers.</summary>
[Collection("AppDataStorage")]
public class StorageTests
{
    [Fact]
    public void HistoryStore_AppendThenLoad_RoundTrips()
    {
        HistoryStore.Save([]);

        var entry = new HistoryEntry
        {
            Date = DateTimeOffset.Now,
            Kind = HistoryOperationKind.Convert,
            SourceName = "clip.mov",
            SourcePath = @"C:\videos\clip.mov",
            OperationLabel = "MOV vers MP4",
            SizeBefore = 1_000_000,
            SizeAfter = 900_000,
            Status = HistoryStatus.Completed,
            OutputPath = @"C:\videos\clip.mp4",
        };

        HistoryStore.Append(entry);
        var loaded = HistoryStore.Load();

        Assert.Single(loaded);
        Assert.Equal("clip.mov", loaded[0].SourceName);
        Assert.Equal(HistoryStatus.Completed, loaded[0].Status);
        Assert.Equal(900_000, loaded[0].SizeAfter);

        HistoryStore.Save([]);
    }

    [Fact]
    public void HistoryStore_Save_ClearsWithoutThrowing()
    {
        HistoryStore.Append(new HistoryEntry
        {
            Date = DateTimeOffset.Now,
            Kind = HistoryOperationKind.Compress,
            SourceName = "a.mp4",
            SourcePath = @"C:\a.mp4",
            OperationLabel = "Compression",
            SizeBefore = 100,
            Status = HistoryStatus.Completed,
        });

        HistoryStore.Save([]);

        Assert.Empty(HistoryStore.Load());
    }

    [Fact]
    public void SettingsStore_SaveThenLoad_RoundTrips()
    {
        var settings = new AppSettings
        {
            MaxConcurrentConversions = 3,
            DefaultFormat = OutputFormat.Mkv,
            UseHardwareAcceleration = false,
            OpenFolderAfterCompletion = true,
        };

        SettingsStore.Save(settings);
        var loaded = SettingsStore.Load();

        Assert.Equal(3, loaded.MaxConcurrentConversions);
        Assert.Equal(OutputFormat.Mkv, loaded.DefaultFormat);
        Assert.False(loaded.UseHardwareAcceleration);
        Assert.True(loaded.OpenFolderAfterCompletion);

        SettingsStore.Save(new AppSettings());
    }

    [Fact]
    public void FatLimitChecker_SmallFileNeverExceedsRegardlessOfDrive()
    {
        Assert.False(FatLimitChecker.ExceedsFatLimit(Path.GetTempPath(), 10_000_000));
    }

    [Fact]
    public void OutputNamer_VideoOutputDirectory_UsesOverrideWhenProvided()
    {
        var overrideDir = Path.Combine(Path.GetTempPath(), $"fc-override-{Guid.NewGuid():N}");
        try
        {
            var result = OutputNamer.VideoOutputDirectory(overrideDir);

            Assert.Equal(overrideDir, result);
            Assert.True(Directory.Exists(overrideDir));
        }
        finally
        {
            Directory.Delete(overrideDir, recursive: true);
        }
    }

    [Fact]
    public void OutputNamer_VideoOutputDirectory_FallsBackToDefaultWhenNull()
    {
        var result = OutputNamer.VideoOutputDirectory(null);

        Assert.Equal(OutputNamer.DefaultVideoOutputDirectory(), result);
    }
}
