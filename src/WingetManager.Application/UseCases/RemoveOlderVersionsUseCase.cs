using Microsoft.Extensions.Logging;
using WingetManager.Domain.Entities;
using WingetManager.Domain.Interfaces;

namespace WingetManager.Application.UseCases;

public sealed record RemoveOlderVersionsResult(
    IReadOnlyList<string> Removed,
    IReadOnlyList<(string Version, string Error)> Failed)
{
    public bool AllSucceeded => Failed.Count == 0;
}

/// <summary>
/// Uninstalls the stale extra copies of a package (the ones winget lists besides the newest),
/// one exact version at a time. The newest installed copy is never touched.
/// </summary>
public sealed class RemoveOlderVersionsUseCase(
    IPackageRepository packageRepository,
    ILogger<RemoveOlderVersionsUseCase> logger)
{
    public async Task<RemoveOlderVersionsResult> ExecuteAsync(Package package, CancellationToken ct = default)
    {
        var removed = new List<string>();
        var failed = new List<(string, string)>();

        foreach (var version in package.OtherInstalledVersions)
        {
            ct.ThrowIfCancellationRequested();

            // Safety net: never uninstall the version the row represents.
            if (string.Equals(version, package.InstalledVersion, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            logger.LogInformation("Removing older copy {Version} of {PackageId}", version, package.Id);
            var result = await packageRepository.UninstallPackageAsync(package.Id, version, ct);

            if (result.Success)
            {
                removed.Add(version);
            }
            else
            {
                failed.Add((version, result.ErrorMessage ?? "Uninstall failed."));
            }
        }

        return new RemoveOlderVersionsResult(removed, failed);
    }
}
