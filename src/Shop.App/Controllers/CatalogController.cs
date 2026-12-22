using Microsoft.AspNetCore.Mvc;
using Shop.App.Services;

namespace Shop.App.Controllers;

[ApiController]
[Route("api/client/catalog")]
public class CatalogController : ControllerBase
{
    private readonly ICatalogService _catalog;

    public CatalogController(ICatalogService catalog) => _catalog = catalog;

    [HttpGet]
    public async Task<ActionResult<List<ProductDto>>> GetCatalog()
    {
        var products = await _catalog.GetCatalogAsync();
        return Ok(products);
    }

    [HttpGet("{sku}")]
    public async Task<ActionResult<ProductDto>> GetProduct(string sku)
    {
        var product = await _catalog.GetProductAsync(sku);
        if (product == null) return NotFound();
        return Ok(product);
    }
}
