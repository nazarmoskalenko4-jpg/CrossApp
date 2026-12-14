using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<OrderRow> Orders => Set<OrderRow>();
    public DbSet<OrderLineRow> OrderLines => Set<OrderLineRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var order = modelBuilder.Entity<OrderRow>();
        order.HasKey(o => o.Id);
        order.Property(o => o.Id).HasMaxLength(32);
        order.Property(o => o.Customer).IsRequired().HasMaxLength(200);
        order.Property(o => o.CreatedAt).IsRequired();
        order.Property(o => o.Note).HasMaxLength(500);
        order.Property(o => o.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        order.HasMany(o => o.Lines)
            .WithOne(l => l.Order)
            .HasForeignKey(l => l.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderLineRow>(line =>
        {
            line.HasKey(x => x.Id);
            line.Property(x => x.OrderId).IsRequired().HasMaxLength(32);
            line.Property(x => x.ProductName).IsRequired().HasMaxLength(200);
            line.Property(x => x.Price).IsRequired().HasPrecision(18, 2);
            line.Property(x => x.Quantity).IsRequired();
        });
    }
}
