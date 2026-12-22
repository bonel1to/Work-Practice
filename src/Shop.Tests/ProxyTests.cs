using System.Net;
using Shop.App.Services;

namespace Shop.Tests;

public class ProxyTests
{
    [Theory]
    [InlineData("172.29.114.10", "client", "192.168.4.25", false)]
    [InlineData("::ffff:172.29.114.10", "client", "192.168.4.25", false)]
    [InlineData("172.29.114.10", "local", "127.0.0.1", false)]
    [InlineData("172.29.114.10", "blocked", "192.168.4.25", true)]
    [InlineData("172.29.114.10", "client", "127.0.0.1", true)]
    [InlineData("172.29.114.10", "client", "127.0.0.1, 192.168.4.25", true)]
    [InlineData("192.168.4.25", "local", "127.0.0.1", true)]
    public void OnlyConfiguredProxyIsTrusted(string peer,string channel,string ip,bool denied)
    {
        var result = AccessMiddleware.Resolve(IPAddress.Parse(peer),"172.29.114.10",ip,channel);
        Assert.Equal(denied,result.Denied);
        if (!denied) Assert.Equal(ip,result.Address?.ToString());
    }

    [Fact]
    public void DirectModeUsesConnectionAddress()
    {
        var peer = IPAddress.Parse("192.168.4.25");
        Assert.Equal(peer,AccessMiddleware.Resolve(peer,null,"127.0.0.1","local").Address);
    }
}
