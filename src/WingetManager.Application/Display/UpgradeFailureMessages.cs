namespace WingetManager.Application.Display;

/// <summary>
/// Maps raw winget/installer failure text to a short, plain-language sentence.
/// The raw text stays available in the diagnostics drawer; typed exit-code mapping arrives in a later phase.
/// </summary>
public static class UpgradeFailureMessages
{
    public const string Generic = "The update didn't finish.";

    public static string Describe(string? rawMessage)
    {
        if (string.IsNullOrWhiteSpace(rawMessage))
        {
            return Generic;
        }

        if (Has(rawMessage, "elevation", "access is denied", "administrator", "0x80070005"))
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

        if (Has(rawMessage, "hash", "checksum"))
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

        if (Has(rawMessage, "cancel"))
        {
            return "The update was cancelled.";
        }

        return Generic;
    }

    private static bool Has(string text, params string[] needles) =>
        needles.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase));
}
