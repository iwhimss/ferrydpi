using System.IO.Compression;
using System.Net;
using Ferrydpi.Core.Diagnostics;
using Ferrydpi.Core.Logging;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Settings;

namespace Ferrydpi.Core.Tests.Infrastructure;

internal sealed class StubHandler(Func<HttpRequestMessage, string> respond) : HttpMessageHandler
{
    public List<Uri> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(respond(request)) });
    }
}

public class NetworkAndReportTests
{
    private static StubHandler Ripe() => new(r => r.RequestUri!.AbsolutePath.Contains("whats-my-ip")
        ? """{"data":{"ip":"85.105.1.2"}}"""
        : """{"data":{"asns":["9121"],"prefix":"85.105.0.0/16"}}""");

    [Fact]
    public async Task Resolves_operator_and_caches_without_ip()
    {
        using var dir = new TempDir();
        var handler = Ripe();
        var settings = new SettingsStore(dir.File("settings.json"));
        using var resolver = new AsnResolver(new HttpClient(handler), settings, new OperatorCatalog(), dir.File("asn.json"), watchNetwork: false);

        var info = await resolver.ResolveAsync();
        await resolver.ResolveAsync();

        Assert.Equal("Türk Telekom", info!.DisplayName);
        Assert.Equal("ttnet", info.Operator!.Tag);
        Assert.Equal(2, handler.Requests.Count); // second call served from cache
        Assert.DoesNotContain("85.105", File.ReadAllText(dir.File("asn.json")));
    }

    [Fact]
    public async Task No_request_when_lookup_is_disabled()
    {
        using var dir = new TempDir();
        var handler = Ripe();
        var settings = new SettingsStore(dir.File("settings.json"));
        settings.Update(s => s.AllowAsnLookup = false);
        using var resolver = new AsnResolver(new HttpClient(handler), settings, new OperatorCatalog(), dir.File("asn.json"), watchNetwork: false);

        Assert.Null(await resolver.ResolveAsync());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void Unknown_asn_shows_number()
    {
        Assert.Equal("AS64500", new AsnInfo("64500", new OperatorCatalog().ByAsn("64500")).DisplayName);
    }

    [Fact]
    public void Report_contains_no_personal_data()
    {
        using var dir = new TempDir();
        Directory.CreateDirectory(dir.File("logs"));
        File.WriteAllText(dir.File("logs/ferrydpi-1.log"), "user enes on DESKTOP-XYZ9 got 85.105.1.2 from C:\\Users\\enes\\x\n");
        var masker = new LogMasker("enes", "DESKTOP-XYZ9", @"C:\Users\enes");
        var builder = new DiagnosticReportBuilder(dir.File("logs"), masker);
        var snapshot = new DiagnosticSnapshot(
            [new("Machine", "DESKTOP-XYZ9"), new("Public", "85.105.1.2"), new("Operator", "Türk Telekom (AS9121)")],
            """{"target":"162.159.135.232"}""",
            """{"language":"tr"}""");

        Assert.Contains("logs/ferrydpi-1.log", builder.PlannedContents());
        builder.Build(dir.File("report.zip"), snapshot);

        using var zip = ZipFile.OpenRead(dir.File("report.zip"));
        Assert.Equal(4, zip.Entries.Count);
        foreach (var entry in zip.Entries)
        {
            using var reader = new StreamReader(entry.Open());
            var text = reader.ReadToEnd();
            Assert.DoesNotContain("enes", text);
            Assert.DoesNotContain("DESKTOP-XYZ9", text);
            Assert.DoesNotContain("85.105.1.2", text);
            Assert.DoesNotContain("162.159.135.232", text);
        }
    }
}
