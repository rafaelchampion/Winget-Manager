using FluentAssertions;
using WingetManager.Application.Display;

namespace WingetManager.Application.Tests;

public class DiagnosticReportTests
{
    [Theory]
    [InlineData("Process exited with error code 3010", "restart")]
    [InlineData("Access is denied (0x80070005)", "administrator")]
    [InlineData("Installer hash mismatch (0x8a15002c)", "checksum")]
    [InlineData("Operation timed out after 20 minutes", "too long")]
    [InlineData("Another installation is already in progress (1618)", "already running")]
    [InlineData("Package was not found in sources (0x8a150006)", "not found")]
    [InlineData("User cancelled UAC", "cancelled")]
    public void Describe_MapsKnownErrorCodesToPlainLanguage(string raw, string expectedKeyword)
    {
        string result = UpgradeFailureMessages.Describe(raw);
        result.Should().ContainEquivalentOf(expectedKeyword);
    }

    [Fact]
    public void SanitizeDiagnosticLog_RedactsUserProfileAndTokens()
    {
        string raw = @"Failed running C:\Users\Rafael\AppData\Local\Temp\setup.exe with Bearer secret_abc_123 and token=xyz999";
        string sanitized = UpgradeFailureMessages.SanitizeDiagnosticLog(raw);

        sanitized.Should().NotContain("Rafael");
        sanitized.Should().Contain("%USERPROFILE%");
        sanitized.Should().NotContain("secret_abc_123");
        sanitized.Should().NotContain("xyz999");
        sanitized.Should().Contain("[REDACTED]");
    }

    [Fact]
    public void FormatDiagnosticReport_IncludesPackageSummaryAndSanitizedDetails()
    {
        string report = UpgradeFailureMessages.FormatDiagnosticReport(
            "PowerToys",
            "Microsoft.PowerToys",
            @"Installer failed in C:\Users\Rafael\Downloads\pt.exe (0x80070005)",
            new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

        report.Should().Contain("PowerToys (Microsoft.PowerToys)");
        report.Should().Contain("2026-11-30 12:00:00 UTC");
        report.Should().Contain("administrator permission");
        report.Should().Contain(@"%USERPROFILE%\Downloads\pt.exe");
        report.Should().NotContain("Rafael");
    }
}
