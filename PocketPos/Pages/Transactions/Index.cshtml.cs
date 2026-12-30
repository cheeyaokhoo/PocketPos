using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PocketPos.Data;
using PocketPos.Models;

namespace PocketPos.Pages.Transactions;

public class IndexModel(PocketPosContext db) : PageModel
{
    [BindProperty(SupportsGet = true)] public DateTime? Date { get; set; }
    [BindProperty(SupportsGet = true)] public string? Method { get; set; }
    [BindProperty(SupportsGet = true)] public string? Status { get; set; }
    public List<Order> Orders { get; private set; } = [];
    public CultureInfo Ringgit { get; } = CultureInfo.GetCultureInfo("ms-MY");

    public async Task OnGetAsync()
    {
        var query = db.Orders.Include(x => x.Items).Include(x => x.Payment).AsQueryable();
        if (Date is not null)
        {
            var (start, end) = MalaysiaTime.DayBoundsUtc(Date.Value);
            query = query.Where(x => x.CreatedAt >= start && x.CreatedAt < end);
        }
        if (Method is "Cash" or "QR") query = query.Where(x => x.Payment!.Method == Method);
        if (Status == "Voided") query = query.Where(x => x.Status == "Voided");
        else if (Status is "Paid" or "Pending") query = query.Where(x => x.Status != "Voided" && x.Payment!.Status == Status);
        Orders = await query.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
    }
}
