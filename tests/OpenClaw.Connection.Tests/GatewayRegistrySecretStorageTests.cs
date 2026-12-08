using OpenClaw.TestSupport;

namespace OpenClaw.Connection.Tests;

public sealed class GatewayRegistrySecretStorageTests
{
    [Fact]
    public void GatewayTokens_AreEncryptedAtRestOnWindowsAndRoundTrip()
    {
        using var temp = new TempDirectory();
        var registry = new GatewayRegistry(temp.Path);
        registry.AddOrUpdate(new() { Id = "a", Url = "wss://a.example", SharedGatewayToken = "shared-secret-value", BootstrapToken = "bootstrap-secret-value" });
        registry.Save();

        var json = File.ReadAllText(Path.Combine(temp.Path, "gateways.json"));
        if (OperatingSystem.IsWindows())
        {
            Assert.DoesNotContain("shared-secret-value", json);
            Assert.DoesNotContain("bootstrap-secret-value", json);
            Assert.Contains(DpapiProtectedStringJsonConverter.Prefix, json);
        }

        var reloaded = new GatewayRegistry(temp.Path);
        reloaded.Load();
        var record = Assert.Single(reloaded.GetAll());
        Assert.Equal("shared-secret-value", record.SharedGatewayToken);
        Assert.Equal("bootstrap-secret-value", record.BootstrapToken);
    }

    [Fact]
    public void LegacyPlaintextRegistry_LoadsAndIsReencryptedOnSave()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "gateways.json");
        File.WriteAllText(path,
            """
            {"gateways":[{"id":"a","url":"wss://a.example","sharedGatewayToken":"legacy-plain","sshTunnel":{"user":"owner","host":"server","remotePort":18789,"localPort":18789}}],"activeId":"a"}
            """);

        var registry = new GatewayRegistry(temp.Path);
        registry.Load();
        var record = Assert.Single(registry.GetAll());
        Assert.Equal("legacy-plain", record.SharedGatewayToken);
        // Records saved before the forward target existed keep the server-loopback target.
        Assert.Equal("127.0.0.1", record.SshTunnel?.RemoteHost);

        registry.Save();
        if (OperatingSystem.IsWindows())
            Assert.DoesNotContain("legacy-plain", File.ReadAllText(path));
    }

    [Fact]
    public void SshTunnelRemoteHost_RoundTrips()
    {
        using var temp = new TempDirectory();
        var registry = new GatewayRegistry(temp.Path);
        registry.AddOrUpdate(new()
        {
            Id = "a",
            Url = "ws://localhost:18789",
            SshTunnel = new SshTunnelConfig("owner", "server", 18789, 18789, RemoteHost: "10.200.0.20"),
        });
        registry.Save();

        var reloaded = new GatewayRegistry(temp.Path);
        reloaded.Load();
        Assert.Equal("10.200.0.20", Assert.Single(reloaded.GetAll()).SshTunnel?.RemoteHost);
    }
}
