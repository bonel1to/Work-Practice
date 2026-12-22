using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Services;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Задайте ConnectionStrings__DefaultConnection по инструкции README");
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connection));
builder.Services.AddScoped<IImportService, ImportService>();
builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddControllersWithViews();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
    await DayTwoSchema.Upgrade(db);
}

app.UseMiddleware<AccessMiddleware>();
app.UseStaticFiles();
app.MapControllers();
app.Run();
