using Contracts;
using Core.Domain;

namespace Api.Contracts;

public static class OrderMappings
{
    public static OrderResponseDto ToApiDto(this Order order) => new(
        Id: order.Id,
        Customer: order.Customer,
        CreatedAt: order.CreatedAt,
        Note: order.Note,
        Status: order.Status.ToString(),
        Total: order.Total,
        Lines: order.Lines
            .Select(l => new OrderLineResponseDto(l.Name, l.Price, l.Quantity))
            .ToList()
    );
}
