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
        public DashboardMetrics Metrics { get; private set; } = new(0, 0, 0, 0, 0);
        public CultureInfo Ringgit { get; } = CultureInfo.GetCultureInfo("ms-MY");
        public string RequestToken { get; private set; } = string.Empty;
        public async Task OnGetAsync()
        {
            Products = await db.Products.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
            Metrics = await pos.GetMetricsAsync();
            RequestToken = antiforgery.GetAndStoreTokens(HttpContext).RequestToken!;
        }
        public async Task<IActionResult> OnGetMetricsAsync() => new JsonResult(await pos.GetMetricsAsync());

        public async Task<IActionResult> OnPostRecordSaleAsync([FromBody] SaleRequest? request)
        {
            if (!ModelState.IsValid || request is null)
                return BadRequest(new { error = "Invalid sale request." });
            var (order, error) = await pos.RecordSaleAsync(request.ProductId, request.Method ?? "", request.RequestId);
            if (order is null) return BadRequest(new { error });
            return new JsonResult(new { orderNumber = order.OrderNumber });
        }

        public record SaleRequest(int ProductId, string? Method, Guid RequestId);
    }
}
