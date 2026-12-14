using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Contracts;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Api.Tests;

public sealed class OrdersApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;

    public OrdersApiFactory()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }
}

public sealed class OrdersApiTests
{
    private const string OrdersBaseUrl = "/api/v1/orders";

    private static HttpClient CreateClient() => new OrdersApiFactory().CreateClient();

    [Fact]
    public async Task Post_CreatesOrder_AndGetByLocation_Returns200WithCamelCase()
    {
        using var client = CreateClient();

        var request = new SaveOrderRequest(
            Customer: "Олена Коваленко",
            Lines:
            [
                new SaveOrderLineRequest("Клавіатура", 2500m, 1),
                new SaveOrderLineRequest("Кабель USB-C", 350m, 2)
            ],
            Note: "Тестове замовлення");

        var postResponse = await client.PostAsJsonAsync(OrdersBaseUrl, request);

        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        Assert.NotNull(postResponse.Headers.Location);
        Assert.StartsWith($"{OrdersBaseUrl}/", postResponse.Headers.Location.ToString(), StringComparison.Ordinal);

        var rawJson = await postResponse.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(rawJson))
        {
            Assert.True(doc.RootElement.TryGetProperty("id", out _));
            Assert.True(doc.RootElement.TryGetProperty("customer", out _));
            Assert.True(doc.RootElement.TryGetProperty("createdAt", out _));
            Assert.True(doc.RootElement.TryGetProperty("total", out _));
        }

        var created = await postResponse.Content.ReadFromJsonAsync<OrderResponseDto>();
        Assert.NotNull(created);
        Assert.Equal("Олена Коваленко", created.Customer);
        Assert.Equal(3200m, created.Total);

        var getResponse = await client.GetAsync(postResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var fetched = await getResponse.Content.ReadFromJsonAsync<OrderResponseDto>();
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched.Id);
    }

    [Fact]
    public async Task GetTotal_ReturnsCalculatedOrderTotal()
    {
        using var client = CreateClient();

        var create = await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            Customer: "Петро",
            Lines: [new SaveOrderLineRequest("Монітор", 8000m, 2)]));

        var created = await create.Content.ReadFromJsonAsync<OrderResponseDto>();
        var totalResponse = await client.GetAsync($"{OrdersBaseUrl}/{created!.Id}/total");

        Assert.Equal(HttpStatusCode.OK, totalResponse.StatusCode);
        var totalDto = await totalResponse.Content.ReadFromJsonAsync<OrderTotalResponse>();
        Assert.NotNull(totalDto);
        Assert.Equal(16000m, totalDto.Total);
        Assert.Equal(2, totalDto.ItemsCount);
    }

    [Fact]
    public async Task GetList_SupportsPaginationAndSearch()
    {
        using var client = CreateClient();

        await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Анна", [new SaveOrderLineRequest("Ноутбук Dell", 30000m, 1)]));
        await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Богдан", [new SaveOrderLineRequest("Миша Logitech", 1500m, 1)]));
        await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Анна", [new SaveOrderLineRequest("Сумка", 900m, 1)]));

        var response = await client.GetAsync($"{OrdersBaseUrl}?page=1&pageSize=1&search=Анна");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResponse<OrderResponseDto>>();
        Assert.NotNull(page);
        Assert.Equal(2, page.Total);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task GetList_SupportsSortingByTotal()
    {
        using var client = CreateClient();

        await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Клієнт 1", [new SaveOrderLineRequest("Товар A", 500m, 1)]));
        await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Клієнт 2", [new SaveOrderLineRequest("Товар B", 5000m, 1)]));
        await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Клієнт 3", [new SaveOrderLineRequest("Товар C", 1500m, 1)]));

        var ascResponse = await client.GetAsync($"{OrdersBaseUrl}?sortBy=total&sortDir=asc");
        Assert.Equal(HttpStatusCode.OK, ascResponse.StatusCode);

        var page = await ascResponse.Content.ReadFromJsonAsync<PagedResponse<OrderResponseDto>>();
        Assert.NotNull(page);
        Assert.Equal(3, page.Items.Count);
        Assert.Equal(500m, page.Items[0].Total);
        Assert.Equal(1500m, page.Items[1].Total);
        Assert.Equal(5000m, page.Items[2].Total);
    }

    [Fact]
    public async Task Cors_AllowsConfiguredWebOrigin()
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, OrdersBaseUrl);
        request.Headers.Add("Origin", "http://localhost:5090");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Contains("http://localhost:5090", values);
    }

    [Fact]
    public async Task Post_InvalidPayload_Returns400ProblemDetailsWithValidationErrors()
    {
        using var client = CreateClient();

        var invalid = new SaveOrderRequest(Customer: "", Lines: []);
        var response = await client.PostAsJsonAsync(OrdersBaseUrl, invalid);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal(400, doc.RootElement.GetProperty("status").GetInt32());
        Assert.True(doc.RootElement.TryGetProperty("title", out _));
        Assert.True(doc.RootElement.TryGetProperty("errors", out var errors));
        Assert.True(errors.TryGetProperty("Customer", out _));
        Assert.True(errors.TryGetProperty("Lines", out _));
        Assert.DoesNotContain("Exception", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_MalformedJson_Returns400ProblemDetailsNot500()
    {
        using var client = CreateClient();

        using var content = new StringContent(
            """{"customer":"Іван","lines":[{"productName":"Тест","price":10,"quantity":"abc"}]}""",
            Encoding.UTF8,
            "application/json");

        var response = await client.PostAsync(OrdersBaseUrl, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DomainException_MapsTo409ConflictProblemDetails()
    {
        using var client = CreateClient();

        var create = await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Тарас", [new SaveOrderLineRequest("Книга", 500m, 1)]));
        var created = await create.Content.ReadFromJsonAsync<OrderResponseDto>();

        var firstConfirm = await client.PostAsync($"{OrdersBaseUrl}/{created!.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, firstConfirm.StatusCode);

        // Повторне підтвердження -> DomainException -> 409 Conflict
        var secondConfirm = await client.PostAsync($"{OrdersBaseUrl}/{created.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, secondConfirm.StatusCode);
        Assert.Equal("application/problem+json", secondConfirm.Content.Headers.ContentType?.MediaType);

        // PUT для підтвердженого замовлення -> DomainException -> 409 Conflict
        var putConfirmed = await client.PutAsJsonAsync($"{OrdersBaseUrl}/{created.Id}", new SaveOrderRequest(
            "Тарас", [new SaveOrderLineRequest("Інша книга", 600m, 1)]));
        Assert.Equal(HttpStatusCode.Conflict, putConfirmed.StatusCode);
        Assert.Equal("application/problem+json", putConfirmed.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Delete_ThenGet_Returns404ProblemDetails()
    {
        using var client = CreateClient();

        var create = await client.PostAsJsonAsync(OrdersBaseUrl, new SaveOrderRequest(
            "Марія", [new SaveOrderLineRequest("Навушники", 4000m, 1)]));
        var created = await create.Content.ReadFromJsonAsync<OrderResponseDto>();

        var deleteResponse = await client.DeleteAsync($"{OrdersBaseUrl}/{created!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getAfterDelete = await client.GetAsync($"{OrdersBaseUrl}/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
        Assert.Equal("application/problem+json", getAfterDelete.Content.Headers.ContentType?.MediaType);

        var body = await getAfterDelete.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal(404, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Order not found", doc.RootElement.GetProperty("title").GetString());
        Assert.Contains(created.Id, doc.RootElement.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }
}
