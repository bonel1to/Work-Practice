using System.Net;
using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Models;

namespace Shop.App.Services;

public class AccessMiddleware(RequestDelegate next, IConfiguration config)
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

    public static (IPAddress? Address, bool Denied) Resolve(IPAddress? peer, string? proxy,
        string forwarded, string channel)
    {
        if (peer?.IsIPv4MappedToIPv6 == true) peer = peer.MapToIPv4();
        if (string.IsNullOrEmpty(proxy)) return (peer, false);
        if (peer == null || peer.ToString() != proxy || !IPAddress.TryParse(forwarded, out var address))
            return (peer, true);
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return channel switch {
            "local" when address.Equals(IPAddress.Loopback) => (address, false),
            "client" when !IPAddress.IsLoopback(address) => (address, false),
            _ => (address, true)
        };
    }

    public async Task InvokeAsync(HttpContext ctx, AppDbContext db)
    {
        var (remote, denied) = Resolve(ctx.Connection.RemoteIpAddress, config["TrustedProxy"],
            ctx.Request.Headers["X-Forwarded-For"].ToString(), ctx.Request.Headers["X-Shop-Channel"].ToString());
        if (remote?.IsIPv4MappedToIPv6 == true) remote = remote.MapToIPv4();
        var ip = remote?.ToString() ?? "unknown";
        var role = denied ? "Запрещён" : Role(remote, await db.IpAccessRecords.FindAsync(ip), DateTime.UtcNow);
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
                // Один сеанс на cookie. В интерфейсе показываем только отдельный номер записи.
                if (!Path.HasExtension(path.Value))
                {
                    await db.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO browser_sessions(owner_id,ip,role_name) VALUES ({session},{ip},{role})
                        ON CONFLICT(owner_id) DO UPDATE SET ip=excluded.ip,
                            role_name=excluded.role_name,last_seen=now()
                        """);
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
