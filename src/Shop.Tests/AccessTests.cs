using System.Net;
using Shop.App.Services;
using Shop.App.Models;

namespace Shop.Tests;

public class AccessTests
{
    [Theory]
    [InlineData("127.0.0.1", null, 0, "Администратор")]
    [InlineData("::1", null, 0, "Администратор")]
    [InlineData("192.168.4.25", "Клиент", 23, "Клиент")]
    [InlineData("192.168.4.25", "Клиент", 24, "Запрещён")]
    [InlineData("192.168.4.47", "Запрещён", 0, "Запрещён")]
    [InlineData("10.0.0.1", null, 0, "Запрещён")]
    public void ChecksRoleAndExpiry(string ip, string? role, int age, string expected)
    {
        var now = DateTime.UtcNow;
        var record = role == null ? null : new IpAccessRecord {
            Ip = ip, Role = role, GrantedAt = now.AddHours(-age), TtlHours = 24 };
        Assert.Equal(expected, AccessMiddleware.Role(IPAddress.Parse(ip), record, now));
    }
}
