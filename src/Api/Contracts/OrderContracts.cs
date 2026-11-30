using Core.Domain;

namespace Api.Contracts;

public sealed record OrderLineResponseDto(
    string ProductName,
    decimal Price,
    int Quantity);

public sealed record OrderResponseDto(
    string Id,
    string Customer,
    DateTimeOffset CreatedAt,
    string? Note,
    string Status,
    decimal Total,
    IReadOnlyList<OrderLineResponseDto> Lines);

public sealed record SaveOrderLineRequest(
    string ProductName,
    decimal Price,
    int Quantity);

public sealed record SaveOrderRequest(
    string Customer,
    IReadOnlyList<SaveOrderLineRequest> Lines,
    string? Note = null,
    DateTimeOffset? CreatedAt = null);

public sealed record OrderTotalResponse(
    string Id,
    decimal Total,
    int ItemsCount,
    string Currency);

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Total,
    int Page,
    int PageSize);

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