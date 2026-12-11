using System.Security;
using Ferrydpi.Core.Platform;

namespace Ferrydpi.Core.Changes;

/// <summary>
/// "Start Ferrydpi in the tray when I sign in": a Task Scheduler entry for this Windows user only,
/// with the highest privileges so no UAC prompt is needed. Works for the portable version too.
/// </summary>
public sealed class ScheduledTaskChange(string appExe, string userSid) : IChange
{
    public const string KindName = "scheduled-task";

    public const string TaskName = "Ferrydpi";

    public string Kind => KindName;

    public string Key => TaskName;

    public IReadOnlyDictionary<string, string> Data { get; } = new Dictionary<string, string> { ["exe"] = appExe, ["user"] = userSid };

    public static bool IsInstalled() => SystemCommand.Run("schtasks.exe", ["/Query", "/TN", TaskName]).Succeeded;

    internal string Xml() => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Description>Ferrydpi</Description></RegistrationInfo>
          <Triggers>
            <LogonTrigger><Enabled>true</Enabled><UserId>{SecurityElement.Escape(userSid)}</UserId><Delay>PT10S</Delay></LogonTrigger>
          </Triggers>
          <Principals>
            <Principal id="Author"><UserId>{SecurityElement.Escape(userSid)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
            <Enabled>true</Enabled>
          </Settings>
          <Actions Context="Author">
            <Exec><Command>{SecurityElement.Escape(appExe)}</Command><Arguments>--tray</Arguments></Exec>
          </Actions>
        </Task>
        """;

    public Task ApplyAsync(CancellationToken cancellationToken = default)
    {
        var file = Path.Combine(Path.GetTempPath(), $"ferrydpi-task-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(file, Xml(), System.Text.Encoding.Unicode);
            var r = SystemCommand.Run("schtasks.exe", ["/Create", "/TN", TaskName, "/XML", file, "/F"]);
            if (!r.Succeeded) throw new InvalidOperationException($"schtasks create failed ({r.ExitCode}): {r.Output}");
        }
        finally
        {
            File.Delete(file);
        }

        return Task.CompletedTask;
    }

    public Task RevertAsync(CancellationToken cancellationToken = default)
    {
        if (!IsInstalled()) return Task.CompletedTask;
        var r = SystemCommand.Run("schtasks.exe", ["/Delete", "/TN", TaskName, "/F"]);
        if (!r.Succeeded) throw new InvalidOperationException($"schtasks delete failed ({r.ExitCode}): {r.Output}");
        return Task.CompletedTask;
    }

    public bool Verify() => IsInstalled();

    public ChangeText Describe() => new("Change_" + KindName);
}
