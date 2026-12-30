using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using PocketPos.Data;
using PocketPos.Models;

namespace PocketPos.Services;

public class PosService(PocketPosContext db)
{
    public async Task<(Order? order, string? error)> RecordSaleAsync(int productId, string method, Guid requestId)
    {
        if (requestId == Guid.Empty || productId <= 0 || method is not ("Cash" or "QR"))
            return (null, "Invalid sale request.");

        // SQLite's immediate write transaction serializes the replay check and insert.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var previous = await db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.Payment)
            .SingleOrDefaultAsync(o => o.SaleRequestId == requestId);
        if (previous != null)
        {
            if (previous.Items.Single().ProductId != productId || previous.Payment?.Method != method)
                return (null, "Sale identifier already used for a different purchase.");
            return (previous, null);
        }

        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == productId && x.IsActive);
        if (product is null) return (null, "This product is no longer available.");

        var now = DateTime.UtcNow;
        var order = new Order
        {
            SaleRequestId = requestId,
            CreatedAt = now,
            TotalAmount = product.Price,
            Items = [new OrderItem
            {
                ProductId = product.Id,
                ProductNameSnapshot = product.Name,
                UnitPriceSnapshot = product.Price,
                Quantity = 1,
                LineTotal = product.Price
            }],
            Payment = new Payment
            {
                Method = method,
                Status = method == "Cash" ? "Paid" : "Pending",
                Amount = product.Price,
                CreatedAt = now,
                ConfirmedAt = method == "Cash" ? now : null
            }
        };
        db.Orders.Add(order);
        for (var attempt = 1; ; attempt++)
        {
            order.OrderNumber = $"PP-{now:yyMMddHHmmss}-{Guid.NewGuid():N}"[..26];
            try
            {
                await db.SaveChangesAsync();
                break;
            }
            catch (DbUpdateException ex) when (attempt < 3 &&
                ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 } error &&
                error.Message.Contains("Orders.OrderNumber", StringComparison.Ordinal))
            {
                // Only retry order-number collisions, never a duplicate sale request.
            }
        }
        await transaction.CommitAsync();
        return (order, null);
    }

    public async Task<bool> ConfirmAsync(int paymentId)
    {
        var now = DateTime.UtcNow;
        return await db.Payments
            .Where(p => p.Id == paymentId && p.Method == "QR" && p.Status == "Pending"
                && p.Order.Status != "Voided")
            .ExecuteUpdateAsync(update => update
                .SetProperty(p => p.Status, "Paid")
                .SetProperty(p => p.ConfirmedAt, now)) == 1;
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
