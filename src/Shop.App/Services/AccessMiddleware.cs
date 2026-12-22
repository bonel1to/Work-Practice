using System.Net;
using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Models;

namespace Shop.App.Services;

public class AccessMiddleware(RequestDelegate next)
{
    public static string Role(IPAddress? remote, IpAccessRecord? record, DateTime now)
    {
        if (remote?.IsIPv4MappedToIPv6 == true) remote = remote.MapToIPv4();
        if (remote == null) return "Запрещён";
        if (remote.Equals(IPAddress.Loopback) || remote.Equals(IPAddress.IPv6Loopback)) return "Администратор";
        if (record == null || record.Ip != remote.ToString()) return "Запрещён";
        if (record.TtlHours is int hours && (now - record.GrantedAt).TotalHours >= hours) return "Запрещён";
        return record.Role is "Клиент" or "Администратор" ? record.Role : "Запрещён";
    }

    public async Task InvokeAsync(HttpContext ctx, AppDbContext db)
    {
        var remote = ctx.Connection.RemoteIpAddress;
        if (remote?.IsIPv4MappedToIPv6 == true) remote = remote.MapToIPv4();
        var ip = remote?.ToString() ?? "unknown";
        var role = Role(remote, await db.IpAccessRecords.FindAsync(ip), DateTime.UtcNow);
        var path = ctx.Request.Path;
        var admin = role == "Администратор";
        var onlyAdmin = path.StartsWithSegments("/api/admin") || path.StartsWithSegments("/admin")
            || path.StartsWithSegments("/import");
        var status = 500;
        try
        {
            if (role == "Запрещён" || (onlyAdmin && !admin) ||
                (ctx.Request.Method != "GET" && ctx.Request.Headers["Sec-Fetch-Site"] == "cross-site"))
            {
                ctx.Response.StatusCode = 403;
                await ctx.Response.WriteAsJsonAsync(new { error = "Доступ запрещён" });
            }
            else
            {
                if (!Guid.TryParse(ctx.Request.Cookies["shop-session"], out var session))
                {
                    session = Guid.NewGuid();
                    ctx.Response.Cookies.Append("shop-session", session.ToString(),
                        new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = ctx.Request.IsHttps });
                }
                ctx.Items["owner"] = session;
                ctx.Items["admin"] = admin;
                ctx.Items["ip"] = ip;
                await next(ctx);
            }
            status = ctx.Response.StatusCode;
        }
        finally
        {
            var action = ctx.Request.Method + " " + path.Value;
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO audit(ip,action,status,role_name) VALUES ({ip},{action},{status},{role})");
        }
    }
}
