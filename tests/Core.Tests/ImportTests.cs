using System.Runtime.CompilerServices;
using Core.Abstractions;
using Core.Domain;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public sealed class ImportTests
{
    [Fact]
    public async Task ImportAsync_WhenAlreadyCancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var service = new OrderService(new InMemoryOrderStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(new JsonOrderImporter(), "any.json", ct: cts.Token));
    }

    [Fact]
    public async Task ImportAsync_WithInvalidRecordInTempFile_ThrowsDomainException()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"bad_orders_{Guid.NewGuid():N}.json");
        // Некоректний запис: від'ємна ціна
        await File.WriteAllTextAsync(tempFile, """
        [
          { "Id": "ORD-OK", "Name": "Товар", "Price": 100 },
          { "Id": "ORD-BAD", "Name": "Брак", "Price": -10 }
        ]
        """);

        try
        {
            var service = new OrderService(new InMemoryOrderStore());
            var ex = await Assert.ThrowsAsync<DomainException>(
                () => service.ImportAsync(new JsonOrderImporter(), tempFile));

            Assert.Contains("Запис 2", ex.Message);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    // Додаткове завдання 1: потоковий імпорт + ідемпотентність
    [Fact]
    public async Task ImportStreamAsync_LoadsValidOrders_AndIsIdempotent()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"stream_orders_{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(tempFile, """
        [
          { "Id": "S-1", "Name": "Товар 1", "Price": 100 },
          { "Id": "S-2", "Name": "Товар 2", "Price": 200 }
        ]
        """);

        try
        {
            var service = new OrderService(new InMemoryOrderStore());
            var importer = new JsonOrderImporter();

            var firstRun = await service.ImportStreamAsync(importer, tempFile);
            var secondRun = await service.ImportStreamAsync(importer, tempFile);

            Assert.Equal(2, firstRun);
            Assert.Equal(0, secondRun); // ідемпотентність
            Assert.Equal(2, service.All().Count);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    // Додаткове завдання 2: зв'язані токени — доводимо, що спрацював саме таймаут
    [Fact]
    public async Task ImportAsync_LinkedTokens_TimeoutTriggersCancellation()
    {
        using var userCts = new CancellationTokenSource();
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(userCts.Token, timeoutCts.Token);

        var service = new OrderService(new InMemoryOrderStore());
        var slowImporter = new SlowFakeImporter(delayMs: 500);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(slowImporter, "fake.json", ct: linkedCts.Token));

        Assert.True(timeoutCts.IsCancellationRequested);
        Assert.False(userCts.IsCancellationRequested);
    }

    // Додаткове завдання 3: IProgress<int>
    [Fact]
    public async Task ImportAsync_ReportsProgressPercentages()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"progress_orders_{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(tempFile, """
        [
          { "Id": "P-1", "Name": "Товар 1", "Price": 100 },
          { "Id": "P-2", "Name": "Товар 2", "Price": 200 }
        ]
        """);

        try
        {
            var reported = new List<int>();
            var progress = new SyncProgress<int>(v => reported.Add(v));
            var service = new OrderService(new InMemoryOrderStore());

            await service.ImportAsync(new JsonOrderImporter(), tempFile, progress: progress);

            Assert.Equal([50, 100], reported);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    private sealed class SlowFakeImporter(int delayMs) : IOrderImporter
    {
        public async Task<IReadOnlyList<Order>> LoadAsync(string path, CancellationToken ct = default)
        {
            await Task.Delay(delayMs, ct);
            return [];
        }

        public async IAsyncEnumerable<Order> StreamAsync(string path, [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.Delay(delayMs, ct);
            yield break;
        }
    }

    // Синхронна реалізація IProgress<T> для детермінованого тестування без race condition
    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
