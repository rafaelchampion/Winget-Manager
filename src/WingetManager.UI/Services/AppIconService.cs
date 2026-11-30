using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Windows.Management.Deployment;
using Windows.Storage;
using Windows.Storage.FileProperties;
using WingetManager.Application.Display;

namespace WingetManager.UI.Services;

public interface IAppIconService
{
    /// <summary>
    /// Returns the path of a cached PNG icon for the package, or null when none could be resolved
    /// (the UI then shows the tinted initials tile).
    /// </summary>
    Task<string?> GetIconPathAsync(string packageId, string packageName, CancellationToken ct = default);
}

/// <summary>
/// Resolves app icons in order: (1) the installed app's registry DisplayIcon / install-folder exe,
/// (2) the MSIX package logo for Store apps, (3) nothing (caller falls back to initials).
/// Results are cached on disk, including negative results, so rows never re-do the work.
/// </summary>
public sealed class AppIconService : IAppIconService
{
    private static readonly TimeSpan NegativeCacheLifetime = TimeSpan.FromDays(7);
    private const uint ThumbnailSize = 64;

    private readonly ILogger<AppIconService> _logger;
    private readonly string _cacheDirectory;
    private readonly SemaphoreSlim _concurrency = new(3, 3);
    private readonly SemaphoreSlim _indexLock = new(1, 1);

    private Dictionary<string, InstalledAppEntry>? _registryIndex;
    private Dictionary<string, string>? _msixLogoIndex;

    private sealed record InstalledAppEntry(string? DisplayIcon, string? InstallLocation);

    public AppIconService(ILogger<AppIconService> logger)
    {
        _logger = logger;
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _cacheDirectory = Path.Combine(root, "WingetManager", "icons");
        Directory.CreateDirectory(_cacheDirectory);
    }

    public async Task<string?> GetIconPathAsync(string packageId, string packageName, CancellationToken ct = default)
    {
        var key = CacheKey(packageId);
        var iconPath = Path.Combine(_cacheDirectory, key + ".png");
        var missPath = Path.Combine(_cacheDirectory, key + ".none");

        if (File.Exists(iconPath) && new FileInfo(iconPath).Length > 0)
        {
            return iconPath;
        }

        if (File.Exists(missPath) &&
            DateTime.UtcNow - File.GetLastWriteTimeUtc(missPath) < NegativeCacheLifetime)
        {
            return null;
        }

        await _concurrency.WaitAsync(ct);
        try
        {
            var resolved = await ResolveAsync(packageId, packageName, iconPath, ct);
            if (resolved)
            {
                return iconPath;
            }

            await File.WriteAllTextAsync(missPath, string.Empty, ct);
            return null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Icon lookup failed for {PackageId}", packageId);
            return null;
        }
        finally
        {
            _concurrency.Release();
        }
    }

    private async Task<bool> ResolveAsync(string packageId, string packageName, string destination, CancellationToken ct)
    {
        await EnsureIndexesAsync();

        var names = NameCandidates(packageName).ToList();

        // 1) Installed app icon (registry DisplayIcon, then an exe in the install folder).
        foreach (var name in names)
        {
            if (_registryIndex!.TryGetValue(name, out var entry))
            {
                foreach (var source in CandidateIconFiles(entry, name))
                {
                    if (await TryExtractAsync(source, destination, ct))
                    {
                        return true;
                    }
                }
            }
        }

        // 2) Store (MSIX) app: logo declared in the package manifest.
        foreach (var name in names)
        {
            if (_msixLogoIndex!.TryGetValue(name, out var logo) && await TryCopyAsync(logo, destination, ct))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> CandidateIconFiles(InstalledAppEntry entry, string normalizedName)
    {
        var fromRegistry = DisplayIconPath.Parse(entry.DisplayIcon);
        if (fromRegistry is not null && File.Exists(fromRegistry))
        {
            yield return fromRegistry;
        }

        var folder = DisplayIconPath.Parse(entry.InstallLocation);
        if (folder is null || !Directory.Exists(folder))
        {
            yield break;
        }

        string? match = null;
        try
        {
            match = Directory.EnumerateFiles(folder, "*.exe", SearchOption.TopDirectoryOnly)
                .FirstOrDefault(f =>
                {
                    var stem = Normalize(Path.GetFileNameWithoutExtension(f));
                    return stem.Length > 0 &&
                           !stem.StartsWith("unins", StringComparison.Ordinal) &&
                           (normalizedName.Contains(stem, StringComparison.Ordinal) ||
                            stem.Contains(normalizedName, StringComparison.Ordinal));
                });
        }
        catch (Exception)
        {
            // Inaccessible folder: fall through to the next tier.
        }

        if (match is not null)
        {
            yield return match;
        }
    }

    private static async Task<bool> TryExtractAsync(string sourceFile, string destination, CancellationToken ct)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(sourceFile);
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, ThumbnailSize, ThumbnailOptions.UseCurrentScale);
            if (thumbnail is null || thumbnail.Size == 0 || (thumbnail.Type != ThumbnailType.Icon && thumbnail.Type != ThumbnailType.Image))
            {
                return false;
            }

            await using (var input = thumbnail.AsStreamForRead())
            await using (var output = File.Create(destination))
            {
                await input.CopyToAsync(output, ct);
            }

            return new FileInfo(destination).Length > 0;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            TryDelete(destination);
            return false;
        }
    }

    private static async Task<bool> TryCopyAsync(string source, string destination, CancellationToken ct)
    {
        try
        {
            if (!File.Exists(source))
            {
                return false;
            }

            await using var input = File.OpenRead(source);
            await using var output = File.Create(destination);
            await input.CopyToAsync(output, ct);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            TryDelete(destination);
            return false;
        }
    }

    private async Task EnsureIndexesAsync()
    {
        if (_registryIndex is not null && _msixLogoIndex is not null)
        {
            return;
        }

        await _indexLock.WaitAsync();
        try
        {
            _registryIndex ??= await Task.Run(BuildRegistryIndex);
            _msixLogoIndex ??= await Task.Run(BuildMsixLogoIndex);
        }
        finally
        {
            _indexLock.Release();
        }
    }

    private Dictionary<string, InstalledAppEntry> BuildRegistryIndex()
    {
        var index = new Dictionary<string, InstalledAppEntry>(StringComparer.Ordinal);
        const string uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        const string uninstallWow = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

        foreach (var (hive, path) in new[]
                 {
                     (Registry.LocalMachine, uninstall),
                     (Registry.LocalMachine, uninstallWow),
                     (Registry.CurrentUser, uninstall),
                 })
        {
            try
            {
                using var root = hive.OpenSubKey(path);
                if (root is null) continue;

                foreach (var subName in root.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = root.OpenSubKey(subName);
                        var display = sub?.GetValue("DisplayName") as string;
                        if (string.IsNullOrWhiteSpace(display)) continue;

                        var key = Normalize(PackageDisplay.CleanName(display));
                        if (key.Length == 0 || index.ContainsKey(key)) continue;

                        index[key] = new InstalledAppEntry(
                            sub!.GetValue("DisplayIcon") as string,
                            sub.GetValue("InstallLocation") as string);
                    }
                    catch (Exception)
                    {
                        // Unreadable entry; skip.
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Could not read uninstall registry hive");
            }
        }

        return index;
    }

    private Dictionary<string, string> BuildMsixLogoIndex()
    {
        var index = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var manager = new PackageManager();
            foreach (var package in manager.FindPackagesForUser(string.Empty))
            {
                try
                {
                    var display = package.DisplayName;
                    var logo = package.Logo;
                    if (string.IsNullOrWhiteSpace(display) || logo is null || !logo.IsFile) continue;

                    var key = Normalize(display);
                    index.TryAdd(key, logo.LocalPath);
                }
                catch (Exception)
                {
                    // Framework / resource packages without display data.
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not enumerate MSIX packages");
        }

        return index;
    }

    private static IEnumerable<string> NameCandidates(string packageName)
    {
        var cleaned = Normalize(PackageDisplay.CleanName(packageName));
        if (cleaned.Length > 0) yield return cleaned;

        var raw = Normalize(packageName);
        if (raw.Length > 0 && raw != cleaned) yield return raw;
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    private static string CacheKey(string packageId)
    {
        var hash = SHA1.HashData(Encoding.UTF8.GetBytes(packageId.ToLowerInvariant()));
        return Convert.ToHexString(hash)[..20].ToLowerInvariant();
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { /* best effort */ }
    }
}
