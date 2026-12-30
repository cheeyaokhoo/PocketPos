using Microsoft.EntityFrameworkCore;
using PocketPos.Models;

namespace PocketPos.Data;

public class PocketPosContext(DbContextOptions<PocketPosContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().Property(x => x.Price).HasPrecision(10, 2);
        modelBuilder.Entity<Order>().Property(x => x.TotalAmount).HasPrecision(10, 2);
        modelBuilder.Entity<OrderItem>().Property(x => x.UnitPriceSnapshot).HasPrecision(10, 2);
        modelBuilder.Entity<OrderItem>().Property(x => x.LineTotal).HasPrecision(10, 2);
        modelBuilder.Entity<Payment>().Property(x => x.Amount).HasPrecision(10, 2);
        modelBuilder.Entity<Order>().HasIndex(x => x.SaleRequestId).IsUnique();
        modelBuilder.Entity<Order>().HasIndex(x => x.OrderNumber).IsUnique();
        modelBuilder.Entity<Order>().HasOne(x => x.Payment).WithOne(x => x.Order).HasForeignKey<Payment>(x => x.OrderId);
    }
}
