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
    [BindProperty] public ProductInput NewProduct { get; set; } = new();
    public async Task OnGetAsync() => Products=await db.Products.OrderByDescending(x=>x.IsActive).ThenBy(x=>x.Name).ToListAsync();
    public async Task<IActionResult> OnPostAddAsync()
    { if(!ModelState.IsValid) { await OnGetAsync(); return Page(); } db.Products.Add(new Product { Name=NewProduct.Name.Trim(), Price=NewProduct.Price }); await db.SaveChangesAsync(); TempData["Message"]="Product added to Quick Sale."; return RedirectToPage(); }
    public async Task<IActionResult> OnPostEditAsync(ProductInput edit)
    { var product=await db.Products.FindAsync(edit.Id); if(product is null) return NotFound(); if(!TryValidateModel(edit,"edit")) { TempData["Message"]="Please use a product name and a valid non-negative price."; return RedirectToPage(); } product.Name=edit.Name.Trim();product.Price=edit.Price;product.IsActive=edit.IsActive;await db.SaveChangesAsync();TempData["Message"]="Product saved.";return RedirectToPage(); }
    public class ProductInput { public int Id {get;set;} [Required,StringLength(80)] public string Name {get;set;}=""; [Range(0,99999.99)] public decimal Price {get;set;} public bool IsActive {get;set;}=true; }
}
