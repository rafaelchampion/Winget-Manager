using FluentAssertions;
using WingetManager.Application.Display;
using WingetManager.Domain.Entities;

namespace WingetManager.Application.Tests;

public class SortAndFilterTests
{
    [Fact]
    public void VersionComparer_OrdersSemverAndNumericCorrectly()
    {
        var versions = new List<string> { "1.0.0", "10.0.0", "2.1.0", "2.0.0", "2.0.0-beta" };
        var sorted = versions.OrderBy(v => v, VersionComparer.Instance).ToList();

        sorted.Should().Equal("1.0.0", "2.0.0-beta", "2.0.0", "2.1.0", "10.0.0");
    }

    [Fact]
    public void VersionComparer_HandlesLargeBuildNumbers()
    {
        var v1 = "4.0.1.262721353";
        var v2 = "4.0.1.262721354";
        var v3 = "4.0.2";

        VersionComparer.Instance.Compare(v1, v2).Should().BeNegative();
        VersionComparer.Instance.Compare(v2, v3).Should().BeNegative();
    }

    [Fact]
    public void PackageSorting_ByName_IsAlphabetical()
    {
        var pkgs = new List<Package>
        {
            new() { Id = "pkg3", Name = "Zebra", InstalledVersion = "1.0" },
            new() { Id = "pkg1", Name = "Apple", InstalledVersion = "1.0" },
            new() { Id = "pkg2", Name = "Mango", InstalledVersion = "1.0" }
        };

        var sorted = pkgs.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();

        sorted[0].Name.Should().Be("Apple");
        sorted[1].Name.Should().Be("Mango");
        sorted[2].Name.Should().Be("Zebra");
    }

    [Fact]
    public void PackageSorting_BySource_GroupsBySourceThenName()
    {
        var pkgs = new List<Package>
        {
            new() { Id = "pkg1", Name = "Zebra", InstalledVersion = "1.0", Source = "winget" },
            new() { Id = "pkg2", Name = "Alpha", InstalledVersion = "1.0", Source = "msstore" },
            new() { Id = "pkg3", Name = "Beta", InstalledVersion = "1.0", Source = "winget" }
        };

        var sorted = pkgs.OrderBy(p => p.Source ?? "winget", StringComparer.OrdinalIgnoreCase)
                         .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                         .ToList();

        sorted[0].Source.Should().Be("msstore");
        sorted[0].Name.Should().Be("Alpha");
        sorted[1].Source.Should().Be("winget");
        sorted[1].Name.Should().Be("Beta");
        sorted[2].Source.Should().Be("winget");
        sorted[2].Name.Should().Be("Zebra");
    }

    [Fact]
    public void PackageStatusBuckets_PartitionCorrectly()
    {
        var updates = new Package { Id = "pkg1", Name = "UpdateApp", InstalledVersion = "1.0", AvailableVersion = "2.0" };
        var upToDate = new Package { Id = "pkg2", Name = "StableApp", InstalledVersion = "1.0" };
        var protectedPkg = new Package { Id = "pkg3", Name = "PinnedApp", InstalledVersion = "1.0", AvailableVersion = "2.0" };

        var pinnedIds = new HashSet<string> { "pkg3" };
        var list = new List<Package> { updates, upToDate, protectedPkg };

        var updatesGroup = list.Where(p => p.HasUpdate && !pinnedIds.Contains(p.Id)).ToList();
        var upToDateGroup = list.Where(p => !p.HasUpdate && !pinnedIds.Contains(p.Id)).ToList();
        var protectedGroup = list.Where(p => pinnedIds.Contains(p.Id)).ToList();

        updatesGroup.Should().ContainSingle().Which.Id.Should().Be("pkg1");
        upToDateGroup.Should().ContainSingle().Which.Id.Should().Be("pkg2");
        protectedGroup.Should().ContainSingle().Which.Id.Should().Be("pkg3");
    }
}
