using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.App.Data;

namespace Shop.App.Controllers;

public record BasketLine(string Sku, string Name, int Qty, decimal Price, int Discount, int Stock)
{
    public decimal Amount => Math.Round(Qty * Price * (100 - Discount) / 100m, 2, MidpointRounding.AwayFromZero);
}
public record Purchase(int Id, DateTime Created, string State, decimal Total, string Ip, string Items);
public record Quantity(int Qty);

[ApiController, Route("api/client")]
public class CheckoutController(AppDbContext db) : ControllerBase
{
    private Guid Owner => (Guid)HttpContext.Items["owner"]!;
    private Task<List<BasketLine>> Lines() => db.Database.SqlQuery<BasketLine>($"""
        SELECT c.sku AS "Sku", p."Name", c.qty AS "Qty", p."Price",
            coalesce(d."DiscountPercent",0) AS "Discount", p."Stock"
        FROM cart_lines c JOIN "Products" p ON p."Sku"=c.sku
        LEFT JOIN "CategoryDiscounts" d ON d."Category"=p."Category"
        WHERE c.owner_id={Owner} ORDER BY c.sku
        """).ToListAsync();

    [HttpGet("cart")]
    public async Task<IActionResult> Cart()
    {
        var lines = await Lines();
        return Ok(new { lines, total = lines.Sum(x => x.Amount) });
    }

    [HttpPut("cart/{sku}")]
    public async Task<IActionResult> Set(string sku, Quantity body)
    {
        if (body.Qty is < 0 or > 9999) return BadRequest(new { error = "Недопустимое количество" });
        if (body.Qty == 0)
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM cart_lines WHERE owner_id={Owner} AND sku={sku}");
        else if (await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO cart_lines(owner_id,sku,qty)
            SELECT {Owner}, "Sku", {body.Qty} FROM "Products" WHERE "Sku"={sku} AND "Stock">={body.Qty}
            ON CONFLICT(owner_id,sku) DO UPDATE SET qty=excluded.qty
            """) == 0) return Conflict(new { error = "Товара недостаточно" });
        return await Cart();
    }

    [HttpPost("orders")]
    public async Task<IActionResult> Checkout()
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        // Фиксируем состав корзины и цены на время заказа. Один порядок блокировок для всех покупателей.
        var keys = await db.Database.SqlQuery<string>($"""
            SELECT c.sku AS "Value" FROM cart_lines c JOIN "Products" p ON p."Sku"=c.sku
            WHERE c.owner_id={Owner} ORDER BY c.sku FOR UPDATE OF c,p
            """).ToListAsync();
        if (keys.Count == 0) return Conflict(new { error = "Корзина пуста" });
        var lines = await Lines();
        if (!keys.SequenceEqual(lines.Select(x => x.Sku)))
            return Conflict(new { error = "Корзина изменилась. Обновите страницу" });
        var total = lines.Sum(x => x.Amount);
        var ip = (string)HttpContext.Items["ip"]!;
        var ids = await db.Database.SqlQuery<int>($"""
            INSERT INTO purchases(owner_id,ip,total) VALUES ({Owner},{ip},{total}) RETURNING id AS "Value"
            """).ToListAsync();
        var id = ids.Single();
        foreach (var line in lines)
        {
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "Products" SET "Stock"="Stock"-{line.Qty}
                WHERE "Sku"={line.Sku} AND "Stock">={line.Qty}
                """);
            if (changed != 1) return Conflict(new { error = $"Недостаточно товара {line.Sku}" });
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO purchase_lines VALUES ({id},{line.Sku},{line.Qty},{line.Price},{line.Discount})
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM cart_lines WHERE owner_id={Owner} AND sku={line.Sku}");
        }
        await tx.CommitAsync();
        return Ok(new { id, total });
    }

    [HttpGet("orders")]
    public Task<List<Purchase>> Mine() => Orders(db, Owner);

    internal static Task<List<Purchase>> Orders(AppDbContext db, Guid? owner) =>
        db.Database.SqlQuery<Purchase>($"""
            SELECT p.id AS "Id",p.created AS "Created",p.state AS "State",p.total AS "Total",p.ip AS "Ip",
              string_agg(l.sku || ' × ' || l.qty, ', ' ORDER BY l.sku) AS "Items"
            FROM purchases p JOIN purchase_lines l ON l.purchase_id=p.id
            WHERE {owner == null} OR p.owner_id={owner.GetValueOrDefault()}
            GROUP BY p.id ORDER BY p.id DESC
            """).ToListAsync();
}
