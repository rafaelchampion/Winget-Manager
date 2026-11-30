using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using WingetManager.Application.Display;
using WingetManager.Application.Services;
using WingetManager.Application.UseCases;
using WingetManager.Domain.Entities;
using WingetManager.UI.Services;

namespace WingetManager.UI.ViewModels;

public partial class AppsViewModel : ObservableObject
{
    private readonly IPackageCacheService _cacheService;
    private readonly ScanForUpgradesUseCase _scanUseCase;
    private readonly UpgradePackagesUseCase _upgradeUseCase;
    private readonly ManageExclusionsUseCase _exclusionsUseCase;
    private readonly ManageVersionPinsUseCase _pinsUseCase;
    private readonly UpgradeQueueViewModel _queueViewModel;
    private readonly IAppIconService _iconService;
    private readonly RemoveOlderVersionsUseCase _removeOlderUseCase;
    private readonly ILocalizationService _localizationService;
    private readonly ILogger<AppsViewModel> _logger;

    public UpgradeQueueViewModel QueueViewModel => _queueViewModel;

    private List<PackageItemViewModel> _allPackages = [];
    private DispatcherQueue? _dispatcherQueue;

    [ObservableProperty]
    private ObservableCollection<PackageItemViewModel> _filteredPackages = [];

    [ObservableProperty]
    private string _searchFilter = string.Empty;

    [ObservableProperty]
    private string _selectedFilter = "Updates"; // "Updates" is default landing tab, "All", "Protected"

    [ObservableProperty]
    private string _sortBy = "Name"; // "Name", "Version", "Source"

    [ObservableProperty]
    private string _groupBy = "None"; // "None", "Status"

    [ObservableProperty]
    private bool _showAllUpToDateEmptyState;

    [ObservableProperty]
    private bool _showNoResultsEmptyState;

    [ObservableProperty]
    private string _allUpToDateTitle = string.Empty;

    [ObservableProperty]
    private string _allUpToDateSubtitle = string.Empty;

    [ObservableProperty]
    private string _selectedCountText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHeroScanning))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpdatesAvailable))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpToDate))]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isUpgrading;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _lastScannedText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHeroScanning))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpdatesAvailable))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpToDate))]
    private int _totalAppsCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHeroScanning))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpdatesAvailable))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpToDate))]
    private int _updatesAvailableCount;

    [ObservableProperty]
    private int _protectedCount;

    [ObservableProperty]
    private int _selectedCount;

    [ObservableProperty]
    private bool _hasSelectedPackages;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHeroScanning))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpdatesAvailable))]
    [NotifyPropertyChangedFor(nameof(ShowHeroUpToDate))]
    private bool _hasUpdates;

    public bool ShowHeroScanning => IsScanning;
    public bool ShowHeroUpdatesAvailable => !IsScanning && HasUpdates && UpdatesAvailableCount > 0;
    public bool ShowHeroUpToDate => !IsScanning && (!HasUpdates || UpdatesAvailableCount == 0);



    [ObservableProperty]
    private string _infoBarTitle = string.Empty;

    [ObservableProperty]
    private string _infoBarMessage = string.Empty;

    [ObservableProperty]
    private bool _isInfoBarOpen;

    // Localized string getters for UI binding
    public string FilterUpdatesText => _localizationService.GetString("FilterUpdates");
    public string FilterAllText => _localizationService.GetString("FilterAll");
    public string FilterProtectedText => _localizationService.GetString("FilterProtected");
    public string SortLabelText => _localizationService.GetString("SortLabel");
    public string SortByNameText => _localizationService.GetString("SortByName");
    public string SortByVersionText => _localizationService.GetString("SortByVersion");
    public string SortBySourceText => _localizationService.GetString("SortBySource");
    public string GroupLabelText => _localizationService.GetString("GroupLabel");
    public string GroupNoneText => _localizationService.GetString("GroupNone");
    public string GroupStatusText => _localizationService.GetString("GroupStatus");
    public string GroupUpdatesText => _localizationService.GetString("GroupUpdates");
    public string GroupUpToDateText => _localizationService.GetString("GroupUpToDate");
    public string GroupProtectedText => _localizationService.GetString("GroupProtected");
    public string UpdateSelectedButtonText => _localizationService.GetString("UpdateSelected");
    public string ClearSelectionButtonText => _localizationService.GetString("ClearSelection");
    public string CheckUpdatesButtonText => _localizationService.GetString("CheckUpdates");
    public string NoAppsFoundTitle => _localizationService.GetString("NoAppsFound");
    public string NoAppsFoundSubtitle => _localizationService.GetString("NoAppsFoundSubtitle");

    public AppsViewModel(
        IPackageCacheService cacheService,
        ScanForUpgradesUseCase scanUseCase,
        UpgradePackagesUseCase upgradeUseCase,
        ManageExclusionsUseCase exclusionsUseCase,
        ManageVersionPinsUseCase pinsUseCase,
        UpgradeQueueViewModel queueViewModel,
        IAppIconService iconService,
        RemoveOlderVersionsUseCase removeOlderUseCase,
        ILocalizationService localizationService,
        ILogger<AppsViewModel> logger)
    {
        _removeOlderUseCase = removeOlderUseCase;
        _cacheService = cacheService;
        _scanUseCase = scanUseCase;
        _upgradeUseCase = upgradeUseCase;
        _exclusionsUseCase = exclusionsUseCase;
        _pinsUseCase = pinsUseCase;
        _queueViewModel = queueViewModel;
        _iconService = iconService;
        _localizationService = localizationService;
        _logger = logger;

        _queueViewModel.ProgressReported += OnUpgradeProgressReported;
    }

    public void InitializeDispatcher(DispatcherQueue dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;
        _queueViewModel.InitializeDispatcher(dispatcherQueue);
    }

    private void RunOnUIThread(Action action)
    {
        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() => action());
        }
        else
        {
            action();
        }
    }

    public async Task InitializeAsync()
    {
        // 1. Fast Stale-while-revalidate: load snapshot from local cache immediately
        await LoadCachedSnapshotAsync();

        // 2. Non-blocking background rescan for fresh updates and newly installed apps
        _ = Task.Run(async () =>
        {
            try
            {
                await ExecuteScanAsync(forceRefresh: true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Background rescan encountered an issue");
            }
        });
    }

    private async Task LoadCachedSnapshotAsync()
    {
        try
        {
            var snapshot = await _cacheService.GetCachedSnapshotAsync();
            var exclusions = await _exclusionsUseCase.GetExclusionsAsync();
            var pins = await _pinsUseCase.GetPinsAsync();
            var pinnedSet = new HashSet<string>(pins.Select(p => p.PackageId), StringComparer.OrdinalIgnoreCase);
            var excludedSet = new HashSet<string>(exclusions, StringComparer.OrdinalIgnoreCase);

            var merged = PackageDeduplicator.MergeByPackageId(snapshot.InstalledPackages, snapshot.UpgradablePackages);

            var viewModels = new List<PackageItemViewModel>();
            foreach (var pkg in merged)
            {
                var packageToUse = pkg;

                var vm = new PackageItemViewModel(packageToUse, iconService: _iconService)
                {
                    IsPinned = pinnedSet.Contains(pkg.Id),
                    IsExcluded = excludedSet.Contains(pkg.Id)
                };
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(PackageItemViewModel.IsSelected))
                    {
                        UpdateSelectedCount();
                    }
                };
                viewModels.Add(vm);
            }

            RunOnUIThread(() =>
            {
                _allPackages = SortPackages(viewModels);
                UpdateCounts();
                ApplyFilter();
                UpdateLastScannedText(snapshot.UpgradesScannedAt ?? snapshot.InstalledPackagesScannedAt);
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load cached package snapshot");
        }
    }

    [RelayCommand]
    public async Task ScanAsync()
    {
        await ExecuteScanAsync(forceRefresh: true);
    }

    public async Task ExecuteScanAsync(bool forceRefresh = false)
    {
        if (IsScanning) return;

        RunOnUIThread(() =>
        {
            IsScanning = true;
            StatusMessage = _localizationService.GetString("CheckingUpdates");
            IsInfoBarOpen = false;
        });

        try
        {
            // Scan installed packages and upgrades
            var installedTask = _cacheService.GetInstalledPackagesAsync(forceRefresh);
            var upgradesTask = _scanUseCase.ExecuteAsync(forceRefresh);

            await Task.WhenAll(installedTask, upgradesTask);

            var installed = await installedTask;
            var upgrades = await upgradesTask;

            var exclusions = await _exclusionsUseCase.GetExclusionsAsync();
            var pins = await _pinsUseCase.GetPinsAsync();
            var pinnedSet = new HashSet<string>(pins.Select(p => p.PackageId), StringComparer.OrdinalIgnoreCase);
            var excludedSet = new HashSet<string>(exclusions, StringComparer.OrdinalIgnoreCase);

            var merged = PackageDeduplicator.MergeByPackageId(installed, upgrades);

            var newVms = new List<PackageItemViewModel>();
            foreach (var pkg in merged)
            {
                var packageToUse = pkg;

                // Preserve any existing selection state if package was already listed
                var existing = _allPackages.FirstOrDefault(p => string.Equals(p.Id, pkg.Id, StringComparison.OrdinalIgnoreCase));
                bool isSelected = existing?.IsSelected ?? false;

                var vm = new PackageItemViewModel(packageToUse, isSelected, _iconService)
                {
                    IsPinned = pinnedSet.Contains(pkg.Id),
                    IsExcluded = excludedSet.Contains(pkg.Id)
                };

                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(PackageItemViewModel.IsSelected))
                    {
                        UpdateSelectedCount();
                    }
                };

                newVms.Add(vm);
            }

            RunOnUIThread(() =>
            {
                _allPackages = SortPackages(newVms);
                UpdateCounts();
                ApplyFilter();
                UpdateLastScannedText(_cacheService.UpgradesScannedAt ?? DateTimeOffset.UtcNow);
                StatusMessage = UpdatesAvailableCount > 0 
                    ? $"{UpdatesAvailableCount} update(s) available" 
                    : _localizationService.GetString("AllUpToDate", TotalAppsCount);
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to scan for updates");
            RunOnUIThread(() =>
            {
                StatusMessage = "Scan failed";
                InfoBarTitle = "Update Check Error";
                InfoBarMessage = ex.Message;
                IsInfoBarOpen = true;
            });
        }
        finally
        {
            RunOnUIThread(() =>
            {
                IsScanning = false;
            });
        }
    }

    private List<PackageItemViewModel> SortPackages(List<PackageItemViewModel> list)
    {
        return SortBy switch
        {
            "Version" => list.OrderByDescending(p => p.AvailableVersion ?? p.InstalledVersion, VersionComparer.Instance)
                             .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                             .ToList(),
            "Source" => list.OrderBy(p => p.Source ?? "winget", StringComparer.OrdinalIgnoreCase)
                            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                            .ToList(),
            _ => list.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    private void UpdateCounts()
    {
        TotalAppsCount = _allPackages.Count;
        UpdatesAvailableCount = _allPackages.Count(p => p.HasUpdate && !p.IsExcluded && !p.IsPinned);
        ProtectedCount = _allPackages.Count(p => p.IsPinned || p.IsExcluded);
        HasUpdates = UpdatesAvailableCount > 0;
        UpdateEmptyStateVisibility();
    }

    private void UpdateLastScannedText(DateTimeOffset? timestamp)
    {
        if (!timestamp.HasValue)
        {
            LastScannedText = string.Empty;
            UpdateEmptyStateVisibility();
            return;
        }

        var local = timestamp.Value.ToLocalTime();
        var elapsed = DateTimeOffset.Now - local;

        if (elapsed.TotalMinutes < 2)
        {
            LastScannedText = "Checked just now";
        }
        else if (elapsed.TotalHours < 1)
        {
            LastScannedText = $"Checked {Math.Max(1, (int)elapsed.TotalMinutes)}m ago";
        }
        else if (elapsed.TotalHours < 24)
        {
            LastScannedText = $"Checked {(int)elapsed.TotalHours}h ago";
        }
        else
        {
            LastScannedText = $"Checked {local:d MMM}";
        }

        UpdateEmptyStateVisibility();
    }

    partial void OnSearchFilterChanged(string value)
    {
        ApplyFilter();
    }

    partial void OnSortByChanged(string value)
    {
        ApplyFilter();
    }

    partial void OnGroupByChanged(string value)
    {
        ApplyFilter();
    }

    partial void OnSelectedFilterChanged(string value)
    {
        ApplyFilter();
    }

    [RelayCommand]
    public void SetFilter(string filter)
    {
        if (SelectedFilter != filter)
        {
            SelectedFilter = filter;
        }
    }

    private void ApplyFilter()
    {
        IEnumerable<PackageItemViewModel> filtered = _allPackages;

        // Apply filter chip
        if (SelectedFilter == "Updates")
        {
            filtered = filtered.Where(p => p.HasUpdate && !p.IsExcluded && !p.IsPinned);
        }
        else if (SelectedFilter == "Protected")
        {
            filtered = filtered.Where(p => p.IsPinned || p.IsExcluded);
        }

        // Apply search query
        if (!string.IsNullOrWhiteSpace(SearchFilter))
        {
            filtered = filtered.Where(p =>
                p.Name.Contains(SearchFilter, StringComparison.OrdinalIgnoreCase) ||
                p.RawName.Contains(SearchFilter, StringComparison.OrdinalIgnoreCase) ||
                p.Id.Contains(SearchFilter, StringComparison.OrdinalIgnoreCase) ||
                (p.Source != null && p.Source.Contains(SearchFilter, StringComparison.OrdinalIgnoreCase)));
        }

        var sorted = SortPackages(filtered.ToList());

        if (GroupBy == "Status")
        {
            // Reset headers first
            foreach (var item in sorted)
            {
                item.ShowGroupHeader = false;
                item.GroupHeaderTitle = string.Empty;
                item.GroupHeaderCount = 0;
            }

            var updatesGroup = sorted.Where(p => p.HasUpdate && !p.IsExcluded && !p.IsPinned).ToList();
            var upToDateGroup = sorted.Where(p => !p.HasUpdate && !p.IsExcluded && !p.IsPinned).ToList();
            var protectedGroup = sorted.Where(p => p.IsPinned || p.IsExcluded).ToList();

            var result = new List<PackageItemViewModel>();

            void AddGroup(List<PackageItemViewModel> groupItems, string title)
            {
                if (groupItems.Count == 0) return;
                groupItems[0].ShowGroupHeader = true;
                groupItems[0].GroupHeaderTitle = title;
                groupItems[0].GroupHeaderCount = groupItems.Count;
                result.AddRange(groupItems);
            }

            AddGroup(updatesGroup, GroupUpdatesText);
            AddGroup(upToDateGroup, GroupUpToDateText);
            AddGroup(protectedGroup, GroupProtectedText);

            FilteredPackages = new ObservableCollection<PackageItemViewModel>(result);
        }
        else
        {
            foreach (var item in sorted)
            {
                item.ShowGroupHeader = false;
            }
            FilteredPackages = new ObservableCollection<PackageItemViewModel>(sorted);
        }

        UpdateSelectedCount();
        UpdateEmptyStateVisibility();
    }

    private void UpdateEmptyStateVisibility()
    {
        ShowAllUpToDateEmptyState = SelectedFilter == "Updates" && UpdatesAvailableCount == 0 && string.IsNullOrWhiteSpace(SearchFilter);
        ShowNoResultsEmptyState = FilteredPackages.Count == 0 && !ShowAllUpToDateEmptyState;
        AllUpToDateTitle = _localizationService.GetString("AllUpToDate", TotalAppsCount);
        var scannedText = string.IsNullOrEmpty(LastScannedText) ? "recently" : LastScannedText;
        AllUpToDateSubtitle = _localizationService.GetString("AllUpToDateSubtitle", scannedText);
    }

    private void UpdateSelectedCount()
    {
        SelectedCount = FilteredPackages.Count(p => p.IsSelected);
        HasSelectedPackages = SelectedCount > 0;
        SelectedCountText = _localizationService.GetString("SelectedCountBar", SelectedCount);
    }

    [RelayCommand]
    public void SelectAll()
    {
        foreach (var p in FilteredPackages)
        {
            p.IsSelected = true;
        }
        UpdateSelectedCount();
    }

    [RelayCommand]
    public void DeselectAll()
    {
        foreach (var p in FilteredPackages)
        {
            p.IsSelected = false;
        }
        UpdateSelectedCount();
    }

    [RelayCommand]
    public async Task UpgradeAllUpdatesAsync()
    {
        var updatable = _allPackages.Where(p => p.HasUpdate && !p.IsExcluded && !p.IsPinned).ToList();
        if (updatable.Count == 0 || IsUpgrading) return;

        await UpgradePackageListAsync(updatable);
    }

    [RelayCommand]
    public async Task UpgradeSelectedAsync()
    {
        var selected = FilteredPackages.Where(p => p.IsSelected).ToList();
        if (selected.Count == 0 || IsUpgrading) return;

        await UpgradePackageListAsync(selected);
    }

    [RelayCommand]
    public async Task UpgradeSingleAsync(PackageItemViewModel? package)
    {
        if (package == null || IsUpgrading) return;
        await UpgradePackageListAsync([package]);
    }

    private async Task UpgradePackageListAsync(IReadOnlyList<PackageItemViewModel> packagesToUpgrade)
    {
        if (packagesToUpgrade.Count == 0) return;

        RunOnUIThread(() =>
        {
            IsUpgrading = true;
            StatusMessage = $"Upgrading {packagesToUpgrade.Count} package(s)...";
        });

        var tasks = new List<UpgradePackageTask>();
        foreach (var pkg in packagesToUpgrade)
        {
            var cts = new CancellationTokenSource();
            _queueViewModel.EnqueuePackage(pkg.Id, pkg.Name, cts);
            tasks.Add(new UpgradePackageTask(pkg.Id, cts.Token));
        }

        var progress = new Progress<UpgradeProgress>(report =>
        {
            _queueViewModel.ReportProgress(report);
        });

        try
        {
            var results = await _upgradeUseCase.ExecuteAsync(tasks, progress);
            int successful = results.Count(r => r.Success);
            int failed = results.Count(r => !r.Success);

            RunOnUIThread(() =>
            {
                InfoBarTitle = "Upgrade Complete";
                InfoBarMessage = successful > 0 
                    ? $"{successful} app(s) upgraded successfully{(failed > 0 ? $", {failed} failed" : "")}."
                    : "No packages were upgraded.";
                IsInfoBarOpen = true;

                // Successfully upgraded rows move to their Done state with the new version.
                foreach (var result in results.Where(r => r.Success))
                {
                    var row = _allPackages.FirstOrDefault(p => string.Equals(p.Id, result.PackageId, StringComparison.OrdinalIgnoreCase));
                    if (row == null) continue;

                    row.MarkUpgraded(result.NewVersion);
                    row.IsSelected = false;
                }

                _allPackages = SortPackages(_allPackages);
                UpdateCounts();
                ApplyFilter();
                StatusMessage = $"{successful} upgraded successfully";
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Upgrade operation failed");
            RunOnUIThread(() =>
            {
                InfoBarTitle = "Upgrade Error";
                InfoBarMessage = ex.Message;
                IsInfoBarOpen = true;
            });
        }
        finally
        {
            RunOnUIThread(() =>
            {
                IsUpgrading = false;
            });
        }
    }

    [RelayCommand]
    public async Task RemoveOlderVersionsAsync(PackageItemViewModel? package)
    {
        if (package == null || package.OtherInstalledVersions.Count == 0 || IsUpgrading || IsScanning) return;

        RunOnUIThread(() =>
        {
            IsUpgrading = true;
            StatusMessage = $"Removing older versions of {package.Name}...";
            IsInfoBarOpen = false;
        });

        string resultTitle;
        string resultMessage;

        try
        {
            var result = await _removeOlderUseCase.ExecuteAsync(package.Item);

            if (result.AllSucceeded)
            {
                resultTitle = "Older versions removed";
                resultMessage = $"{package.Name}: removed {string.Join(", ", result.Removed)}.";
            }
            else
            {
                var first = result.Failed[0];
                resultTitle = "Couldn't remove every older version";
                resultMessage = $"{package.Name} {first.Version}: {UpgradeFailureMessages.Describe(first.Error)} ({first.Error})";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove older versions of {PackageId}", package.Id);
            resultTitle = "Remove older versions failed";
            resultMessage = ex.Message;
        }
        finally
        {
            RunOnUIThread(() => IsUpgrading = false);
        }

        // Re-read what is actually installed now; the extra rows disappear on their own.
        await ExecuteScanAsync(forceRefresh: true);

        RunOnUIThread(() =>
        {
            InfoBarTitle = resultTitle;
            InfoBarMessage = resultMessage;
            IsInfoBarOpen = true;
        });
    }

    [RelayCommand]
    public async Task TogglePinAsync(PackageItemViewModel? package)
    {
        if (package == null) return;

        try
        {
            if (package.IsPinned)
            {
                await _pinsUseCase.UnpinVersionAsync(package.Id);
                package.IsPinned = false;
            }
            else
            {
                await _pinsUseCase.PinVersionAsync(package.Id, package.InstalledVersion, "Pinned from Apps");
                package.IsPinned = true;
            }

            _allPackages = SortPackages(_allPackages);
            UpdateCounts();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle pin for {PackageId}", package.Id);
        }
    }

    [RelayCommand]
    public async Task ToggleExclusionAsync(PackageItemViewModel? package)
    {
        if (package == null) return;

        try
        {
            if (package.IsExcluded)
            {
                await _exclusionsUseCase.RemoveExclusionAsync(package.Id);
                package.IsExcluded = false;
            }
            else
            {
                await _exclusionsUseCase.AddExclusionAsync(package.Id);
                package.IsExcluded = true;
            }

            _allPackages = SortPackages(_allPackages);
            UpdateCounts();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle exclusion for {PackageId}", package.Id);
        }
    }

    private void OnUpgradeProgressReported(UpgradeProgress progress)
    {
        RunOnUIThread(() =>
        {
            var package = _allPackages.FirstOrDefault(p =>
                string.Equals(p.Id, progress.PackageId, StringComparison.OrdinalIgnoreCase));
            package?.UpdateUpgradeProgress(progress);
        });
    }
}
