using Microsoft.AspNetCore.Mvc;

namespace Shop.App.Controllers;

public class PagesController : Controller
{
    [HttpGet("/basket")]
    public IActionResult Basket() => View();

    [HttpGet("/admin")]
    public IActionResult Admin() => View();
}
