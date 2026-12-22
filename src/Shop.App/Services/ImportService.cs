using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Models;

namespace Shop.App.Services;

public class ImportResult
{
    public int Accepted { get; set; }
    public int Rejected { get; set; }
    public List<ImportError> Errors { get; set; } = new();
}

public class ImportError
{
    public int Row { get; set; }
    public string Field { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public interface IImportService
{
    Task<Dictionary<string, ImportResult>> ImportWorkbookAsync(Stream file);
    Task<ImportResult> ImportCatalogAsync(string filePath);
    Task<ImportResult> ImportDiscountsAsync(string filePath);
    Task<ImportResult> ImportIpAccessAsync(string filePath);
}

public class ImportService : IImportService
{
    private readonly AppDbContext _db;

    public ImportService(AppDbContext db) => _db = db;

    public async Task<Dictionary<string, ImportResult>> ImportWorkbookAsync(Stream file)
    {
        using var workbook = new XLWorkbook(file);
        await using var tx = await _db.Database.BeginTransactionAsync();
        var report = new Dictionary<string, ImportResult>
        {
            ["Скидки"] = await ImportDiscountsAsync(workbook),
            ["Каталог"] = await ImportCatalogAsync(workbook),
            ["IP-доступ"] = await ImportIpAccessAsync(workbook)
        };
        await tx.CommitAsync();
        return report;
    }

    public async Task<ImportResult> ImportCatalogAsync(string filePath)
    {
        using var wb = new XLWorkbook(filePath);
        return await ImportCatalogAsync(wb);
    }

    private async Task<ImportResult> ImportCatalogAsync(XLWorkbook wb)
    {
        var result = new ImportResult();
        var ws = wb.Worksheet("Каталог");

        bool headerSkipped = false;
        var categories = await _db.CategoryDiscounts.Select(x => x.Category).ToListAsync();
        var seenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in (ws.RangeUsed() ?? throw new InvalidDataException("Пустой лист")).RowsUsed())
        {
            int rowNum = row.FirstCell().Address.RowNumber;
            if (!headerSkipped)
            {
                var firstCell = row.Cell(1).GetString()?.Trim() ?? "";
                if (firstCell.StartsWith("Вариант"))
                {
                    continue;
                }
                if (firstCell == "Артикул")
                {
                    headerSkipped = true;
                }
                continue;
            }

            var sku = row.Cell(1).GetString()?.Trim() ?? "";
            var name = row.Cell(2).GetString()?.Trim() ?? "";
            var category = row.Cell(3).GetString()?.Trim() ?? "";
            if (sku.StartsWith("В файле есть некорректные строки") && row.CellsUsed().Count() == 1) continue;
            if (!categories.Contains(category) || string.IsNullOrWhiteSpace(name))
            {
                result.Errors.Add(new() { Row = rowNum, Field = "Категория / название", Value = category, Reason = "Проверьте название и справочник скидок" });
                result.Rejected++;
                continue;
            }
            if (!row.Cell(4).TryGetValue<decimal>(out var priceRaw)
                || !row.Cell(5).TryGetValue<decimal>(out var stockRaw) || stockRaw != decimal.Truncate(stockRaw) || stockRaw > int.MaxValue
                || !row.Cell(6).TryGetValue<int>(out var weightRaw)
                || !row.Cell(7).TryGetValue<int>(out var hitsRaw))
            {
                result.Errors.Add(new() { Row = rowNum, Field = "Цена, остаток, вес, хиты", Reason = "Проверьте числа, остаток должен быть целым" });
                result.Rejected++;
                continue;
            }

            // Валидация артикула
            if (!System.Text.RegularExpressions.Regex.IsMatch(sku, @"^TG-\d{4}$"))
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "Артикул",
                    Value = sku,
                    Reason = "Неверный формат (ожидается TG-####)"
                });
                result.Rejected++;
                continue;
            }

            // Валидация цены: > 0 и < 50 000
            if (priceRaw <= 0 || priceRaw >= 50000)
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "Цена",
                    Value = priceRaw.ToString(),
                    Reason = "Цена должна быть > 0 и < 50 000 ₽ (опечатка)"
                });
                result.Rejected++;
                continue;
            }

            // Валидация остатка: >= 0
            if (stockRaw < 0)
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "Остаток",
                    Value = stockRaw.ToString(),
                    Reason = "Остаток не может быть отрицательным"
                });
                result.Rejected++;
                continue;
            }

            // Валидация веса: > 0
            if (weightRaw <= 0)
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "Вес",
                    Value = weightRaw.ToString(),
                    Reason = "Вес должен быть > 0"
                });
                result.Rejected++;
                continue;
            }

            // Проверка дубля внутри текущего файла
            if (seenSkus.Contains(sku))
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "Артикул",
                    Value = sku,
                    Reason = "Дубль артикула внутри файла импорта"
                });
                result.Rejected++;
                continue;
            }
            seenSkus.Add(sku);

            // Проверка дубля в БД
            var existing = await _db.Products.FindAsync(sku);
            if (existing != null)
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "Артикул",
                    Value = sku,
                    Reason = "Дубль артикула (уже существует в БД)"
                });
                result.Rejected++;
                continue;
            }

            var product = new Product
            {
                Sku = sku,
                Name = name,
                Category = category,
                Price = (decimal)priceRaw,
                Stock = (int)stockRaw,
                Weight = (int)weightRaw,
                Hits = (int)hitsRaw
            };

            _db.Products.Add(product);
            result.Accepted++;
        }

        if (!headerSkipped) throw new InvalidDataException("Нет строки заголовков");
        await _db.SaveChangesAsync();
        return result;
    }

    public async Task<ImportResult> ImportDiscountsAsync(string filePath)
    {
        using var wb = new XLWorkbook(filePath);
        return await ImportDiscountsAsync(wb);
    }

    private async Task<ImportResult> ImportDiscountsAsync(XLWorkbook wb)
    {
        var result = new ImportResult();
        var ws = wb.Worksheet("Скидки");
        var seen = new HashSet<string>();

        bool headerSkipped = false;

        foreach (var row in (ws.RangeUsed() ?? throw new InvalidDataException("Пустой лист")).RowsUsed())
        {
            int rowNum = row.FirstCell().Address.RowNumber;
            if (!headerSkipped)
            {
                var firstCell = row.Cell(1).GetString()?.Trim() ?? "";
                if (firstCell.StartsWith("Вариант"))
                {
                    continue;
                }
                if (firstCell == "Категория")
                {
                    headerSkipped = true;
                }
                continue;
            }

            var category = row.Cell(1).GetString()?.Trim() ?? "";
            var valid = row.Cell(2).TryGetValue<decimal>(out var discountRaw);

            if (!valid || discountRaw != decimal.Truncate(discountRaw) || category.Length == 0 || !seen.Add(category) || discountRaw < 0 || discountRaw > 50)
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "Скидка",
                    Value = discountRaw.ToString(),
                    Reason = "Нужны уникальная категория и целая скидка 0–50%"
                });
                result.Rejected++;
                continue;
            }

            var existing = await _db.CategoryDiscounts.FindAsync(category);
            if (existing != null)
            {
                existing.DiscountPercent = (int)discountRaw;
            }
            else
            {
                _db.CategoryDiscounts.Add(new CategoryDiscount
                {
                    Category = category,
                    DiscountPercent = (int)discountRaw
                });
            }

            result.Accepted++;
        }

        if (!headerSkipped) throw new InvalidDataException("Нет строки заголовков");
        await _db.SaveChangesAsync();
        return result;
    }

    public async Task<ImportResult> ImportIpAccessAsync(string filePath)
    {
        using var wb = new XLWorkbook(filePath);
        return await ImportIpAccessAsync(wb);
    }

    private async Task<ImportResult> ImportIpAccessAsync(XLWorkbook wb)
    {
        var result = new ImportResult();
        var ws = wb.Worksheet("IP-доступ");

        bool headerSkipped = false;

        foreach (var row in (ws.RangeUsed() ?? throw new InvalidDataException("Пустой лист")).RowsUsed())
        {
            int rowNum = row.FirstCell().Address.RowNumber;
            if (!headerSkipped)
            {
                var firstCell = row.Cell(1).GetString()?.Trim() ?? "";
                if (firstCell.StartsWith("Вариант"))
                {
                    continue;
                }
                if (firstCell == "IP-адрес")
                {
                    headerSkipped = true;
                }
                continue;
            }

            var ip = row.Cell(1).GetString()?.Trim() ?? "";
            var role = row.Cell(2).GetString()?.Trim() ?? "";
            var device = row.Cell(3).GetString()?.Trim() ?? "";
            var comment = row.Cell(4).GetString()?.Trim();
            int? ttlRaw = null;
            if (row.Cell(5).GetString().Trim() is not ("" or "—" or "-"))
            {
                if (!row.Cell(5).TryGetValue<int>(out int hours) || hours is <= 0 or > 8760)
                {
                    result.Errors.Add(new() { Row = rowNum, Field = "TTL", Reason = "Допустимо от 1 до 8760 часов" });
                    result.Rejected++;
                    continue;
                }
                ttlRaw = hours;
            }

            // Валидация IPv4
            if (!System.Net.IPAddress.TryParse(ip, out var parsed) || parsed.ToString() != ip || ip.Contains(':'))
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "IP-адрес",
                    Value = ip,
                    Reason = "Неверный формат IPv4"
                });
                result.Rejected++;
                continue;
            }

            // Уникальность
            var existing = await _db.IpAccessRecords.FindAsync(ip);
            if (existing != null)
            {
                result.Errors.Add(new ImportError
                {
                    Row = rowNum,
                    Field = "IP-адрес",
                    Value = ip,
                    Reason = "Дубль IP в списке доступа"
                });
                result.Rejected++;
                continue;
            }

            _db.IpAccessRecords.Add(new IpAccessRecord
            {
                Ip = ip,
                Role = role,
                Device = device,
                Comment = comment,
                TtlHours = ttlRaw.HasValue ? (int)ttlRaw : null
            });

            result.Accepted++;
        }

        if (!headerSkipped) throw new InvalidDataException("Нет строки заголовков");
        await _db.SaveChangesAsync();
        return result;
    }
}
