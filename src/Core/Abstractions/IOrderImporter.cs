using Core.Domain;

namespace Core.Abstractions;

public interface IOrderImporter
{
    Task<IReadOnlyList<Order>> LoadAsync(string path, CancellationToken ct = default);

    // Додаткове завдання 1: потоковий імпорт
    IAsyncEnumerable<Order> StreamAsync(string path, CancellationToken ct = default);
}
