using Core.Configuration;
using Core.Domain;
using Core.Storage;

namespace Core.Tests;

public sealed class FileOrderStoreAndConfigTests
{
    [Fact]
    public void ResolveFullPath_RelativeDataPath_CombinesWithBaseDirAndCreatesDirectory()
    {
        var tempBase = Path.Combine(Path.GetTempPath(), $"crossapp-cfg-{Guid.NewGuid():N}");
        try
        {
            var storage = new StorageOptions { DataPath = "data", FileName = "orders.json" };
            var fullPath = storage.ResolveFullPath(tempBase);

            var expected = Path.GetFullPath(Path.Combine(tempBase, "data", "orders.json"));
            Assert.Equal(expected, fullPath);
            Assert.True(Directory.Exists(Path.GetDirectoryName(fullPath)));
        }
        finally
        {
            if (Directory.Exists(tempBase))
                Directory.Delete(tempBase, recursive: true);
        }
    }

    [Fact]
    public void FileOrderStore_RoundTrip_WritesReadableCyrillicAndCamelCaseLines_Atomically()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"crossapp-store-{Guid.NewGuid():N}");
        var filePath = Path.Combine(tempDir, "orders.json");

        try
        {
            var store = new FileOrderStore(filePath);
            var order = Order.Create("ORD-UA-1", "Термінове замовлення");
            order.AddLine("Клавіатура механічна", 3200m, 2);
            order.Confirm();

            store.Add(order);

            Assert.True(File.Exists(filePath));
            Assert.False(File.Exists(filePath + ".tmp"));

            var rawJson = File.ReadAllText(filePath);
            Assert.Contains("Клавіатура механічна", rawJson);
            Assert.DoesNotContain("\\u04", rawJson);
            Assert.Contains("\"productName\"", rawJson);
            Assert.Contains("\"quantity\"", rawJson);
            Assert.Contains("\"price\"", rawJson);

            var reloaded = new FileOrderStore(filePath).GetById("ORD-UA-1");
            Assert.NotNull(reloaded);
            Assert.Equal(OrderStatus.Confirmed, reloaded!.Status);
            Assert.Equal(6400m, reloaded.Total);
            Assert.Single(reloaded.Lines);
            Assert.Equal("Клавіатура механічна", reloaded.Lines[0].Name);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void FileOrderStore_WhenDirectoryDeleted_RecreatesDirectoryOnWrite()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"crossapp-del-{Guid.NewGuid():N}");
        var filePath = Path.Combine(tempDir, "nested", "orders.json");

        try
        {
            var store = new FileOrderStore(filePath);
            var o1 = Order.Create("ORD-1");
            o1.AddLine("Товар", 100m, 1);
            store.Add(o1);

            Directory.Delete(tempDir, recursive: true);
            Assert.False(Directory.Exists(tempDir));

            var o2 = Order.Create("ORD-2");
            o2.AddLine("Товар 2", 200m, 1);
            store.Add(o2);

            Assert.True(File.Exists(filePath));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void FileOrderStore_CorruptedJson_ThrowsDomainException()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"crossapp-bad-{Guid.NewGuid():N}");
        var filePath = Path.Combine(tempDir, "broken.json");

        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(filePath, "{ це невалідний json [");

            var store = new FileOrderStore(filePath);
            var ex = Assert.Throws<DomainException>(() => store.List());
            Assert.Contains("Пошкоджений JSON", ex.Message);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
