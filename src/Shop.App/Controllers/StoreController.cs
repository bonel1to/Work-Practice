using Microsoft.AspNetCore.Mvc;
using Shop.App.Services;

namespace Shop.App.Controllers;

public class StoreController(ICatalogService catalog) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index() => View(await catalog.GetCatalogAsync());

    [HttpGet("/import")]
    public IActionResult Import() => View();
}
