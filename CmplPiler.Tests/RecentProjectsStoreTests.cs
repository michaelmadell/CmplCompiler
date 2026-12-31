using CmplPiler.Core;
using Xunit;

namespace CmplPiler.Tests;

public class RecentProjectsStoreTests
{
    [Fact]
    public void Record_DeduplicatesPromotesToFrontAndBoundsCount()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-recent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string storeFile = Path.Combine(tempDir, "recent.json");
            var store = new RecentProjectsStore(storeFile, maxEntries: 3);

            Assert.Empty(store.Load());

            string p1 = Path.Combine(tempDir, "one.cmpl");
            string p2 = Path.Combine(tempDir, "two.cmpl");
            string p3 = Path.Combine(tempDir, "three.cmpl");
            string p4 = Path.Combine(tempDir, "four.cmpl");

            store.Record(p1);
            store.Record(p2);
            store.Record(p3);
            Assert.Equal([p3, p2, p1], store.Load());

            // Recording an existing path promotes it to the top without duplicating.
            store.Record(p1);
            Assert.Equal([p1, p3, p2], store.Load());

            // Recording beyond maxEntries evicts the oldest entry.
            store.Record(p4);
            Assert.Equal([p4, p1, p3], store.Load());

            store.Clear();
            Assert.Empty(store.Load());
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Load_HandlesCorruptJsonGracefully()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cmpl-recent-bad-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string storeFile = Path.Combine(tempDir, "recent.json");
            File.WriteAllText(storeFile, "{ not valid json");

            var store = new RecentProjectsStore(storeFile);
            Assert.Empty(store.Load());
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
