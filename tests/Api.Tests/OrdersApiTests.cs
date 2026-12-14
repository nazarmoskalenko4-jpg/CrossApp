using System.Net;
using System.Net.Http.Json;
using System.Text;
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
            _connection.Dispose();
    }
}

public sealed class OrdersApiTests
{
    private static HttpClient CreateClient() => new OrdersApiFactory().CreateClient();

    [Fact]
    public async Task Post_CreatesOrder_AndGetByLocation_Returns200()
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

        var postResponse = await client.PostAsJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        Assert.NotNull(postResponse.Headers.Location);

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

        var create = await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            Customer: "Петро",
            Lines: [new SaveOrderLineRequest("Монітор", 8000m, 2)]));

        var created = await create.Content.ReadFromJsonAsync<OrderResponseDto>();
        var totalResponse = await client.GetAsync($"/api/orders/{created!.Id}/total");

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

        await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Анна", [new SaveOrderLineRequest("Ноутбук Dell", 30000m, 1)]));
        await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Богдан", [new SaveOrderLineRequest("Миша Logitech", 1500m, 1)]));
        await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Анна", [new SaveOrderLineRequest("Сумка", 900m, 1)]));

        var response = await client.GetAsync("/api/orders?page=1&pageSize=1&search=Анна");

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

        await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Клієнт 1", [new SaveOrderLineRequest("Товар A", 500m, 1)]));
        await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Клієнт 2", [new SaveOrderLineRequest("Товар B", 5000m, 1)]));
        await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Клієнт 3", [new SaveOrderLineRequest("Товар C", 1500m, 1)]));

        var ascResponse = await client.GetAsync("/api/orders?sortBy=total&sortDir=asc");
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
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/orders");
        request.Headers.Add("Origin", "http://localhost:5090");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Contains("http://localhost:5090", values);
    }

    [Fact]
    public async Task Post_InvalidPayload_Returns400WithValidationErrors()
    {
        using var client = CreateClient();

        var invalid = new SaveOrderRequest(Customer: "", Lines: []);
        var response = await client.PostAsJsonAsync("/api/orders", invalid);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Customer", body);
        Assert.Contains("Lines", body);
        Assert.DoesNotContain("Exception", body);
    }

    [Fact]
    public async Task Post_MalformedJson_Returns400Not500()
    {
        using var client = CreateClient();

        using var content = new StringContent(
            """{"customer":"Іван","lines":[{"productName":"Тест","price":10,"quantity":"abc"}]}""",
            Encoding.UTF8,
            "application/json");

        var response = await client.PostAsync("/api/orders", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", body);
    }

    [Fact]
    public async Task DomainException_MapsTo409Conflict()
    {
        using var client = CreateClient();

        var create = await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Тарас", [new SaveOrderLineRequest("Книга", 500m, 1)]));
        var created = await create.Content.ReadFromJsonAsync<OrderResponseDto>();

        var firstConfirm = await client.PostAsync($"/api/orders/{created!.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, firstConfirm.StatusCode);

        // Повторне підтвердження -> DomainException -> 409 Conflict
        var secondConfirm = await client.PostAsync($"/api/orders/{created.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, secondConfirm.StatusCode);

        // PUT для підтвердженого замовлення -> DomainException -> 409 Conflict
        var putConfirmed = await client.PutAsJsonAsync($"/api/orders/{created.Id}", new SaveOrderRequest(
            "Тарас", [new SaveOrderLineRequest("Інша книга", 600m, 1)]));
        Assert.Equal(HttpStatusCode.Conflict, putConfirmed.StatusCode);
    }

    [Fact]
    public async Task Delete_ThenGet_Returns404()
    {
        using var client = CreateClient();

        var create = await client.PostAsJsonAsync("/api/orders", new SaveOrderRequest(
            "Марія", [new SaveOrderLineRequest("Навушники", 4000m, 1)]));
        var created = await create.Content.ReadFromJsonAsync<OrderResponseDto>();

        var deleteResponse = await client.DeleteAsync($"/api/orders/{created!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getAfterDelete = await client.GetAsync($"/api/orders/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }
}
