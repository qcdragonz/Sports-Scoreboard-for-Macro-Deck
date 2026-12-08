using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyMetadataStoreTests
{
    [Fact]
    public async Task WithoutADataDirectory_LoadIsEmptyAndSaveIsANoOp()
    {
        using var store = new HockeyMetadataStore(null);

        Assert.Null(store.FilePath);
        Assert.Same(HockeyMetadata.Empty, store.Load());

        await store.SaveAsync(
            new HockeyMetadata { ConfigurationFingerprint = "favorite:TOR" },
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SaveAndLoad_RoundTripsOnlyThePersistedFields()
    {
        var directory = CreateDirectory();
        try
        {
            using var store = new HockeyMetadataStore(directory);
            var expected = new HockeyMetadata
            {
                ConfigurationFingerprint = "favorite:TOR",
                FeaturedGameId = 2026020471,
                FirstSeenFinalUtc = new DateTimeOffset(2026, 12, 5, 22, 0, 0, TimeSpan.Zero),
                LastSuccessfulRefreshUtc = new DateTimeOffset(2026, 12, 5, 22, 1, 0, TimeSpan.Zero),
            };

            await store.SaveAsync(expected, TestContext.Current.CancellationToken);
            var actual = store.Load();

            Assert.Equal(expected.ConfigurationFingerprint, actual.ConfigurationFingerprint);
            Assert.Equal(expected.FeaturedGameId, actual.FeaturedGameId);
            Assert.Equal(expected.FirstSeenFinalUtc, actual.FirstSeenFinalUtc);
            Assert.Equal(expected.LastSuccessfulRefreshUtc, actual.LastSuccessfulRefreshUtc);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void MissingFile_LoadsAsEmpty()
    {
        var directory = CreateDirectory();
        try
        {
            using var store = new HockeyMetadataStore(directory);

            Assert.Same(HockeyMetadata.Empty, store.Load());
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void CorruptFile_LoadsAsEmptyInsteadOfThrowing()
    {
        var directory = CreateDirectory();
        try
        {
            using var store = new HockeyMetadataStore(directory);
            File.WriteAllText(store.FilePath!, "{ this is not json");

            Assert.Same(HockeyMetadata.Empty, store.Load());
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task Save_ReplacesTheFileAndLeavesNoTemporaryFiles()
    {
        var directory = CreateDirectory();
        try
        {
            using var store = new HockeyMetadataStore(directory);
            await store.SaveAsync(
                new HockeyMetadata { ConfigurationFingerprint = "favorite:TOR" },
                TestContext.Current.CancellationToken);
            await store.SaveAsync(
                new HockeyMetadata { ConfigurationFingerprint = "favorite:FLA" },
                TestContext.Current.CancellationToken);

            Assert.Equal("favorite:FLA", store.Load().ConfigurationFingerprint);
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
            Assert.Single(Directory.GetFiles(directory, "hockey-metadata.json"));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ConcurrentSaves_LeaveOneValidDocument()
    {
        var directory = CreateDirectory();
        try
        {
            using var store = new HockeyMetadataStore(directory);
            var writes = Enumerable.Range(0, 20)
                .Select(index => store.SaveAsync(
                    new HockeyMetadata
                    {
                        ConfigurationFingerprint = $"favorite:T{index}",
                        FeaturedGameId = 2026020470 + index,
                    },
                    TestContext.Current.CancellationToken))
                .ToList();

            await Task.WhenAll(writes).WaitAsync(TestContext.Current.CancellationToken);

            var metadata = store.Load();
            Assert.NotNull(metadata.ConfigurationFingerprint);
            Assert.NotNull(metadata.FeaturedGameId);
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static string CreateDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "opencode",
            "hockey-metadata-tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup.
        }
    }
}
