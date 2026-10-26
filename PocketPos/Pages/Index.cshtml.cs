using System.Globalization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PocketPos.Data;
using PocketPos.Models;
using PocketPos.Services;

namespace PocketPos.Pages
{
    public class IndexModel(PocketPosContext db, PosService pos, IAntiforgery antiforgery) : PageModel
    {
        public List<Product> Products { get; private set; } = [];
        public DashboardMetrics Metrics { get; private set; } = new(0,0,0,0,0);
        public CultureInfo Ringgit { get; } = CultureInfo.GetCultureInfo("ms-MY");
        public string RequestToken { get; private set; } = string.Empty;
        public async Task OnGetAsync()
        {
            Products = await db.Products.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
            Metrics = await pos.GetMetricsAsync();
            RequestToken = antiforgery.GetAndStoreTokens(HttpContext).RequestToken!;
        }
        public async Task<IActionResult> OnPostRecordSaleAsync([FromBody] SaleRequest request)
        {
            if (request.ProductId <= 0) return BadRequest(new { error = "Select a valid product." });
            var (order,error) = await pos.RecordSaleAsync(request.ProductId,request.Method ?? "");
            if(order is null) return BadRequest(new { error });
            var m=await pos.GetMetricsAsync();
            return new JsonResult(new { orderNumber=order.OrderNumber, metrics=new { m.RecordedSales,m.ConfirmedCollections,m.TransactionCount,m.PendingCount,m.PendingAmount } });
        }
        public record SaleRequest(int ProductId,string? Method);
    }
}
