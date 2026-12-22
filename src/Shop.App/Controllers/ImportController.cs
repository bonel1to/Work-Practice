using Microsoft.AspNetCore.Mvc;
using Shop.App.Services;

namespace Shop.App.Controllers;

[ApiController]
[Route("api/admin/import")]
public class ImportController(IImportService service) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(5_000_000)]
    public async Task<IActionResult> Upload([FromForm] IFormFile file)
    {
        if (file.Length == 0 || !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "Выберите непустой файл .xlsx" });
        try
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            stream.Position = 0;
            return Ok(await service.ImportWorkbookAsync(stream));
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or FormatException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        {
            return BadRequest(new { error = "Проверьте формат книги, названия листов и заголовки" });
        }
    }
}
