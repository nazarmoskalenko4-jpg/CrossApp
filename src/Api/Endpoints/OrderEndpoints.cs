using System.Security.Cryptography;
using Api.Contracts;
using Api.Filters;
using Contracts;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrders(this WebApplication app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Orders");

        // GET /api/orders?page=1&pageSize=20&search=...&sortBy=createdAt&sortDir=desc
        group.MapGet("/", (
            IOrderStore store,
            CancellationToken ct,
            int page = 1,
            int pageSize = 20,
            string? search = null,
            string? sortBy = "createdAt",
            string? sortDir = "desc") =>
        {
            ct.ThrowIfCancellationRequested();

            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            IEnumerable<Order> query = store.List();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(o =>
                    o.Id.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    o.Customer.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (o.Note?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    o.Lines.Any(l => l.Name.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }

            var ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
            var key = sortBy?.Trim().ToLowerInvariant();

            IOrderedEnumerable<Order> orderedQuery = (key, ascending) switch
            {
                ("customer", true) => query.OrderBy(o => o.Customer, StringComparer.OrdinalIgnoreCase),
                ("customer", false) => query.OrderByDescending(o => o.Customer, StringComparer.OrdinalIgnoreCase),
                ("total", true) => query.OrderBy(o => o.Total),
                ("total", false) => query.OrderByDescending(o => o.Total),
                ("status", true) => query.OrderBy(o => o.Status),
                ("status", false) => query.OrderByDescending(o => o.Status),
                ("id", true) => query.OrderBy(o => o.Id, StringComparer.OrdinalIgnoreCase),
                ("id", false) => query.OrderByDescending(o => o.Id, StringComparer.OrdinalIgnoreCase),
                (_, true) => query.OrderBy(o => o.CreatedAt),
                (_, false) => query.OrderByDescending(o => o.CreatedAt)
            };

            var ordered = orderedQuery.ThenBy(o => o.Id).ToList();

            var total = ordered.Count;
            var items = ordered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(o => o.ToApiDto())
                .ToList();

            return TypedResults.Ok(new PagedResponse<OrderResponseDto>(items, total, page, pageSize));
        })
        .WithSummary("Отримати список замовлень із пагінацією, пошуком та сортуванням");

        // GET /api/orders/{id}
        group.MapGet("/{id}", Results<Ok<OrderResponseDto>, NotFound> (
            string id,
            IOrderStore store,
            CancellationToken ct) =>
        {
            ct.ThrowIfCancellationRequested();

            return store.GetById(id) is { } found
                ? TypedResults.Ok(found.ToApiDto())
                : TypedResults.NotFound();
        })
        .WithSummary("Отримати замовлення за ідентифікатором");

        // GET /api/orders/{id}/total
        group.MapGet("/{id}/total", Results<Ok<OrderTotalResponse>, NotFound> (
            string id,
            IOrderStore store,
            CancellationToken ct) =>
        {
            ct.ThrowIfCancellationRequested();

            if (store.GetById(id) is not { } found)
                return TypedResults.NotFound();

            var response = new OrderTotalResponse(
                Id: found.Id,
                Total: found.Total,
                ItemsCount: found.Lines.Sum(l => l.Quantity),
                Currency: "UAH");

            return TypedResults.Ok(response);
        })
        .WithSummary("Отримати підсумкову суму замовлення");

        // POST /api/orders
        group.MapPost("/", Created<OrderResponseDto> (
            SaveOrderRequest request,
            IOrderStore store,
            CancellationToken ct) =>
        {
            ct.ThrowIfCancellationRequested();

            var id = $"ORD-{Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant()}";
            var created = Order.Create(id, request.Note, request.Customer, request.CreatedAt);

            foreach (var line in request.Lines)
            {
                created.AddLine(line.ProductName, line.Price, line.Quantity);
            }

            store.Add(created);
            return TypedResults.Created($"/api/orders/{created.Id}", created.ToApiDto());
        })
        .AddEndpointFilter<ValidationFilter<SaveOrderRequest>>()
        .ProducesValidationProblem()
        .WithSummary("Створити нове замовлення");

        // PUT /api/orders/{id}
        group.MapPut("/{id}", Results<Ok<OrderResponseDto>, NotFound> (
            string id,
            SaveOrderRequest request,
            IOrderStore store,
            CancellationToken ct) =>
        {
            ct.ThrowIfCancellationRequested();

            var existing = store.GetById(id);
            if (existing is null)
                return TypedResults.NotFound();

            // Якщо замовлення Confirmed/Cancelled -> DomainException -> 409 Conflict
            existing.EnsureEditable();

            var replacement = Order.Create(
                id,
                request.Note,
                request.Customer,
                request.CreatedAt ?? existing.CreatedAt);

            foreach (var line in request.Lines)
            {
                replacement.AddLine(line.ProductName, line.Price, line.Quantity);
            }

            store.Update(replacement);
            return TypedResults.Ok(replacement.ToApiDto());
        })
        .AddEndpointFilter<ValidationFilter<SaveOrderRequest>>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .WithSummary("Повністю оновити замовлення у статусі Draft");

        // POST /api/orders/{id}/confirm
        group.MapPost("/{id}/confirm", Results<Ok<OrderResponseDto>, NotFound> (
            string id,
            IOrderStore store,
            CancellationToken ct) =>
        {
            ct.ThrowIfCancellationRequested();

            var existing = store.GetById(id);
            if (existing is null)
                return TypedResults.NotFound();

            // Повторне підтвердження -> DomainException -> 409 Conflict
            existing.Confirm();
            store.Update(existing);

            return TypedResults.Ok(existing.ToApiDto());
        })
        .ProducesProblem(StatusCodes.Status409Conflict)
        .WithSummary("Підтвердити замовлення");

        // DELETE /api/orders/{id}
        group.MapDelete("/{id}", Results<NoContent, NotFound> (
            string id,
            IOrderStore store,
            CancellationToken ct) =>
        {
            ct.ThrowIfCancellationRequested();

            return store.Remove(id)
                ? TypedResults.NoContent()
                : TypedResults.NotFound();
        })
        .WithSummary("Видалити замовлення");
    }
}
