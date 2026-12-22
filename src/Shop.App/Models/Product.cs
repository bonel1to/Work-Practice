namespace Shop.App.Models;

public class Product
{
    public string Sku { get; set; } = string.Empty;      // TG-####
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public int Weight { get; set; }
    public int Hits { get; set; }
}
