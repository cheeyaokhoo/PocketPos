using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using PocketPos.Data;
using PocketPos.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(builder.Configuration["PocketPos:KeyDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));
builder.Services.AddDbContext<PocketPosContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("PocketPos") ?? "Data Source=pocketpos.db"));
builder.Services.AddScoped<PosService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<PocketPosContext>();
    database.Database.Migrate();
    await SeedData.InitializeAsync(database);
}

app.Run();
