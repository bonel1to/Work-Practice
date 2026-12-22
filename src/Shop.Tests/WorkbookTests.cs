using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shop.App.Data;
using Shop.App.Services;

namespace Shop.Tests;

public class WorkbookTests
{
    [Fact]
    public async Task OriginalWorkbookReportsActualRowsAndDoesNotDuplicateProducts()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
        using var db = new AppDbContext(options);
        var service = new ImportService(db);
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "sample.xlsx"));
        var report = await service.ImportWorkbookAsync(file);
        Assert.Equal(30, report["Каталог"].Accepted);
        Assert.Equal(new[] {35,36,37}, report["Каталог"].Errors.Select(e => e.Row));
        Assert.Equal(6, report["Скидки"].Accepted);
        Assert.Equal(4, report["IP-доступ"].Accepted);
        file.Position = 0;
        var again = await service.ImportWorkbookAsync(file);
        Assert.Equal(0, again["Каталог"].Accepted);
        Assert.Equal(30, await db.Products.CountAsync());
    }
}
