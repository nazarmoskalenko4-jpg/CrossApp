using Core.Abstractions;
using Core.Domain;
using Core.Events;

namespace Core.Services;

public sealed class OrderService(IOrderStore store, IEnumerable<INotificationSink>? sinks = null)
{
    private readonly IOrderStore _store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly IEnumerable<INotificationSink> _sinks = sinks ?? [];

    public event EventHandler<OrderChangedEventArgs>? Changed;

    private void OnChanged(Order order, OrderChangeKind kind)
    {
        Changed?.Invoke(this, new OrderChangedEventArgs(order.Id, kind, order.Lines.Count, order.Total));

        foreach (var sink in _sinks)
        {
            sink.Notify($"Замовлення {order.Id} | Дія: {kind} | Позицій: {order.Lines.Count} | Сума: {order.Total:F2}");
        }
    }

    public Order CreateOrder(string? note = null, string? customId = null)
    {
        string id = customId ?? Guid.NewGuid().ToString("N")[..8];
        var order = Order.Create(id, note);
        _store.Add(order);

        OnChanged(order, OrderChangeKind.OrderCreated);
        return order;
    }

    public void AddLine(string orderId, string name, decimal price, int quantity)
    {
        var order = _store.GetById(orderId)
            ?? throw new DomainException($"Немає запису з id={orderId}.");

        order.AddLine(name, price, quantity);
        _store.Update(order);

        OnChanged(order, OrderChangeKind.LineAdded);
    }

    public void Confirm(string orderId)
    {
        var order = _store.GetById(orderId)
            ?? throw new DomainException($"Немає запису з id={orderId}.");

        order.Confirm();
        _store.Update(order);

        OnChanged(order, OrderChangeKind.OrderConfirmed);
    }

    public bool Remove(string orderId)
    {
        var order = _store.GetById(orderId);
        if (order != null && _store.Remove(orderId))
        {
            OnChanged(order, OrderChangeKind.OrderRemoved);
            return true;
        }
        return false;
    }

    public IReadOnlyList<Order> All() => _store.List();

    public Order? Find(string id) => _store.GetById(id);

    public IReadOnlyList<Order> Search(Func<Order, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _store.List().Where(predicate).ToList();
    }

    // Крок 4 + Додаткове 3 (IProgress<int>)
    public async Task<int> ImportAsync(
        IOrderImporter importer,
        string path,
        CancellationToken ct = default,
        IProgress<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(importer);
        var items = await importer.LoadAsync(path, ct);
        var added = 0;

        for (var i = 0; i < items.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var item = items[i];

            if (_store.GetById(item.Id) is null)
            {
                _store.Add(item);
                OnChanged(item, OrderChangeKind.OrderCreated);
                added++;
            }

            if (items.Count > 0)
            {
                var percent = (int)((i + 1) * 100.0 / items.Count);
                progress?.Report(percent);
            }
        }

        return added;
    }

    // Додаткове завдання 1: потоковий імпорт через await foreach
    public async Task<int> ImportStreamAsync(
        IOrderImporter importer,
        string path,
        CancellationToken ct = default,
        IProgress<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(importer);
        var added = 0;
        var processed = 0;

        await foreach (var item in importer.StreamAsync(path, ct))
        {
            ct.ThrowIfCancellationRequested();
            processed++;

            if (_store.GetById(item.Id) is null)
            {
                _store.Add(item);
                OnChanged(item, OrderChangeKind.OrderCreated);
                added++;
            }

            progress?.Report(processed);
        }

        return added;
    }
}