using System.Text.RegularExpressions;

namespace WingetManager.Application.Display;

/// <summary>
/// Maps raw winget/installer failure text to a short, plain-language sentence
/// and formats sanitized diagnostic reports for the UI drawer.
/// </summary>
public static partial class UpgradeFailureMessages
{
    public const string Generic = "The update didn't finish.";

    public static string Describe(string? rawMessage)
    {
        if (string.IsNullOrWhiteSpace(rawMessage))
        {
            return Generic;
        }

        if (Has(rawMessage, "reboot", "restart", "3010", "1641"))
        {
            return "Installation finished, but a Windows restart is required.";
        }

        if (Has(rawMessage, "elevation", "access is denied", "administrator", "0x80070005", "0x8a150022"))
        {
            return "This update needs administrator permission.";
        }

        if (Has(rawMessage, "timed out", "timeout"))
        {
            return "The update took too long and was stopped.";
        }

        if (Has(rawMessage, "in use", "being used by another process", "close the application", "running"))
        {
            return "The app is open. Close it and try again.";
        }

        if (Has(rawMessage, "1618", "already in progress"))
        {
            return "Another installer is already running. Wait a moment and retry.";
        }

        if (Has(rawMessage, "hash", "checksum", "0x8a15002c"))
        {
            return "The download didn't match its checksum, so it was not installed.";
        }

        if (Has(rawMessage, "network", "internet", "download failed", "0x80072ee7", "0x80072efd", "connection", "could not be reached"))
        {
            return "The download failed. Check your connection and try again.";
        }

        if (Has(rawMessage, "disk space", "not enough space", "0x80070070"))
        {
            return "There isn't enough disk space to install this update.";
        }

        if (Has(rawMessage, "0x8a150006", "not found"))
        {
            return "The package manifest was not found in the configured winget sources.";
        }

        if (Has(rawMessage, "cancel", "1602", "0x8a15002b"))
        {
            return "The update was cancelled.";
        }

        return Generic;
    }

    public static string SanitizeDiagnosticLog(string? rawOutput)
    {
        if (string.IsNullOrWhiteSpace(rawOutput))
        {
            return "No raw installer log output was captured.";
        }

        string sanitized = UserProfilePathRegex().Replace(rawOutput.Trim(), @"%USERPROFILE%");
        sanitized = AuthTokenRegex().Replace(sanitized, "$1[REDACTED]");
        return sanitized;
    }

    public static string FormatDiagnosticReport(
        string packageName,
        string packageId,
        string? rawOutput,
        DateTimeOffset? timestamp = null)
    {
        string summary = Describe(rawOutput);
        string sanitized = SanitizeDiagnosticLog(rawOutput);
        string utc = (timestamp ?? DateTimeOffset.UtcNow).ToString("yyyy-MM-dd HH:mm:ss 'UTC'");

        return $"""
            Winget-Manager Diagnostic Report
            Package: {packageName} ({packageId})
            Time: {utc}
            Diagnosis: {summary}

            Details:
            {sanitized}
            """;
    }

    private static bool Has(string text, params string[] needles) =>
        needles.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"[A-Za-z]:\\Users\\[^\\\r\n]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UserProfilePathRegex();

    [GeneratedRegex(@"(?i)(Bearer\s+|token=|password=|apikey=)[^\s&""']+", RegexOptions.CultureInvariant)]
    private static partial Regex AuthTokenRegex();
}
