using System.Globalization;

namespace WingetManager.Application.Display;

/// <summary>Compares dotted version strings numerically ("10.0" &gt; "9.9"), falling back to text for non-numeric parts.</summary>
public sealed class VersionComparer : IComparer<string?>
{
    public static readonly VersionComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        if (string.Equals(x, y, StringComparison.Ordinal)) return 0;
        if (string.IsNullOrWhiteSpace(x)) return -1;
        if (string.IsNullOrWhiteSpace(y)) return 1;

        var left = x.Trim().TrimStart('v', 'V').Split('.', '-', '+', '_');
        var right = y.Trim().TrimStart('v', 'V').Split('.', '-', '+', '_');

        for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            // "2.0.0" is newer than "2.0.0-beta": a leftover non-numeric tag marks a prerelease.
            if (i >= left.Length && !IsNumber(right[i])) return 1;
            if (i >= right.Length && !IsNumber(left[i])) return -1;

            var a = i < left.Length ? left[i] : "0";
            var b = i < right.Length ? right[i] : "0";

            var aIsNumber = long.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out var na);
            var bIsNumber = long.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out var nb);

            var result = aIsNumber && bIsNumber
                ? na.CompareTo(nb)
                : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);

            if (result != 0) return result;
        }

        return 0;
    }

    private static bool IsNumber(string segment) =>
        long.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out _);
}
