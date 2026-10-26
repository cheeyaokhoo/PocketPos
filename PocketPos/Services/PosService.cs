using Microsoft.EntityFrameworkCore;
using PocketPos.Data;
using PocketPos.Models;

namespace PocketPos.Services;

public class PosService(PocketPosContext db)
{
    public async Task<(Order? order, string? error)> RecordSaleAsync(int productId, string method)
    {
        if (method is not ("Cash" or "QR")) return (null, "Choose Cash or QR Payment.");
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId && x.IsActive);
        if (product is null) return (null, "This product is no longer available.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;
        var order = new Order
        {
            OrderNumber = $"PP-{now:yyMMddHHmmss}-{Random.Shared.Next(100, 1000)}",
            CreatedAt = now, TotalAmount = product.Price,
            Items = [new OrderItem { ProductId = product.Id, ProductNameSnapshot = product.Name, UnitPriceSnapshot = product.Price, Quantity = 1, LineTotal = product.Price }],
            Payment = new Payment { Method = method, Status = method == "Cash" ? "Paid" : "Pending", Amount = product.Price, CreatedAt = now, ConfirmedAt = method == "Cash" ? now : null }
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return (order, null);
    }

    public async Task<DashboardMetrics> GetMetricsAsync(DateTime? localToday = null)
    {
        var (start, end) = MalaysiaTime.DayBoundsUtc(localToday ?? MalaysiaTime.Today);
        var sales = db.Orders.Where(x => x.CreatedAt >= start && x.CreatedAt < end && x.Status != "Voided");
        var payments = sales.Select(x => x.Payment!);
        return new DashboardMetrics(
            await sales.SumAsync(x => (decimal?)x.TotalAmount) ?? 0,
            await payments.Where(x => x.Status == "Paid").SumAsync(x => (decimal?)x.Amount) ?? 0,
            await sales.CountAsync(),
            await payments.CountAsync(x => x.Method == "QR" && x.Status == "Pending"),
            await payments.Where(x => x.Method == "QR" && x.Status == "Pending").SumAsync(x => (decimal?)x.Amount) ?? 0);
    }
}

public record DashboardMetrics(decimal RecordedSales, decimal ConfirmedCollections, int TransactionCount, int PendingCount, decimal PendingAmount);
