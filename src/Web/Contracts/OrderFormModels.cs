using System.ComponentModel.DataAnnotations;
using Contracts;

namespace Web.Contracts;

public sealed class OrderLineFormModel
{
    [Required(ErrorMessage = "Назва товару обов'язкова.")]
    [StringLength(200, ErrorMessage = "Назва товару не може перевищувати 200 символів.")]
    public string ProductName { get; set; } = "";

    [Range(0.01, 1_000_000, ErrorMessage = "Ціна має бути в межах від 0.01 до 1 000 000.")]
    public decimal Price { get; set; } = 100m;

    [Range(1, 10_000, ErrorMessage = "Кількість має бути в межах від 1 до 10 000.")]
    public int Quantity { get; set; } = 1;

    public decimal LineTotal => Price * Quantity;
}

public sealed class OrderFormModel
{
    public string? Id { get; set; }
    public string Status { get; set; } = "Draft";
    public DateTimeOffset? CreatedAt { get; set; }

    [Required(ErrorMessage = "Ім'я клієнта обов'язкове.")]
    [StringLength(150, ErrorMessage = "Ім'я клієнта не може перевищувати 150 символів.")]
    public string Customer { get; set; } = "";

    [StringLength(500, ErrorMessage = "Примітка не може перевищувати 500 символів.")]
    public string? Note { get; set; }

    public List<OrderLineFormModel> Lines { get; set; } = [new()];

    public decimal Total => Lines.Sum(l => l.LineTotal);

    public SaveOrderRequest ToRequest() => new(
        Customer: Customer,
        Lines: Lines
            .Select(l => new SaveOrderLineRequest(l.ProductName, l.Price, l.Quantity))
            .ToList(),
        Note: string.IsNullOrWhiteSpace(Note) ? null : Note,
        CreatedAt: CreatedAt);

    public static OrderFormModel FromDto(OrderResponseDto dto) => new()
    {
        Id = dto.Id,
        Status = dto.Status,
        CreatedAt = dto.CreatedAt,
        Customer = dto.Customer,
        Note = dto.Note,
        Lines = dto.Lines
            .Select(l => new OrderLineFormModel
            {
                ProductName = l.ProductName,
                Price = l.Price,
                Quantity = l.Quantity
            })
            .ToList()
    };
}

public sealed record ApiResult(
    bool Ok,
    string? Message = null,
    Dictionary<string, string[]>? Errors = null,
    bool IsNotFound = false,
    bool IsConflict = false);

public sealed record ApiResult<T>(
    bool Ok,
    T? Data = default,
    string? Message = null,
    Dictionary<string, string[]>? Errors = null,
    bool IsNotFound = false,
    bool IsConflict = false);

public sealed record ValidationProblemResponse(
    string? Title,
    string? Detail,
    Dictionary<string, string[]>? Errors);
