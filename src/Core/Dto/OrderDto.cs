using System.Text.Json.Serialization;
using Core.Domain;

namespace Core.Dto;

public sealed record OrderLineDto
{
    private string _productName = string.Empty;

    [JsonPropertyName("productName")]
    public string ProductName
    {
        get => _productName;
        init => _productName = value;
    }

    [JsonPropertyName("quantity")]
    public int Quantity { get; init; }

    [JsonPropertyName("price")]
    public decimal Price { get; init; }

    [JsonIgnore]
    public string Name => _productName;

    // Підтримка зворотньої сумісності при читанні старих файлів із полем "name"
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyName
    {
        get => null;
        init
        {
            if (string.IsNullOrWhiteSpace(_productName) && !string.IsNullOrWhiteSpace(value))
                _productName = value;
        }
    }

    public OrderLineDto() { }

    public OrderLineDto(string name, decimal price, int quantity)
    {
        _productName = name;
        Price = price;
        Quantity = quantity;
    }
}


public record OrderDto(
    string Id,
    string Name,
    decimal Price,
    string? Note = null,
    OrderStatus Status = OrderStatus.Draft,
    IReadOnlyList<OrderLineDto>? Lines = null,
    string? Customer = null,
    DateTimeOffset? CreatedAt = null
);

