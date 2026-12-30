using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PocketPos.Data;
using PocketPos.Models;

namespace PocketPos.Pages.Transactions;

public class DetailModel(PocketPosContext db) : PageModel
{
    public Order? Order { get; private set; }
    public CultureInfo Ringgit { get; } = CultureInfo.GetCultureInfo("ms-MY");

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Order = await db.Orders.Include(x => x.Items).Include(x => x.Payment).SingleOrDefaultAsync(x => x.Id == id);
        return Order is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostVoidAsync(int id)
    {
        var order = await db.Orders.FindAsync(id);
        if (order is null) return NotFound();
        if (order.Status != "Voided")
        {
            order.Status = "Voided";
            await db.SaveChangesAsync();
            TempData["Message"] = "Sale voided. It remains visible in history.";
        }
        return RedirectToPage(new { id });
    }
}
