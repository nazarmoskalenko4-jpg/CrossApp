using Core;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class EfOrderStore(AppDbContext db) : IOrderStore
{
    private static Order ToDomain(OrderRow row)
    {
        if (row.Status == OrderStatus.Cancelled)
        {
            var first = row.Lines.OrderBy(l => l.Id).FirstOrDefault();
            var lines = row.Lines
                .OrderBy(l => l.Id)
                .Select(l => new OrderLineDto(l.ProductName, l.Price, l.Quantity))
                .ToList();

            return Order.FromDto(new OrderDto(
                Id: row.Id,
                Name: first?.ProductName ?? "Порожнє замовлення",
                Price: first?.Price ?? 0m,
                Note: row.Note,
                Status: row.Status,
                Lines: lines,
                Customer: row.Customer,
                CreatedAt: row.CreatedAt));
        }

        var order = Order.Create(row.Id, row.Note, row.Customer, row.CreatedAt);

        foreach (var line in row.Lines.OrderBy(l => l.Id))
        {
            order.AddLine(line.ProductName, line.Price, line.Quantity);
        }

        if (row.Status == OrderStatus.Confirmed)
        {
            order.Confirm();
        }

        return order;
    }

    private static OrderRow ToRow(Order order) => new()
    {
        Id = order.Id,
        Customer = order.Customer,
        CreatedAt = order.CreatedAt,
        Note = order.Note,
        Status = order.Status,
        Lines = order.Lines.Select(l => new OrderLineRow
        {
            OrderId = order.Id,
            ProductName = l.Name,
            Price = l.Price,
            Quantity = l.Quantity
        }).ToList()
    };

    public IReadOnlyList<Order> List() =>
        db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .OrderBy(o => o.Id)
            .AsEnumerable()
            .Select(ToDomain)
            .ToList();

    public Order? GetById(string id) =>
        db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefault(o => o.Id == id) is { } row
            ? ToDomain(row)
            : null;

    public void Add(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (db.Orders.Any(o => o.Id == item.Id))
            throw new DomainException($"Замовлення з id={item.Id} уже існує.");

        db.Orders.Add(ToRow(item));
        SaveWithConflictHandling();
    }

    public void Update(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var row = db.Orders
            .Include(o => o.Lines)
            .SingleOrDefault(o => o.Id == item.Id)
            ?? throw new DomainException($"Немає запису з id={item.Id}.");

        row.Customer = item.Customer;
        row.CreatedAt = item.CreatedAt;
        row.Note = item.Note;
        row.Status = item.Status;

        db.OrderLines.RemoveRange(row.Lines);
        row.Lines.Clear();

        foreach (var line in item.Lines)
        {
            row.Lines.Add(new OrderLineRow
            {
                OrderId = item.Id,
                ProductName = line.Name,
                Price = line.Price,
                Quantity = line.Quantity
            });
        }

        SaveWithConflictHandling();
    }

    public bool Remove(string id)
    {
        var row = db.Orders.SingleOrDefault(o => o.Id == id);
        if (row is null)
            return false;

        db.Orders.Remove(row);
        db.SaveChanges();
        return true;
    }

    private void SaveWithConflictHandling()
    {
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            throw new DomainException("Конфлікт унікальності або цілісності даних у БД.", ex);
        }
    }
}
