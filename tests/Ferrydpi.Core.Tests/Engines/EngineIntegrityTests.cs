using System.Security.Cryptography;
using System.Text;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Engines;

public class EngineIntegrityTests
{
    private static LockedEngine EngineWith(string content) => new()
    {
        Id = "zapret",
        Version = "test",
        Files = { new LockedFile { To = "zapret/winws.exe", Sha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))) } },
    };

    [Fact]
    public void Embedded_lock_lists_zapret_files()
    {
        var engines = EngineIntegrity.LoadEmbeddedLock();
        var zapret = Assert.Single(engines, e => e.Id == "zapret");
        Assert.Contains(zapret.Files, f => f.To == "zapret/winws.exe" && f.Sha256.Length == 64);
    }

    [Fact]
    public void Matching_file_passes()
    {
        using var dir = new TempDir();
        Directory.CreateDirectory(dir.File("zapret"));
        File.WriteAllText(dir.File("zapret/winws.exe"), "binary");

        var result = new EngineIntegrity(dir.Path, [EngineWith("binary")]).Verify("zapret");

        Assert.True(result.IsOk);
    }

    [Fact]
    public void Changed_byte_is_rejected()
    {
        using var dir = new TempDir();
        Directory.CreateDirectory(dir.File("zapret"));
        File.WriteAllText(dir.File("zapret/winws.exe"), "binarY");

        var result = new EngineIntegrity(dir.Path, [EngineWith("binary")]).Verify("zapret");

        Assert.Equal(IntegrityProblem.HashMismatch, Assert.Single(result.Issues).Problem);
    }

    [Fact]
    public void Missing_file_is_reported_as_possible_antivirus()
    {
        using var dir = new TempDir();
        var result = new EngineIntegrity(dir.Path, [EngineWith("binary")]).Verify("zapret");

        Assert.Equal(IntegrityProblem.Missing, Assert.Single(result.Issues).Problem);
        Assert.True(result.LooksLikeAntivirus);
    }
}
