using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using Microsoft.Extensions.Logging;
using WingetManager.Domain.Entities;
using WingetManager.Domain.Interfaces;

namespace WingetManager.Infrastructure.Elevation;

public sealed class ProcessElevationService(ILogger<ProcessElevationService> logger) : IElevationService
{
    public bool IsElevated
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    public async Task<PackageUpgradeResult> RunElevatedUpgradeAsync(
        string packageId,
        IProgress<UpgradeProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (!ElevatedIpcProtocol.TryValidatePackageId(packageId, out var cleanPackageId))
        {
            logger.LogWarning("Rejected invalid package ID for elevated upgrade: {PackageId}", packageId);
            return new PackageUpgradeResult(packageId, false, "Invalid package identifier.");
        }

        logger.LogInformation("Spawning elevated helper via secure Named Pipe IPC for package {PackageId}...", cleanPackageId);
        progress?.Report(new UpgradeProgress(cleanPackageId, UpgradeState.Installing, 50, "Awaiting administrative permission (UAC)..."));

        var helperExe = Path.Combine(AppContext.BaseDirectory, "WingetManager.Elevated.exe");
        if (!File.Exists(helperExe))
        {
            logger.LogError("WingetManager.Elevated.exe not found at {HelperPath}", helperExe);
            return new PackageUpgradeResult(cleanPackageId, false, "Elevated helper executable was not found.");
        }

        string pipeName = ElevatedIpcProtocol.GeneratePipeName();
        string token = ElevatedIpcProtocol.GenerateToken();

        var psi = new ProcessStartInfo
        {
            FileName = helperExe,
            Arguments = $"--pipe {pipeName} --token {token}",
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            Verb = "runas"
        };

        try
        {
            using var process = Process.Start(psi);
            if (process == null)
            {
                logger.LogError("Failed to start elevated helper for package {PackageId}", cleanPackageId);
                return new PackageUpgradeResult(cleanPackageId, false, "Failed to start elevated process.");
            }

            progress?.Report(new UpgradeProgress(cleanPackageId, UpgradeState.Installing, 70, "Installing with elevated permissions..."));

            await using var client = new NamedPipeClientStream(
                ".",
                pipeName,
                PipeDirection.InOut,
                PipeOptions.Asynchronous);

            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connectCts.CancelAfter(ElevatedIpcProtocol.ConnectTimeout);
            await client.ConnectAsync(connectCts.Token).ConfigureAwait(false);

            var request = new ElevatedIpcRequest("upgrade", cleanPackageId, token);
            await ElevatedIpcProtocol.WriteMessageAsync(client, request, ct).ConfigureAwait(false);

            var response = await ElevatedIpcProtocol.ReadMessageAsync<ElevatedIpcResponse>(client, ct).ConfigureAwait(false);
            await process.WaitForExitAsync(ct).ConfigureAwait(false);

            if (response == null)
            {
                return new PackageUpgradeResult(cleanPackageId, false, "No response received from elevated helper.");
            }

            logger.LogInformation("Elevated upgrade for {PackageId} finished: Success={Success}, ExitCode={ExitCode}",
                cleanPackageId, response.Success, response.ExitCode);

            return new PackageUpgradeResult(
                cleanPackageId,
                response.Success,
                response.Success ? null : (response.Message ?? $"Elevated process exited with code {response.ExitCode}"));
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            logger.LogWarning("User rejected UAC prompt for package {PackageId}", cleanPackageId);
            return new PackageUpgradeResult(cleanPackageId, false, "Elevation request was cancelled by user.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to run elevated upgrade for {PackageId}", cleanPackageId);
            return new PackageUpgradeResult(cleanPackageId, false, ex.Message);
        }
    }
}
