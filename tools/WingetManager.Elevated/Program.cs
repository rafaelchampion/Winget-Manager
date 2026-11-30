using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using WingetManager.Infrastructure.Elevation;

namespace WingetManager.Elevated;

internal static class Program
{
    private static readonly TimeSpan WingetExecutionTimeout = TimeSpan.FromMinutes(20);

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 4 && string.Equals(args[0], "--pipe", StringComparison.Ordinal) && string.Equals(args[2], "--token", StringComparison.Ordinal))
        {
            return await RunPipeServerAsync(args[1], args[3]).ConfigureAwait(false);
        }

        if (args.Length >= 2)
        {
            string command = args[0];
            string packageId = args[1];
            string? version = args.Length >= 3 ? args[2] : null;
            return await RunValidatedWingetAsync(command, packageId, version).ConfigureAwait(false);
        }

        Console.Error.WriteLine("WingetManager Elevated Helper");
        Console.Error.WriteLine("Usage: WingetManager.Elevated.exe --pipe <pipeName> --token <hexToken>");
        Console.Error.WriteLine("   or: WingetManager.Elevated.exe <upgrade|install|uninstall> <packageId> [version]");
        return 1;
    }

    private static async Task<int> RunPipeServerAsync(string pipeName, string expectedToken)
    {
        if (!ElevatedIpcProtocol.TryValidatePipeName(pipeName) || !ElevatedIpcProtocol.TryValidateToken(expectedToken))
        {
            Console.Error.WriteLine("[Elevated Helper] Rejected invalid IPC pipe name or token.");
            return 1;
        }

        var pipeSecurity = ElevatedIpcProtocol.CreateUserScopedPipeSecurity();
        await using var server = NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.InOut,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            inBufferSize: ElevatedIpcProtocol.MaxMessageBytes,
            outBufferSize: ElevatedIpcProtocol.MaxMessageBytes,
            pipeSecurity);

        using var connectCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await server.WaitForConnectionAsync(connectCts.Token).ConfigureAwait(false);

        using var ioCts = new CancellationTokenSource(ElevatedIpcProtocol.IoTimeout);
        ElevatedIpcRequest? request;
        try
        {
            request = await ElevatedIpcProtocol.ReadMessageAsync<ElevatedIpcRequest>(server, ioCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await ElevatedIpcProtocol.WriteMessageAsync(
                server,
                new ElevatedIpcResponse(false, 1, $"Invalid IPC request: {ex.Message}"),
                CancellationToken.None).ConfigureAwait(false);
            return 1;
        }

        if (request == null || !ElevatedIpcProtocol.FixedTimeTokenEquals(request.Token, expectedToken))
        {
            await ElevatedIpcProtocol.WriteMessageAsync(
                server,
                new ElevatedIpcResponse(false, 1, "Unauthorized IPC token."),
                CancellationToken.None).ConfigureAwait(false);
            return 1;
        }

        if (!ElevatedIpcProtocol.TryValidateCommand(request.Command, out var cleanCommand) ||
            !ElevatedIpcProtocol.TryValidatePackageId(request.PackageId, out var cleanPackageId) ||
            !ElevatedIpcProtocol.TryValidateOptionalVersion(request.Version, out var cleanVersion))
        {
            await ElevatedIpcProtocol.WriteMessageAsync(
                server,
                new ElevatedIpcResponse(false, 1, "Rejected unauthorized command or invalid package identifier."),
                CancellationToken.None).ConfigureAwait(false);
            return 1;
        }

        var (exitCode, output) = await ExecuteWingetAsync(cleanCommand, cleanPackageId, cleanVersion).ConfigureAwait(false);
        bool success = exitCode == 0 || exitCode == 3010 || exitCode == 1641;
        string message = success
            ? (exitCode == 3010 || exitCode == 1641 ? "Completed; system reboot required." : "Completed successfully.")
            : $"Elevated winget exited with code {exitCode}.";

        await ElevatedIpcProtocol.WriteMessageAsync(
            server,
            new ElevatedIpcResponse(success, exitCode, message, output),
            CancellationToken.None).ConfigureAwait(false);

        return exitCode;
    }

    private static async Task<int> RunValidatedWingetAsync(string command, string packageId, string? version)
    {
        if (!ElevatedIpcProtocol.TryValidateCommand(command, out var cleanCommand) ||
            !ElevatedIpcProtocol.TryValidatePackageId(packageId, out var cleanPackageId) ||
            !ElevatedIpcProtocol.TryValidateOptionalVersion(version, out var cleanVersion))
        {
            Console.Error.WriteLine("[Elevated Helper] Rejected unauthorized command or invalid package ID.");
            return 1;
        }

        var (exitCode, output) = await ExecuteWingetAsync(cleanCommand, cleanPackageId, cleanVersion).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(output))
        {
            Console.WriteLine(output);
        }

        return exitCode;
    }

    private static async Task<(int ExitCode, string Output)> ExecuteWingetAsync(string command, string packageId, string? version)
    {
        var argList = ElevatedIpcProtocol.BuildWingetArguments(command, packageId, version);
        var psi = new ProcessStartInfo
        {
            FileName = "winget",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var arg in argList)
        {
            psi.ArgumentList.Add(arg);
        }

        var outputBuilder = new StringBuilder();
        using var process = new Process { StartInfo = psi };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (outputBuilder)
                {
                    if (outputBuilder.Length < 48 * 1024)
                    {
                        outputBuilder.AppendLine(e.Data);
                    }
                }
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (outputBuilder)
                {
                    if (outputBuilder.Length < 48 * 1024)
                    {
                        outputBuilder.AppendLine(e.Data);
                    }
                }
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var cts = new CancellationTokenSource(WingetExecutionTimeout);
        try
        {
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            return (process.ExitCode, outputBuilder.ToString().Trim());
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return (-1, "Elevated winget execution timed out.");
        }
    }
}
