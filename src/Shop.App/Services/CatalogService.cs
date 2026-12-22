using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Models;

namespace Shop.App.Services;

public record ProductDto(string Sku, string Name, string Category, decimal Price, int Stock, int Weight, int Hits, int DiscountPercent);

public interface ICatalogService
{
    Task<List<ProductDto>> GetCatalogAsync();
    Task<ProductDto?> GetProductAsync(string sku);
}

public class CatalogService : ICatalogService
{
    private readonly AppDbContext _db;

    public CatalogService(AppDbContext db) => _db = db;

    public async Task<List<ProductDto>> GetCatalogAsync()
    {
        return await _db.Products
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .Select(p => new ProductDto(
                p.Sku, p.Name, p.Category, p.Price, p.Stock, p.Weight, p.Hits,
                _db.CategoryDiscounts.Where(d => d.Category == p.Category).Select(d => d.DiscountPercent).FirstOrDefault()))
            .ToListAsync();
    }

    public async Task<ProductDto?> GetProductAsync(string sku)
    {
        return await _db.Products
            .Where(p => p.Sku == sku)
            .Select(p => new ProductDto(
                p.Sku, p.Name, p.Category, p.Price, p.Stock, p.Weight, p.Hits,
                _db.CategoryDiscounts.Where(d => d.Category == p.Category).Select(d => d.DiscountPercent).FirstOrDefault()))
            .FirstOrDefaultAsync();
    }
}
