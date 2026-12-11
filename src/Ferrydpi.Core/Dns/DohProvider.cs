using System.Net;
using System.Text.Json;
using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Dns;

/// <summary>A DNS-over-HTTPS service. Bootstrap addresses let Ferrydpi reach it without asking the (possibly poisoned) system DNS.</summary>
public sealed class DohProvider
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>RFC 8484 endpoint (POST application/dns-message).</summary>
    public string Template { get; set; } = string.Empty;

    public List<string> Bootstrap { get; set; } = new();

    public Uri Uri => new(Template);

    public IEnumerable<IPAddress> BootstrapAddresses => Bootstrap.Select(IPAddress.Parse);

    public const string DefaultId = "cloudflare";
    public const string FallbackId = "quad9";

    private static readonly Lazy<IReadOnlyList<DohProvider>> Embedded = new(() =>
    {
        using var s = typeof(DohProvider).Assembly.GetManifestResourceStream("Ferrydpi.Core.dns.providers.json")!;
        var list = JsonSerializer.Deserialize<List<DohProvider>>(s, AtomicFile.JsonOptions) ?? [];
        foreach (var p in list)
        {
            if (p.Uri.Scheme != Uri.UriSchemeHttps || p.Bootstrap.Count == 0) throw new InvalidDataException($"Bad DoH provider {p.Id}");
            _ = p.BootstrapAddresses.ToList();
        }

        return list;
    });

    public static IReadOnlyList<DohProvider> All => Embedded.Value;

    public static DohProvider Get(string id) => All.FirstOrDefault(p => p.Id == id) ?? All.First(p => p.Id == DefaultId);

    /// <summary>The chosen provider first, then the fallback (never the same twice).</summary>
    public static IReadOnlyList<DohProvider> Chain(string? id)
    {
        var first = Get(id ?? DefaultId);
        var second = Get(first.Id == FallbackId ? DefaultId : FallbackId);
        return [first, second];
    }
}
