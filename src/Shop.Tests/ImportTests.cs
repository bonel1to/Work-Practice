using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Models;
using Shop.App.Services;

namespace Shop.Tests;

public class ImportTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly ImportService _import;
    private readonly string _tempFile;

    public ImportTests()
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _db = new AppDbContext(options);
        _import = new ImportService(_db);
        _db.CategoryDiscounts.Add(new() { Category = "Посуда", DiscountPercent = 5 });
        _db.SaveChanges();

        // Создаём тестовый Excel-файл с порченными строками
        _tempFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Каталог");

        ws.Cell(1, 1).Value = "Вариант 14 · Магазин — каталог товаров";
        ws.Cell(3, 1).Value = "Артикул";
        ws.Cell(3, 2).Value = "Название";
        ws.Cell(3, 3).Value = "Категория";
        ws.Cell(3, 4).Value = "Цена, ₽";
        ws.Cell(3, 5).Value = "Остаток";
        ws.Cell(3, 6).Value = "Вес, г";
        ws.Cell(3, 7).Value = "Хиты продаж";

        // Корректная строка
        ws.Cell(4, 1).Value = "TG-9001"; ws.Cell(4, 2).Value = "Тестовый товар";
        ws.Cell(4, 3).Value = "Посуда"; ws.Cell(4, 4).Value = 500.0; ws.Cell(4, 5).Value = 10.0;
        ws.Cell(4, 6).Value = 100.0; ws.Cell(4, 7).Value = 5.0;

        // Опечатка в цене (> 50 000)
        ws.Cell(5, 1).Value = "TG-9002"; ws.Cell(5, 2).Value = "Дорогой товар";
        ws.Cell(5, 3).Value = "Посуда"; ws.Cell(5, 4).Value = 99990.0; ws.Cell(5, 5).Value = 5.0;
        ws.Cell(5, 6).Value = 100.0; ws.Cell(5, 7).Value = 1.0;

        // Отрицательный остаток
        ws.Cell(6, 1).Value = "TG-9003"; ws.Cell(6, 2).Value = "Минус остаток";
        ws.Cell(6, 3).Value = "Посуда"; ws.Cell(6, 4).Value = 100.0; ws.Cell(6, 5).Value = -3.0;
        ws.Cell(6, 6).Value = 100.0; ws.Cell(6, 7).Value = 1.0;

        // Дубль артикула (TG-9001 повторяется)
        ws.Cell(7, 1).Value = "TG-9001"; ws.Cell(7, 2).Value = "Дубль";
        ws.Cell(7, 3).Value = "Посуда"; ws.Cell(7, 4).Value = 200.0; ws.Cell(7, 5).Value = 5.0;
        ws.Cell(7, 6).Value = 100.0; ws.Cell(7, 7).Value = 1.0;

        wb.SaveAs(_tempFile);
    }

    [Fact]
    public async Task Import_rejects_bad_rows_and_accepts_good_ones()
    {
        var result = await _import.ImportCatalogAsync(_tempFile);

        // Принята только 1 корректная строка (TG-9001)
        Assert.Equal(1, result.Accepted);
        // Отклонены 3 строки: опечатка цены, отрицательный остаток, дубль артикула внутри файла
        Assert.Equal(3, result.Rejected);
        Assert.Equal(3, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.Reason.Contains("опечатка"));
        Assert.Contains(result.Errors, e => e.Reason.Contains("отрицательным"));
        Assert.Contains(result.Errors, e => e.Reason.Contains("Дубль"));
    }

    [Fact]
    public async Task Import_detects_duplicate_sku()
    {
        // Сначала добавим TG-9001 в БД
        _db.Products.Add(new Product
        {
            Sku = "TG-9001", Name = "Уже есть", Category = "Посуда",
            Price = 100, Stock = 5, Weight = 100, Hits = 1
        });
        _db.SaveChanges();

        var result = await _import.ImportCatalogAsync(_tempFile);

        // Теперь TG-9001 (строка 4) тоже будет отклонён как дубль
        Assert.Equal(0, result.Accepted);
        Assert.Equal(4, result.Rejected);
        Assert.Contains(result.Errors, e => e.Reason.Contains("Дубль"));
    }

    [Theory]
    [InlineData(4, "текст")]
    [InlineData(4, "50000")]
    [InlineData(5, "1.5")]
    [InlineData(6, "0")]
    [InlineData(3, "Нет такой категории")]
    [InlineData(1, "TG-abc")]
    public async Task RejectsInvalidField(int column, string value)
    {
        using (var wb = new XLWorkbook(_tempFile))
        {
            var cell = wb.Worksheet(1).Cell(4, column);
            if (column >= 4 && value != "текст") cell.Value = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            else cell.Value = value;
            wb.Save();
        }
        var result = await _import.ImportCatalogAsync(_tempFile);
        Assert.Contains(result.Errors, e => e.Row == 4);
    }

    public void Dispose()
    {
        _db.Dispose();
        if (File.Exists(_tempFile)) File.Delete(_tempFile);
    }
}
