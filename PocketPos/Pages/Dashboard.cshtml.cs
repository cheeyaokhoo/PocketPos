using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PocketPos.Data;
using PocketPos.Models;
using PocketPos.Services;

namespace PocketPos.Pages;
public class DashboardModel(PocketPosContext db, PosService pos) : PageModel
{
    public DashboardMetrics Metrics { get; private set; } = new(0,0,0,0,0);
    public List<Payment> Pending { get; private set; } = [];
    public CultureInfo Ringgit { get; } = CultureInfo.GetCultureInfo("ms-MY");
    public async Task OnGetAsync() { Metrics=await pos.GetMetricsAsync(); Pending=await db.Payments.Include(x=>x.Order).ThenInclude(x=>x.Items).Where(x=>x.Method=="QR"&&x.Status=="Pending"&&x.Order.Status!="Voided").OrderBy(x=>x.CreatedAt).ToListAsync(); }
    public async Task<IActionResult> OnPostConfirmAsync(int paymentId)
    { var payment=await db.Payments.FindAsync(paymentId); if(payment is null || payment.Method!="QR" || payment.Status!="Pending") { TempData["Message"]="That QR payment is no longer awaiting confirmation."; return RedirectToPage(); } payment.Status="Paid"; payment.ConfirmedAt=DateTime.UtcNow; await db.SaveChangesAsync(); TempData["Message"]="QR payment confirmed."; return RedirectToPage(); }
}
