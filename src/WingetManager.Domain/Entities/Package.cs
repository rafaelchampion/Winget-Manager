namespace WingetManager.Domain.Entities;

public sealed record Package
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string InstalledVersion { get; init; }
    public string? AvailableVersion { get; init; }
    public string? Source { get; init; }

    /// <summary>
    /// Older copies of the same package that are also installed (winget lists one row per copy).
    /// Empty for the normal single-install case.
    /// </summary>
    public IReadOnlyList<string> OtherInstalledVersions { get; init; } = [];

    public bool HasUpdate => !string.IsNullOrWhiteSpace(AvailableVersion) 
                             && !string.Equals(AvailableVersion, InstalledVersion, StringComparison.OrdinalIgnoreCase);
}
