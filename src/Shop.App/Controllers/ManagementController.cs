using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.App.Data;

namespace Shop.App.Controllers;

public record Binding(string Ip, string Role, int Hours, string Device);
public record PriceChange(decimal Price);
public record Decision(string State);
public record Entry(DateTime Created,string Ip,string Action,int Status,string Role);
public record Visit(string Ip,DateTime LastSeen,long Requests);

[ApiController, Route("api/admin")]
public class ManagementController(AppDbContext db) : ControllerBase
{
    [HttpGet("orders")]
    public Task<List<Purchase>> Orders() => CheckoutController.Orders(db, null);

    [HttpPut("orders/{id:int}")]
    public async Task<IActionResult> Change(int id, Decision body)
    {
        if (body.State is not ("Paid" or "Cancelled")) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync();
        if (await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE purchases SET state={body.State} WHERE id={id} AND state='New'") != 1)
            return Conflict(new { error = "Заказ уже обработан или отсутствует" });
        if (body.State == "Cancelled")
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "Products" p SET "Stock"=p."Stock"+l.qty FROM purchase_lines l
                WHERE l.purchase_id={id} AND p."Sku"=l.sku
                """);
        await tx.CommitAsync();
        return Ok();
    }

    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue() => Ok(new {
        revenue = await db.Database.SqlQueryRaw<decimal>("""SELECT coalesce(sum(total),0) AS "Value" FROM purchases WHERE state='Paid' """).SingleAsync()
    });

    [HttpPut("prices/{sku}")]
    public async Task<IActionResult> Price(string sku, PriceChange body)
    {
        if (body.Price is <= 0 or >= 50000 || decimal.Round(body.Price,2) != body.Price)
            return BadRequest(new { error = "Цена от 0,01 до 49 999,99 ₽" });
        var product = await db.Products.FindAsync(sku);
        if (product == null) return NotFound();
        product.Price = body.Price;
        await db.SaveChangesAsync();
        return Ok();
    }

    [HttpGet("access")]
    public async Task<IActionResult> Access() => Ok(new {
        rules = await db.IpAccessRecords.OrderBy(x => x.Ip).ToListAsync(),
        visits = await db.Database.SqlQueryRaw<Visit>("""
            SELECT ip AS "Ip",max(created) AS "LastSeen",count(*) AS "Requests"
            FROM audit WHERE created > now()-interval '24 hours' GROUP BY ip ORDER BY max(created) DESC
            """).ToListAsync()
    });

    [HttpPut("access")]
    public async Task<IActionResult> Save(Binding body)
    {
        if (!System.Net.IPAddress.TryParse(body.Ip,out var addr) || addr.ToString()!=body.Ip ||
            body.Ip.Contains(':') || System.Net.IPAddress.IsLoopback(addr) ||
            body.Hours is < 1 or > 8760 || body.Role is not ("Клиент" or "Запрещён"))
            return BadRequest(new { error = "Проверьте IPv4, роль и срок доступа" });
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "IpAccessRecords" ("Ip","Device","Role","TtlHours","GrantedAt")
            VALUES ({body.Ip},{body.Device},{body.Role},{body.Hours},now())
            ON CONFLICT ("Ip") DO UPDATE SET "Role"=excluded."Role","Device"=excluded."Device",
              "GrantedAt"=now(),"TtlHours"=excluded."TtlHours"
            """);
        return Ok();
    }

    [HttpDelete("access/{ip}")]
    public async Task<IActionResult> Remove(string ip)
    {
        if (ip == "127.0.0.1") return BadRequest();
        await db.IpAccessRecords.Where(x => x.Ip == ip).ExecuteDeleteAsync();
        return Ok();
    }

    [HttpGet("audit")]
    public Task<List<Entry>> Audit(string? ip, int? status) =>
        db.Database.SqlQuery<Entry>($"""
            SELECT created AS "Created",ip AS "Ip",action AS "Action",status AS "Status",role_name AS "Role"
            FROM audit WHERE ({string.IsNullOrEmpty(ip)} OR ip={ip ?? ""})
              AND ({status == null} OR status={status.GetValueOrDefault()})
            ORDER BY id DESC LIMIT 200
            """).ToListAsync();
}
