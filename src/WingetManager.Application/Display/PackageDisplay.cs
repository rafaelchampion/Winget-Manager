using System.Globalization;
using System.Text.RegularExpressions;

namespace WingetManager.Application.Display;

/// <summary>
/// A version string prepared for display: a short, human-friendly form plus the original.
/// </summary>
public readonly record struct DisplayVersion(string Short, string Full)
{
    public bool IsTruncated => !string.Equals(Short, Full, StringComparison.Ordinal);
}

/// <summary>
/// Pure presentation helpers that turn raw winget data into consumer-friendly text and flags.
/// </summary>
public static partial class PackageDisplay
{
    private const string DefaultSource = "winget";
    private const int MaxVersionLength = 16;

    // " 2.22.0", " v2.22.0", " - 14.38.33135", " 1.2.3-beta.1", " 1.2.3+build5"
    [GeneratedRegex(@"(?:\s+[-–—])?\s+[vV]?\d+(?:\.\d+)+(?:[-+][0-9A-Za-z.\-]+)?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingVersionRegex();

    [GeneratedRegex(@"(?<![A-Za-z])(rc|beta|alpha|preview|nightly|canary|insider|pre)(?![A-Za-z])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PreviewTokenRegex();

    [GeneratedRegex(@"\.(Preview|Beta|Alpha|Dev|Nightly|Canary|Insiders?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PreviewIdSuffixRegex();

    /// <summary>
    /// Removes a trailing version from a display name ("Antigravity 2.22.0" -> "Antigravity").
    /// Names whose only number has no dot ("Windows 11") are left intact.
    /// </summary>
    public static string CleanName(string? name, params string?[] knownVersions)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return name ?? string.Empty;
        }

        var cleaned = name.Trim();

        // Exact match with a version we already know about (handles single-segment versions such as "24").
        foreach (var version in knownVersions)
        {
            if (string.IsNullOrWhiteSpace(version)) continue;
            var v = version.Trim();
            foreach (var candidate in new[] { " " + v, " v" + v, " V" + v })
            {
                if (cleaned.Length > candidate.Length &&
                    cleaned.EndsWith(candidate, StringComparison.OrdinalIgnoreCase))
                {
                    cleaned = cleaned[..^candidate.Length].TrimEnd(' ', '-', '–', '—');
                    break;
                }
            }
        }

        var stripped = TrailingVersionRegex().Replace(cleaned, string.Empty).TrimEnd(' ', '-', '–', '—');
        return stripped.Length > 0 ? stripped : cleaned;
    }

    /// <summary>
    /// Shortens ugly build numbers (4.0.1.262721353 -> 4.0.1) and over-long strings; the full value is kept for tooltips.
    /// </summary>
    public static DisplayVersion HumanizeVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return new DisplayVersion(string.Empty, string.Empty);
        }

        var full = version.Trim();
        var shortVersion = full;

        var parts = full.Split('.');
        if (parts.Length >= 4 &&
            parts.All(p => p.Length > 0 && p.All(char.IsAsciiDigit)) &&
            parts[^1].Length >= 5)
        {
            shortVersion = string.Join('.', parts[..^1]);
        }

        if (shortVersion.Length > MaxVersionLength)
        {
            shortVersion = shortVersion[..(MaxVersionLength - 1)] + "…";
        }

        return new DisplayVersion(shortVersion, full);
    }

    /// <summary>True when the leading (major) number goes up between two versions.</summary>
    public static bool IsMajorUpdate(string? installed, string? available)
    {
        if (!TryGetMajor(installed, out var from) || !TryGetMajor(available, out var to))
        {
            return false;
        }

        // Calendar versions (2024.x) bump their first number every year; that is not a "major" change.
        if (from >= 1000 || to >= 1000)
        {
            return false;
        }

        return to > from;
    }

    /// <summary>True for rc / beta / alpha / preview / nightly style versions or package ids.</summary>
    public static bool IsPreview(string? version, string? packageId = null)
    {
        if (!string.IsNullOrWhiteSpace(version) && PreviewTokenRegex().IsMatch(version))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(packageId) && PreviewIdSuffixRegex().IsMatch(packageId);
    }

    /// <summary>Only non-default sources (e.g. msstore) get a chip; the "winget" source is implied.</summary>
    public static bool ShouldShowSource(string? source) =>
        !string.IsNullOrWhiteSpace(source) &&
        !string.Equals(source.Trim(), DefaultSource, StringComparison.OrdinalIgnoreCase);

    private static bool TryGetMajor(string? version, out int major)
    {
        major = 0;
        if (string.IsNullOrWhiteSpace(version)) return false;

        var text = version.Trim().TrimStart('v', 'V');
        var end = 0;
        while (end < text.Length && char.IsAsciiDigit(text[end])) end++;

        return end > 0 && int.TryParse(text[..end], NumberStyles.None, CultureInfo.InvariantCulture, out major);
    }
}
