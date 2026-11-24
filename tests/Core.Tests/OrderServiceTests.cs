using Core;
using Core.Domain;
using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public sealed class OrderServiceTests
{
    [Fact]
    public void AddLine_WithNegativePrice_ThrowsArgumentOutOfRange_AndKeepsState()
    {
        // Arrange
        var store = new InMemoryOrderStore();
        var service = new OrderService(store);
        var order = service.CreateOrder("Тест", "ORD-1");
        service.AddLine(order.Id, "Миша", 1000m, 1);

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => service.AddLine(order.Id, "Брак", -50m, 1));
        Assert.Equal(1000m, store.GetById(order.Id)!.Total);
        Assert.Single(store.GetById(order.Id)!.Lines);
    }

    [Fact]
    public void AddLine_UpdatesOrderTotalCorrectly()
    {
        // Arrange
        var service = new OrderService(new InMemoryOrderStore());
        var order = service.CreateOrder("Сума", "ORD-SUM");

        // Act
        service.AddLine(order.Id, "Товар 1", 250m, 2);
        service.AddLine(order.Id, "Товар 2", 100m, 3);

        // Assert
        Assert.Equal(800m, service.Find(order.Id)!.Total);
    }

    [Fact]
    public void Confirm_AlreadyConfirmedOrder_ThrowsDomainException()
    {
        // Arrange
        var service = new OrderService(new InMemoryOrderStore());
        var order = service.CreateOrder("Підтвердження", "ORD-CONF");
        service.AddLine(order.Id, "Товар", 500m, 1);
        service.Confirm(order.Id);

        // Act & Assert
        var ex = Assert.Throws<DomainException>(() => service.Confirm(order.Id));
        Assert.Contains("вже підтверджено", ex.Message);
    }

    [Fact]
    public void CreateOrder_RaisesChangedExactlyOnce()
    {
        // Arrange
        var service = new OrderService(new InMemoryOrderStore());
        var events = new List<OrderChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        // Act
        service.CreateOrder("Подія", "ORD-EVT");

        // Assert
        Assert.Single(events);
        Assert.Equal(OrderChangeKind.OrderCreated, events[0].Kind);
        Assert.Equal("ORD-EVT", events[0].Id);
    }
}