namespace Ferrydpi.Core.Engines;

/// <summary>Maps raw engine output to a known error kind the UI can explain in plain words.</summary>
public static class EngineErrorTranslator
{
    public static EngineErrorKind Classify(IEnumerable<string> lastLines)
    {
        var text = string.Join('\n', lastLines).ToLowerInvariant();
        if (text.Length == 0) return EngineErrorKind.ExitedEarly;

        // WinDivert reports Win32 error codes: 5 access denied, 2 file not found, 577/1275 driver blocked/unsigned, 1058 disabled.
        if (text.Contains("windivert") || text.Contains("divert"))
        {
            if (HasCode(text, "5") || text.Contains("access is denied")) return EngineErrorKind.AccessDenied;
            if (HasCode(text, "2") || HasCode(text, "3")) return EngineErrorKind.FileNotFound;
            return EngineErrorKind.DriverLoadFailed;
        }

        if (text.Contains("access denied") || text.Contains("permission denied")) return EngineErrorKind.AccessDenied;
        if (text.Contains("no such file") || text.Contains("cannot open") || text.Contains("not found")) return EngineErrorKind.FileNotFound;
        if (text.Contains("invalid") || text.Contains("unrecognized option") || text.Contains("bad value")) return EngineErrorKind.InvalidArguments;
        return EngineErrorKind.ExitedEarly;
    }

    private static bool HasCode(string text, string code) =>
        text.Contains($"error {code}\n") || text.EndsWith($"error {code}", StringComparison.Ordinal) ||
        text.Contains($"code {code}") || text.Contains($"error={code}") || text.Contains($"({code})") || text.Contains($": {code}\n") || text.EndsWith($": {code}", StringComparison.Ordinal);
}
