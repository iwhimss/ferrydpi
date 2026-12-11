using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Engines;

public class CustomProfileTests
{
    [Fact]
    public void Domains_are_normalized_and_bad_lines_reported_by_line()
    {
        var check = EntryValidator.Hosts("Example.COM\n*.games.example.org\n\n# comment\nbücher.de\nnot a domain\nexample.com\n-bad-.com\n1.2.3.4\nlocalhost");

        Assert.Equal(["example.com", "games.example.org", "xn--bcher-kva.de"], check.Valid);
        Assert.Equal([(6, EntryProblem.Invalid), (7, EntryProblem.Duplicate), (8, EntryProblem.Invalid), (9, EntryProblem.Invalid), (10, EntryProblem.Invalid)],
            check.Errors.Select(e => (e.Line, e.Problem)));
    }

    [Fact]
    public void Cidrs_accept_addresses_and_ranges_only()
    {
        var check = EntryValidator.Cidrs("203.0.113.0/24\n2001:db8::/32\n198.51.100.7\n10.0.0.0/33\n--wf-tcp=1");
        Assert.Equal(3, check.Valid.Count);
        Assert.Equal([4, 5], check.Errors.Select(e => e.Line));
    }

    [Fact]
    public void Export_and_import_round_trip()
    {
        var profile = ProfileStore.CreateCustom(null, new LocalizedText { Tr = "Oyunum", En = "Oyunum" }, ["example.com"], ["203.0.113.0/24"]);
        var (name, hosts, ipsets) = ProfileImportExport.Import(ProfileImportExport.Export(profile));

        Assert.Equal("Oyunum", name.Tr);
        Assert.Equal(["example.com"], hosts.Valid);
        Assert.Equal(["203.0.113.0/24"], ipsets.Valid);
    }

    [Theory]
    [InlineData("""{"format":"ferrydpi-profile","version":1,"name":{"en":"X"},"hosts":["a.com"],"args":["--wf-tcp=1"]}""")]
    [InlineData("""{"format":"ferrydpi-profile","version":1,"name":{"en":"X"},"hosts":["a.com"],"traffic":{"tcpPorts":[1]}}""")]
    [InlineData("""{"format":"other","version":1,"name":{"en":"X"},"hosts":["a.com"]}""")]
    [InlineData("""{"format":"ferrydpi-profile","version":2,"name":{"en":"X"},"hosts":["a.com"]}""")]
    [InlineData("""{"format":"ferrydpi-profile","version":1,"name":{"en":"X"},"hosts":[1]}""")]
    [InlineData("""{"format":"ferrydpi-profile","version":1,"name":{"en":"X"},"hosts":[]}""")]
    [InlineData("not json")]
    public void Import_rejects_anything_but_plain_data(string json) =>
        Assert.Throws<InvalidDataException>(() => ProfileImportExport.Import(json));

    [Fact]
    public void Custom_profiles_are_saved_reloaded_and_rebuilt_from_data_only()
    {
        using var dir = new TempDir();
        var store = new ProfileStore(dir.Path);
        var profile = ProfileStore.CreateCustom(null, new LocalizedText { Tr = "Site", En = "Site" }, ["example.com", "example.org"], []);
        store.SaveCustom(profile);

        // Someone edits the file to add engine settings: only the checked lists survive.
        var path = Path.Combine(dir.Path, profile.Id + ".json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"tcpPorts\": [", "\"tcpPorts\": [1, ").Replace("example.org", "bad domain"));
        var reloaded = new ProfileStore(dir.Path).Get(profile.Id);

        Assert.False(reloaded.BuiltIn);
        Assert.Equal(["example.com"], reloaded.Hosts);
        Assert.Equal([80, 443], reloaded.Traffic.TcpPorts);
        Assert.Equal("https://example.com/", reloaded.Tests.HttpsUrl);
        Assert.NotNull(store.Find("discord"));

        store.DeleteCustom(profile.Id);
        Assert.Null(store.Find(profile.Id));
        store.DeleteCustom("discord"); // built-in: ignored
        Assert.NotNull(store.Find("discord"));
    }
}
