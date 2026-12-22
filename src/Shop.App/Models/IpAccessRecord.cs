namespace Shop.App.Models;

public class IpAccessRecord
{
    public string Ip { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty; // Administrator, Client, Blocked
    public string Device { get; set; } = string.Empty;
    public string? Comment { get; set; }
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;
    public int? TtlHours { get; set; }
}
