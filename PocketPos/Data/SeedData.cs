using PocketPos.Models;

namespace PocketPos.Data;

public static class SeedData
{
    public static async Task InitializeAsync(PocketPosContext db)
    {
        if (db.Products.Any()) return;
        db.Products.AddRange(
            new Product { Name = "Teh O", Price = 2.00m },
            new Product { Name = "Teh C", Price = 2.50m },
            new Product { Name = "Milo", Price = 3.00m },
            new Product { Name = "Kopi O", Price = 2.00m },
            new Product { Name = "Mineral Water", Price = 1.50m },
            new Product { Name = "Nasi Lemak", Price = 4.00m },
            new Product { Name = "Roti Canai", Price = 1.80m },
            new Product { Name = "Mee Goreng", Price = 5.50m });
        await db.SaveChangesAsync();
    }
}
