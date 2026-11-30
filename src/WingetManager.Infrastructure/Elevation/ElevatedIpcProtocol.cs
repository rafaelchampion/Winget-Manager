using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WingetManager.Infrastructure.Elevation;

public sealed record ElevatedIpcRequest(
    string Command,
    string PackageId,
    string Token,
    string? Version = null);

public sealed record ElevatedIpcResponse(
    bool Success,
    int ExitCode,
    string? Message = null,
    string? Output = null);

public static partial class ElevatedIpcProtocol
{
    public const int MaxMessageBytes = 64 * 1024;
    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan IoTimeout = TimeSpan.FromSeconds(10);

    private static readonly HashSet<string> AllowedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "upgrade",
        "install",
        "uninstall"
    };

    private static readonly Regex ValidPackageIdRegex = PackageIdPattern();
    private static readonly Regex ValidVersionRegex = VersionPattern();
    private static readonly Regex ValidPipeNameRegex = PipeNamePattern();
    private static readonly Regex ValidTokenRegex = TokenPattern();

    public static bool TryValidateCommand(string? command, out string normalizedCommand)
    {
        normalizedCommand = string.Empty;
        if (string.IsNullOrWhiteSpace(command))
        {
            return false;
        }

        var trimmed = command.Trim().ToLowerInvariant();
        if (!AllowedCommands.Contains(trimmed))
        {
            return false;
        }

        normalizedCommand = trimmed;
        return true;
    }

    public static bool TryValidatePackageId(string? packageId, out string normalizedPackageId)
    {
        normalizedPackageId = string.Empty;
        if (string.IsNullOrWhiteSpace(packageId))
        {
            return false;
        }

        var trimmed = packageId.Trim();
        if (trimmed.Contains("..", StringComparison.Ordinal) || !ValidPackageIdRegex.IsMatch(trimmed))
        {
            return false;
        }

        normalizedPackageId = trimmed;
        return true;
    }

    public static bool TryValidateOptionalVersion(string? version, out string? normalizedVersion)
    {
        normalizedVersion = null;
        if (string.IsNullOrWhiteSpace(version))
        {
            return true;
        }

        var trimmed = version.Trim();
        if (trimmed.Contains("..", StringComparison.Ordinal) || !ValidVersionRegex.IsMatch(trimmed))
        {
            return false;
        }

        normalizedVersion = trimmed;
        return true;
    }

    public static bool TryValidatePipeName(string? pipeName)
        => !string.IsNullOrWhiteSpace(pipeName) && ValidPipeNameRegex.IsMatch(pipeName.Trim());

    public static bool TryValidateToken(string? token)
        => !string.IsNullOrWhiteSpace(token) && ValidTokenRegex.IsMatch(token.Trim());

    public static bool FixedTimeTokenEquals(string? left, string? right)
    {
        if (!TryValidateToken(left) || !TryValidateToken(right))
        {
            return false;
        }

        var a = Encoding.ASCII.GetBytes(left!.Trim().ToUpperInvariant());
        var b = Encoding.ASCII.GetBytes(right!.Trim().ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(a, b);
    }

    public static string GeneratePipeName() => $"WingetManager.Elevated.{Guid.NewGuid():N}";

    public static string GenerateToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// Builds a least-privilege Named Pipe ACL allowing only the current user SID,
    /// Administrators, and LocalSystem while explicitly denying network and anonymous access.
    /// </summary>
    public static PipeSecurity CreateUserScopedPipeSecurity()
    {
        var security = new PipeSecurity();

        using var identity = WindowsIdentity.GetCurrent();
        if (identity.User != null)
        {
            security.AddAccessRule(new PipeAccessRule(
                identity.User,
                PipeAccessRights.FullControl,
                AccessControlType.Allow));
        }

        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));

        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));

        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Deny));

        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.AnonymousSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Deny));

        return security;
    }

    public static IReadOnlyList<string> BuildWingetArguments(string command, string packageId, string? version = null)
    {
        if (!TryValidateCommand(command, out var cmd))
        {
            throw new ArgumentException($"Unauthorized command '{command}'.", nameof(command));
        }

        if (!TryValidatePackageId(packageId, out var cleanId))
        {
            throw new ArgumentException($"Invalid package ID '{packageId}'.", nameof(packageId));
        }

        if (!TryValidateOptionalVersion(version, out var cleanVersion))
        {
            throw new ArgumentException($"Invalid package version '{version}'.", nameof(version));
        }

        var args = new List<string> { cmd, "--id", cleanId, "--exact" };
        if (!string.IsNullOrEmpty(cleanVersion))
        {
            args.Add("--version");
            args.Add(cleanVersion);
        }

        if (cmd is "upgrade" or "install")
        {
            args.Add("--accept-source-agreements");
            args.Add("--accept-package-agreements");
        }

        args.Add("--disable-interactivity");
        return args;
    }

    public static async Task WriteMessageAsync<T>(Stream stream, T payload, CancellationToken ct = default)
    {
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        if (jsonBytes.Length > MaxMessageBytes)
        {
            throw new InvalidOperationException($"IPC payload exceeds maximum size of {MaxMessageBytes} bytes.");
        }

        byte[] lengthPrefix = BitConverter.GetBytes(jsonBytes.Length);
        await stream.WriteAsync(lengthPrefix, ct).ConfigureAwait(false);
        await stream.WriteAsync(jsonBytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    public static async Task<T?> ReadMessageAsync<T>(Stream stream, CancellationToken ct = default)
    {
        byte[] lengthPrefix = new byte[4];
        await ReadExactlyAsync(stream, lengthPrefix, ct).ConfigureAwait(false);

        int length = BitConverter.ToInt32(lengthPrefix, 0);
        if (length <= 0 || length > MaxMessageBytes)
        {
            throw new InvalidDataException($"Invalid IPC message length: {length}.");
        }

        byte[] buffer = new byte[length];
        await ReadExactlyAsync(stream, buffer, ct).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(buffer);
    }

    private static async Task ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), ct).ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException("IPC pipe closed before message completed.");
            }
            offset += read;
        }
    }

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9.\-_+]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex PackageIdPattern();

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9.\-_+]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"^WingetManager\.Elevated\.[a-fA-F0-9]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex PipeNamePattern();

    [GeneratedRegex(@"^[a-fA-F0-9]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
