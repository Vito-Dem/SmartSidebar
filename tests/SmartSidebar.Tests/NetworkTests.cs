using System.Net;
using System.Net.Sockets;
using SmartSidebar.Core;

public class NetworkTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void SeesLocalServers(string address)
    {
        var l = new TcpListener(IPAddress.Parse(address), 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        Assert.Contains((port, Environment.ProcessId), Native.TcpListeners());
        Assert.True(DevSources.TcpOpen(port));
        l.Stop();
        Assert.False(DevSources.TcpOpen(port));
    }
}
