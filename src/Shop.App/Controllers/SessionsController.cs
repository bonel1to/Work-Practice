using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.App.Data;

namespace Shop.App.Controllers;

public record BrowserSession(long Number, string Ip, string Role, DateTime FirstSeen,
    DateTime LastSeen, bool Current);

[ApiController, Route("api/admin/sessions")]
public class SessionsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<List<BrowserSession>> List()
    {
        var owner = (Guid)HttpContext.Items["owner"]!;
        return db.Database.SqlQuery<BrowserSession>($"""
            SELECT id AS "Number", ip AS "Ip", role_name AS "Role",
                   first_seen AS "FirstSeen", last_seen AS "LastSeen", owner_id={owner} AS "Current"
            FROM browser_sessions
            WHERE last_seen >= now() - interval '24 hours'
            ORDER BY last_seen DESC LIMIT 200
            """).ToListAsync();
    }
}
