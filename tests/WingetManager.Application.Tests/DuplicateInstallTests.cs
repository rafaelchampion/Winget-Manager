using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WingetManager.Application.Display;
using WingetManager.Application.UseCases;
using WingetManager.Domain.Entities;
using WingetManager.Domain.Interfaces;

namespace WingetManager.Application.Tests;

public class VersionComparerTests
{
    [Theory]
    [InlineData("29.26.0", "26.20.1", 1)]
    [InlineData("9.9", "10.0", -1)]
    [InlineData("1.2.7391.0", "1.2.6187.0", 1)]
    [InlineData("1.0", "1.0.0", 0)]
    [InlineData("2.0.0", "2.0.0-beta", 1)]
    [InlineData("v2.1", "2.1", 0)]
    public void Compare_OrdersNumerically(string a, string b, int expectedSign)
    {
        Math.Sign(VersionComparer.Instance.Compare(a, b)).Should().Be(expectedSign);
    }
}

public class PackageDeduplicatorTests
{
    private static Package Pkg(string id, string installed, string? available = null) => new()
    {
        Id = id,
        Name = "Oh My Posh",
        InstalledVersion = installed,
        AvailableVersion = available,
        Source = "winget"
    };

    [Fact]
    public void Merge_CollapsesSameIdIntoNewestWithOtherVersions()
    {
        var result = PackageDeduplicator.MergeByPackageId(
            [Pkg("JanDeDobbeleer.OhMyPosh", "29.26.0", "31.8.0"), Pkg("JanDeDobbeleer.OhMyPosh", "26.20.1")]);

        result.Should().ContainSingle();
        result[0].InstalledVersion.Should().Be("29.26.0");
        result[0].AvailableVersion.Should().Be("31.8.0");
        result[0].OtherInstalledVersions.Should().Equal("26.20.1");
    }

    [Fact]
    public void Merge_PicksNewestRegardlessOfRowOrder()
    {
        var result = PackageDeduplicator.MergeByPackageId(
            [Pkg("A.B", "1.2.6187.0"), Pkg("A.B", "1.2.7391.0", "1.2.7422.0")]);

        result.Should().ContainSingle();
        result[0].InstalledVersion.Should().Be("1.2.7391.0");
        result[0].OtherInstalledVersions.Should().Equal("1.2.6187.0");
        result[0].AvailableVersion.Should().Be("1.2.7422.0");
    }

    [Fact]
    public void Merge_UsesHighestUpgradeEvenWhenListedTwice()
    {
        var installed = new[] { Pkg("A.B", "1.0"), Pkg("A.B", "0.9") };
        var upgrades = new[] { Pkg("A.B", "1.0", "2.0"), Pkg("A.B", "0.9", "1.5") };

        var result = PackageDeduplicator.MergeByPackageId(installed, upgrades);

        result.Should().ContainSingle();
        result[0].AvailableVersion.Should().Be("2.0");
    }

    [Fact]
    public void Merge_DropsAvailableVersionThatIsNotNewerThanInstalled()
    {
        var result = PackageDeduplicator.MergeByPackageId([Pkg("A.B", "3.0", "2.0")]);

        result[0].AvailableVersion.Should().BeNull();
    }

    [Fact]
    public void Merge_LeavesDistinctPackagesAlone()
    {
        var result = PackageDeduplicator.MergeByPackageId([Pkg("A.B", "1.0"), Pkg("C.D", "2.0")]);

        result.Should().HaveCount(2);
        result.Should().OnlyContain(p => p.OtherInstalledVersions.Count == 0);
    }

    [Fact]
    public void Merge_IsCaseInsensitiveOnId()
    {
        var result = PackageDeduplicator.MergeByPackageId([Pkg("a.b", "1.0"), Pkg("A.B", "2.0")]);

        result.Should().ContainSingle();
        result[0].InstalledVersion.Should().Be("2.0");
    }
}

public class RemoveOlderVersionsUseCaseTests
{
    private static Package Merged(params string[] others) => new()
    {
        Id = "JanDeDobbeleer.OhMyPosh",
        Name = "Oh My Posh",
        InstalledVersion = "29.26.0",
        OtherInstalledVersions = others
    };

    [Fact]
    public async Task Execute_UninstallsEachOlderVersionExactlyAndNeverTheNewest()
    {
        var repo = Substitute.For<IPackageRepository>();
        repo.UninstallPackageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => new PackageUpgradeResult(ci.ArgAt<string>(0), true));
        var useCase = new RemoveOlderVersionsUseCase(repo, NullLogger<RemoveOlderVersionsUseCase>.Instance);

        var result = await useCase.ExecuteAsync(Merged("26.20.1", "25.0.0", "29.26.0"));

        result.AllSucceeded.Should().BeTrue();
        result.Removed.Should().Equal("26.20.1", "25.0.0");
        await repo.Received(1).UninstallPackageAsync("JanDeDobbeleer.OhMyPosh", "26.20.1", Arg.Any<CancellationToken>());
        await repo.Received(1).UninstallPackageAsync("JanDeDobbeleer.OhMyPosh", "25.0.0", Arg.Any<CancellationToken>());
        await repo.DidNotReceive().UninstallPackageAsync(Arg.Any<string>(), "29.26.0", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_ReportsFailureAndContinuesWithTheRest()
    {
        var repo = Substitute.For<IPackageRepository>();
        repo.UninstallPackageAsync(Arg.Any<string>(), "26.20.1", Arg.Any<CancellationToken>())
            .Returns(new PackageUpgradeResult("JanDeDobbeleer.OhMyPosh", false, "Access is denied"));
        repo.UninstallPackageAsync(Arg.Any<string>(), "25.0.0", Arg.Any<CancellationToken>())
            .Returns(new PackageUpgradeResult("JanDeDobbeleer.OhMyPosh", true));
        var useCase = new RemoveOlderVersionsUseCase(repo, NullLogger<RemoveOlderVersionsUseCase>.Instance);

        var result = await useCase.ExecuteAsync(Merged("26.20.1", "25.0.0"));

        result.AllSucceeded.Should().BeFalse();
        result.Removed.Should().Equal("25.0.0");
        result.Failed.Should().ContainSingle().Which.Version.Should().Be("26.20.1");
    }

    [Fact]
    public async Task Execute_DoesNothingWhenThereAreNoOlderCopies()
    {
        var repo = Substitute.For<IPackageRepository>();
        var useCase = new RemoveOlderVersionsUseCase(repo, NullLogger<RemoveOlderVersionsUseCase>.Instance);

        var result = await useCase.ExecuteAsync(Merged());

        result.Removed.Should().BeEmpty();
        await repo.DidNotReceiveWithAnyArgs().UninstallPackageAsync(default!, default!, default);
    }
}
