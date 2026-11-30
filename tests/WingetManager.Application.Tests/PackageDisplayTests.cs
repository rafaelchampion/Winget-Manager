using FluentAssertions;
using WingetManager.Application.Display;

namespace WingetManager.Application.Tests;

public class PackageDisplayTests
{
    [Theory]
    [InlineData("Antigravity 2.22.0", "Antigravity")]
    [InlineData("Python 3.12", "Python")]
    [InlineData("Notepad++ v8.6.9", "Notepad++")]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.38.33135", "Microsoft Visual C++ 2015-2022 Redistributable (x64)")]
    [InlineData("Tool 1.2.3-beta.1", "Tool")]
    [InlineData("Windows 11", "Windows 11")]
    [InlineData("Google Chrome", "Google Chrome")]
    [InlineData("7-Zip", "7-Zip")]
    [InlineData("1.2.3", "1.2.3")]
    public void CleanName_StripsOnlyTrailingVersions(string input, string expected)
    {
        PackageDisplay.CleanName(input).Should().Be(expected);
    }

    [Fact]
    public void CleanName_StripsKnownSingleSegmentVersion()
    {
        PackageDisplay.CleanName("Some App 24", "24").Should().Be("Some App");
    }

    [Fact]
    public void CleanName_HandlesNullAndEmpty()
    {
        PackageDisplay.CleanName(null).Should().BeEmpty();
        PackageDisplay.CleanName("  ").Should().Be("  ");
    }

    [Theory]
    [InlineData("4.0.1.262721353", "4.0.1", true)]
    [InlineData("126.0.6478.127", "126.0.6478.127", false)]
    [InlineData("2.22.0", "2.22.0", false)]
    [InlineData("1.2.3.4", "1.2.3.4", false)]
    public void HumanizeVersion_TruncatesBuildNumbersOnly(string input, string expectedShort, bool truncated)
    {
        var result = PackageDisplay.HumanizeVersion(input);

        result.Short.Should().Be(expectedShort);
        result.Full.Should().Be(input);
        result.IsTruncated.Should().Be(truncated);
    }

    [Fact]
    public void HumanizeVersion_EllipsizesVeryLongStrings()
    {
        var result = PackageDisplay.HumanizeVersion("0123456789abcdef0123456789abcdef");

        result.Short.Length.Should().BeLessThanOrEqualTo(16);
        result.Short.Should().EndWith("…");
        result.Full.Should().Be("0123456789abcdef0123456789abcdef");
    }

    [Theory]
    [InlineData("3.9.1", "4.0.0", true)]
    [InlineData("4.0.1", "4.1.0", false)]
    [InlineData("4.0.1", "4.0.1.5", false)]
    [InlineData("0.9", "1.0", true)]
    [InlineData("2024.10.1", "2025.1.1", false)]
    [InlineData("5.0", "4.0", false)]
    [InlineData("abc", "4.0", false)]
    [InlineData(null, "4.0", false)]
    public void IsMajorUpdate_DetectsMajorBumpOnly(string? installed, string? available, bool expected)
    {
        PackageDisplay.IsMajorUpdate(installed, available).Should().Be(expected);
    }

    [Theory]
    [InlineData("1.0.0-rc.1", null, true)]
    [InlineData("2.0.0-beta", null, true)]
    [InlineData("1.2.3 Preview", null, true)]
    [InlineData("1.2.3", null, false)]
    [InlineData("1.2.3", "Microsoft.PowerShell.Preview", true)]
    [InlineData("1.2.3", "Brave.Brave.Beta", true)]
    [InlineData("1.2.3", "Git.Git", false)]
    [InlineData("1.0.0-preamble", null, false)]
    public void IsPreview_DetectsPrereleaseVersionsAndIds(string version, string? id, bool expected)
    {
        PackageDisplay.IsPreview(version, id).Should().Be(expected);
    }

    [Theory]
    [InlineData("winget", false)]
    [InlineData("WinGet", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("msstore", true)]
    public void ShouldShowSource_HidesDefaultSource(string? source, bool expected)
    {
        PackageDisplay.ShouldShowSource(source).Should().Be(expected);
    }
}

public class UpgradeFailureMessagesTests
{
    [Theory]
    [InlineData("Access is denied (0x80070005)", "administrator")]
    [InlineData("Operation timed out after 600s", "too long")]
    [InlineData("Installer hash does not match", "checksum")]
    [InlineData("Download failed: could not be reached", "connection")]
    public void Describe_MapsKnownCausesToPlainLanguage(string raw, string expectedFragment)
    {
        UpgradeFailureMessages.Describe(raw).Should().Contain(expectedFragment);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("exit code 1603 weird stuff")]
    public void Describe_FallsBackToGenericMessage(string? raw)
    {
        UpgradeFailureMessages.Describe(raw).Should().Be(UpgradeFailureMessages.Generic);
    }
}

public class DisplayIconPathTests
{
    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\",0", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\App\\app.exe,1", "C:\\App\\app.exe")]
    [InlineData("C:\\App\\app.ico", "C:\\App\\app.ico")]
    [InlineData("\"C:\\App\\app.exe\"", "C:\\App\\app.exe")]
    [InlineData("C:\\App, Inc\\app.exe", "C:\\App, Inc\\app.exe")]
    public void Parse_ExtractsFilePath(string input, string expected)
    {
        DisplayIconPath.Parse(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_ReturnsNullForEmpty(string? input)
    {
        DisplayIconPath.Parse(input).Should().BeNull();
    }

    [Fact]
    public void Parse_ExpandsEnvironmentVariables()
    {
        var result = DisplayIconPath.Parse("%SystemRoot%\\notepad.exe,0");

        result.Should().NotBeNull();
        result.Should().NotContain("%");
        result.Should().EndWith("notepad.exe");
    }
}
