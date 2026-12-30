using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PocketPos.Data;
using PocketPos.Models;
using PocketPos.Services;
using Xunit;
using ProductInput = PocketPos.Pages.Products.IndexModel.ProductInput;

namespace PocketPos.Tests;

public sealed class SalesTests : IDisposable
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly string file = Path.Combine(Path.GetTempPath(), $"pocketpos-{Guid.NewGuid():N}.db");

    private PocketPosContext Open() => new(new DbContextOptionsBuilder<PocketPosContext>()
        .UseSqlite($"Data Source={file};Pooling=False").Options);

    private async Task<PocketPosContext> Start()
    {
        var db = Open();
        await db.Database.MigrateAsync(Token);
        await SeedData.InitializeAsync(db);
        db.ChangeTracker.Clear();
        return db;
    }

    public void Dispose() => File.Delete(file);

    [Fact]
    public async Task UpgradePreservesLegacyOrdersAndSeedIsRepeatable()
    {
        await using var db = Open();
        await db.GetService<IMigrator>().MigrateAsync("20261025174410_InitialCreate", Token);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Orders (OrderNumber, CreatedAt, TotalAmount, Status)
            VALUES ('old1', '2026-01-01', '2', 'Completed'), ('old2', '2026-01-02', '3', 'Completed')
            """, Token);
        await db.Database.MigrateAsync(Token);
        Assert.Equal(2, await db.Orders.CountAsync(o => o.SaleRequestId == null, Token));
        await SeedData.InitializeAsync(db);
        await SeedData.InitializeAsync(db);
        Assert.Equal(8, await db.Products.CountAsync(Token));
    }

    [Fact]
    public async Task CashAndQrMetricsAndConfirmation()
    {
        await using var db = await Start();
        var pos = new PosService(db);
        var cash = (await pos.RecordSaleAsync(1, "Cash", Guid.NewGuid())).order!;
        var qr = (await pos.RecordSaleAsync(3, "QR", Guid.NewGuid())).order!;
        Assert.NotNull(cash.Payment!.ConfirmedAt);
        Assert.Null(qr.Payment!.ConfirmedAt);
        Assert.Equal(new DashboardMetrics(5, 2, 2, 1, 3), await pos.GetMetricsAsync());
        Assert.True(await pos.ConfirmAsync(qr.Payment.Id));
        Assert.False(await pos.ConfirmAsync(qr.Payment.Id));
        Assert.False(await pos.ConfirmAsync(cash.Payment.Id));
        Assert.Equal(new DashboardMetrics(5, 5, 2, 0, 0), await pos.GetMetricsAsync());
    }

    [Fact]
    public async Task StaleConfirmationRejectedAfterVoid()
    {
        await using var db = await Start();
        var pos = new PosService(db);
        var sale = (await pos.RecordSaleAsync(1, "QR", Guid.NewGuid())).order!;
        await using var other = Open();
        await other.Orders.ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, "Voided"), Token);
        Assert.False(await pos.ConfirmAsync(sale.Payment!.Id));
        Assert.Null((await other.Payments.SingleAsync(Token)).ConfirmedAt);
        Assert.Equal(new DashboardMetrics(0, 0, 0, 0, 0), await pos.GetMetricsAsync());
    }

    [Fact]
    public async Task ConcurrentVoidAndConfirmHaveASerialOutcome()
    {
        await using var db = await Start();
        var sale = (await new PosService(db).RecordSaleAsync(1, "QR", Guid.NewGuid())).order!;
        using var gate = new Barrier(2);
        var confirm = Task.Run(async () =>
        {
            await using var writer = Open();
            gate.SignalAndWait();
            return await new PosService(writer).ConfirmAsync(sale.Payment!.Id);
        });
        var cancel = Task.Run(async () =>
        {
            await using var writer = Open();
            gate.SignalAndWait();
            var order = await writer.Orders.SingleAsync(Token);
            order.Status = "Voided";
            await writer.SaveChangesAsync(Token);
            return (await writer.Payments.AsNoTracking().SingleAsync(Token)).Status;
        });
        await Task.WhenAll(confirm, cancel);
        var payment = await db.Payments.AsNoTracking().SingleAsync(Token);
        Assert.Equal("Voided", (await db.Orders.AsNoTracking().SingleAsync(Token)).Status);
        Assert.Equal(await cancel, payment.Status);
        Assert.Equal(await confirm ? "Paid" : "Pending", payment.Status);
        Assert.Equal(await confirm, payment.ConfirmedAt.HasValue);
    }

    [Fact]
    public async Task InactiveProductsCannotSellAndSnapshotsSurviveEdits()
    {
        await using var db = await Start();
        var pos = new PosService(db);
        var id = Guid.NewGuid();
        var first = (await pos.RecordSaleAsync(1, "Cash", id)).order!;
        var product = await db.Products.SingleAsync(p => p.Id == 1, Token);
        product.IsActive = false;
        product.Name = "Updated";
        product.Price = 7;
        await db.SaveChangesAsync(Token);
        Assert.Null((await pos.RecordSaleAsync(1, "Cash", Guid.NewGuid())).order);
        Assert.Equal(first.Id, (await pos.RecordSaleAsync(1, "Cash", id)).order!.Id);
        product.IsActive = true;
        await db.SaveChangesAsync(Token);
        Assert.Equal(7, (await pos.RecordSaleAsync(1, "Cash", Guid.NewGuid())).order!.TotalAmount);
        var old = await db.OrderItems.AsNoTracking().SingleAsync(i => i.OrderId == first.Id, Token);
        Assert.Equal("Teh O", old.ProductNameSnapshot);
        Assert.Equal(2, old.UnitPriceSnapshot);
    }

    [Fact]
    public async Task InvalidRequestsWriteNothing()
    {
        await using var db = await Start();
        var pos = new PosService(db);
        Assert.Null((await pos.RecordSaleAsync(99, "Cash", Guid.NewGuid())).order);
        Assert.Null((await pos.RecordSaleAsync(1, "Other", Guid.NewGuid())).order);
        Assert.Null((await pos.RecordSaleAsync(1, "QR", Guid.Empty)).order);
        Assert.False(await db.Orders.AnyAsync(Token));
    }

    [Fact]
    public async Task ConcurrentReplayAndLegitimateRepeat()
    {
        await using var db = await Start();
        var id = Guid.NewGuid();
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            await using var writer = Open();
            return (await new PosService(writer).RecordSaleAsync(1, "QR", id)).order!.OrderNumber;
        })));
        Assert.Single(results.Distinct());
        var pos = new PosService(db);
        Assert.Null((await pos.RecordSaleAsync(2, "QR", id)).order);
        Assert.Null((await pos.RecordSaleAsync(1, "Cash", id)).order);
        Assert.NotEqual(results[0], (await pos.RecordSaleAsync(1, "QR", Guid.NewGuid())).order!.OrderNumber);
        Assert.Equal(2, await db.Orders.CountAsync(Token));
        Assert.Equal(2, await db.OrderItems.CountAsync(Token));
        Assert.Equal(2, await db.Payments.CountAsync(Token));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DatabaseEnforcesBothUniqueKeys(bool duplicateNumber)
    {
        await using var db = await Start();
        var order = (await new PosService(db).RecordSaleAsync(1, "Cash", Guid.NewGuid())).order!;
        db.Orders.Add(new Order
        {
            OrderNumber = duplicateNumber ? order.OrderNumber : "different",
            SaleRequestId = duplicateNumber ? Guid.NewGuid() : order.SaleRequestId
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task CollisionRetriesOnlyTheOrderNumber()
    {
        await using var db = await Start();
        var pos = new PosService(db);
        var first = (await pos.RecordSaleAsync(1, "Cash", Guid.NewGuid())).order!;
        var attempts = 0;
        db.SavingChanges += (_, _) =>
        {
            if (++attempts == 1)
                db.Orders.Local.Single(o => o.Id != first.Id).OrderNumber = first.OrderNumber;
        };
        var id = Guid.NewGuid();
        var second = (await pos.RecordSaleAsync(1, "Cash", id)).order!;
        Assert.Equal(2, attempts);
        Assert.NotEqual(first.OrderNumber, second.OrderNumber);
        Assert.Equal(id, second.SaleRequestId);
        Assert.Equal(2, await db.Payments.CountAsync(Token));
    }

    [Fact]
    public async Task FailedPaymentRollsBackWholeSale()
    {
        await using var db = await Start();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER reject_payment BEFORE INSERT ON Payments
            BEGIN SELECT RAISE(ABORT, 'test failure'); END;
            """, Token);
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            new PosService(db).RecordSaleAsync(1, "Cash", Guid.NewGuid()));
        await using var check = Open();
        Assert.False(await check.Orders.AnyAsync(Token));
        Assert.False(await check.OrderItems.AnyAsync(Token));
        Assert.False(await check.Payments.AnyAsync(Token));
    }

    [Fact]
    public async Task BusinessDayAndHistoryUseSameHalfOpenRange()
    {
        await using var db = await Start();
        var date = new DateTime(2026, 1, 2);
        var (start, end) = MalaysiaTime.DayBoundsUtc(date);
        Assert.Equal(new DateTime(2026, 1, 1, 16, 0, 0, DateTimeKind.Utc), start);
        Assert.Equal(date, MalaysiaTime.Local(DateTime.SpecifyKind(start, DateTimeKind.Unspecified)));
        Assert.Equal(date.AddDays(1), MalaysiaTime.Local(end));
        var pos = new PosService(db);
        foreach (var instant in new[] { start.AddSeconds(-1), start, end.AddSeconds(-1), end })
        {
            var sale = (await pos.RecordSaleAsync(1, "Cash", Guid.NewGuid())).order!;
            sale.CreatedAt = instant;
            await db.SaveChangesAsync(Token);
        }
        Assert.Equal(new DashboardMetrics(4, 4, 2, 0, 0), await pos.GetMetricsAsync(date));
        var history = new PocketPos.Pages.Transactions.IndexModel(db) { Date = date };
        await history.OnGetAsync();
        Assert.Equal(new[] { end.AddSeconds(-1), start }, history.Orders.Select(o => o.CreatedAt));
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("99999.99", true)]
    [InlineData("100000", false)]
    [InlineData("-1", false)]
    [InlineData("1.001", false)]
    public void PriceValidation(string amount, bool valid)
    {
        var input = new ProductInput { Name = "Tea", Price = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) };
        Assert.Equal(valid, Validator.TryValidateObject(input, new ValidationContext(input), null, true));
    }
}
