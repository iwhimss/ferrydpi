using Ferrydpi.Core.Dns;
using Ferrydpi.Core.Platform;

namespace Ferrydpi.Core.Tests.GameCompat;

public class DefenderHistoryTests
{
    private sealed class Runner(int code, string output) : ICommandRunner
    {
        public List<string> Args { get; } = new();

        public (int ExitCode, string Output) Run(string fileName, IReadOnlyList<string> arguments)
        {
            Args.Add(fileName + " " + string.Join(' ', arguments));
            return (code, output);
        }
    }

    [Fact]
    public void Quarantine_of_an_engine_file_is_recognized_read_only()
    {
        var runner = new Runner(0, "file:_C:\\Users\\x\\Downloads\\other.exe\r\nfile:_C:\\Ferrydpi\\engines\\zapret\\winws.exe\r\n");
        var defender = new DefenderHistory(runner);

        Assert.True(defender.QuarantinedIn("C:\\Ferrydpi\\engines"));
        Assert.False(defender.QuarantinedIn("C:\\Ferrydpi\\data"));
        Assert.All(runner.Args, a => Assert.Contains("Get-MpThreatDetection", a)); // only reads history
        Assert.DoesNotContain(runner.Args, a => a.Contains("Add-MpPreference") || a.Contains("Set-MpPreference"));
    }

    [Fact]
    public void No_history_or_a_failing_query_means_not_quarantined()
    {
        Assert.False(new DefenderHistory(new Runner(0, string.Empty)).QuarantinedIn("C:\\Ferrydpi\\engines"));
        Assert.False(new DefenderHistory(new Runner(1, "Access denied")).QuarantinedIn("C:\\Ferrydpi\\engines"));
    }
}
