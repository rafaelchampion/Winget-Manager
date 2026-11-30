using WingetManager.Domain.Entities;

namespace WingetManager.Application.Display;

/// <summary>
/// winget lists a package once per installed copy, so the same Id can appear several times
/// (e.g. two side-by-side MSI installs). This collapses them into one row per Id.
/// </summary>
public static class PackageDeduplicator
{
    public static List<Package> MergeByPackageId(IEnumerable<Package> installed, IEnumerable<Package>? upgrades = null)
    {
        // Several upgrade rows can share an Id too; keep the highest available version.
        var bestUpgrade = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var upgrade in upgrades ?? [])
        {
            if (string.IsNullOrWhiteSpace(upgrade.AvailableVersion)) continue;

            if (!bestUpgrade.TryGetValue(upgrade.Id, out var current) ||
                VersionComparer.Instance.Compare(upgrade.AvailableVersion, current) > 0)
            {
                bestUpgrade[upgrade.Id] = upgrade.AvailableVersion;
            }
        }

        var merged = new List<Package>();
        foreach (var group in installed.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase))
        {
            var copies = group.OrderByDescending(p => p.InstalledVersion, VersionComparer.Instance).ToList();
            var newest = copies[0];

            var others = copies.Skip(1)
                .Select(p => p.InstalledVersion)
                .Where(v => !string.Equals(v, newest.InstalledVersion, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            // Prefer the upgrade winget reported; otherwise whatever the rows carried, if newer than what is installed.
            var available = newest.AvailableVersion;
            if (bestUpgrade.TryGetValue(newest.Id, out var reported))
            {
                available = reported;
            }
            else
            {
                available = copies
                    .Select(p => p.AvailableVersion)
                    .Where(v => !string.IsNullOrWhiteSpace(v))
                    .OrderByDescending(v => v, VersionComparer.Instance)
                    .FirstOrDefault() ?? available;
            }

            if (!string.IsNullOrWhiteSpace(available) &&
                VersionComparer.Instance.Compare(available, newest.InstalledVersion) <= 0)
            {
                available = null;
            }

            merged.Add(newest with { AvailableVersion = available, OtherInstalledVersions = others });
        }

        return merged;
    }
}
