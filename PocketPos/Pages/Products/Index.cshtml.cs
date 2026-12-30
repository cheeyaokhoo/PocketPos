using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PocketPos.Data;
using PocketPos.Models;

namespace PocketPos.Pages.Products;

public class IndexModel(PocketPosContext db) : PageModel
{
    public List<Product> Products { get; private set; } = [];
    public ProductInput NewProduct { get; set; } = new();

    public async Task OnGetAsync() => Products = await db.Products.OrderByDescending(x => x.IsActive).ThenBy(x => x.Name).ToListAsync();

    public async Task<IActionResult> OnPostAddAsync([Bind(Prefix = "NewProduct")] ProductInput input)
    {
        NewProduct = input;
        if (!ModelState.IsValid)
        {
            await OnGetAsync();
            return Page();
        }
        db.Products.Add(new Product { Name = NewProduct.Name.Trim(), Price = NewProduct.Price });
        await db.SaveChangesAsync();
        TempData["Message"] = "Product added to Quick Sale.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditAsync(ProductInput edit)
    {
        var product = await db.Products.FindAsync(edit.Id);
        if (product is null) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["Message"] = "Please use a product name and a price from 0 to 99999.99 with at most two decimal places.";
            return RedirectToPage();
        }
        product.Name = edit.Name.Trim();
        product.Price = edit.Price;
        product.IsActive = edit.IsActive;
        await db.SaveChangesAsync();
        TempData["Message"] = "Product saved.";
        return RedirectToPage();
    }

    public class ProductInput : IValidatableObject
    {
        public int Id { get; set; }
        [Required, StringLength(80)] public string Name { get; set; } = "";
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired, Range(0, 99999.99)] public decimal Price { get; set; }
        public bool IsActive { get; set; } = true;
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Price != decimal.Round(Price, 2))
                yield return new ValidationResult("Use at most two decimal places.", [nameof(Price)]);
        }
    }
}
