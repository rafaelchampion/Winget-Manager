using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WingetManager.Application.Display;
using WingetManager.Domain.Entities;
using WingetManager.UI.Services;

namespace WingetManager.UI.ViewModels;

/// <summary>The single in-row state that replaces the old Update button.</summary>
public enum PackageRowState
{
    Idle,
    Queued,
    Active,
    Done,
    Failed
}

public partial class PackageItemViewModel : ObservableObject
{
    private static readonly string[] DerivedProperties =
    [
        nameof(Id), nameof(Name), nameof(RawName), nameof(Initials),
        nameof(InstalledVersion), nameof(AvailableVersion), nameof(Source), nameof(HasSource),
        nameof(ShowSourceChip), nameof(HasUpdate),
        nameof(InstalledVersionShort), nameof(AvailableVersionShort), nameof(VersionTooltip),
        nameof(IsMajorUpdate), nameof(IsPreview), nameof(ShowMajorBadge), nameof(ShowPreviewBadge),
        nameof(ShowUpdateButton), nameof(ShowUpToDateVersion), nameof(ShowVersionTransition),
        nameof(DoneText), nameof(OtherInstalledVersions), nameof(HasDuplicates), nameof(DuplicatesBadgeText), nameof(DuplicatesTooltip)
    ];

    private readonly IAppIconService? _iconService;
    private bool _iconRequested;

    [ObservableProperty]
    private Package _item;

    public PackageItemViewModel(Package package, bool isSelected = false, IAppIconService? iconService = null)
    {
        _item = package;
        _isSelected = isSelected;
        _iconService = iconService;
    }

    partial void OnItemChanged(Package value)
    {
        foreach (var name in DerivedProperties)
        {
            OnPropertyChanged(name);
        }
    }

    // ----- Identity & display text -------------------------------------------------------------

    public string Id => Item.Id;

    /// <summary>Display name with any trailing version stripped ("Antigravity 2.22.0" -> "Antigravity").</summary>
    public string Name => PackageDisplay.CleanName(Item.Name, Item.InstalledVersion, Item.AvailableVersion);

    /// <summary>The name exactly as winget reported it (used for search).</summary>
    public string RawName => Item.Name;

    public string InstalledVersion => Item.InstalledVersion;
    public string? AvailableVersion => Item.AvailableVersion;
    public string? Source => Item.Source;
    public bool HasSource => !string.IsNullOrWhiteSpace(Item.Source);
    public bool ShowSourceChip => PackageDisplay.ShouldShowSource(Item.Source);
    public bool HasUpdate => Item.HasUpdate;

    // ----- Duplicate installs (winget lists one row per installed copy of the same Id) ---------

    public IReadOnlyList<string> OtherInstalledVersions => Item.OtherInstalledVersions;
    public bool HasDuplicates => Item.OtherInstalledVersions.Count > 0;
    public string DuplicatesBadgeText => $"{Item.OtherInstalledVersions.Count + 1} versions installed";
    public string DuplicatesTooltip =>
        $"Also installed: {string.Join(", ", Item.OtherInstalledVersions.Select(v => PackageDisplay.HumanizeVersion(v).Full))}. " +
        "Use \"Remove older version(s)\" in the ... menu to clean up.";

    public string InstalledVersionShort => PackageDisplay.HumanizeVersion(Item.InstalledVersion).Short;
    public string AvailableVersionShort => PackageDisplay.HumanizeVersion(Item.AvailableVersion).Short;

    /// <summary>Full, untruncated versions for the tooltip.</summary>
    public string VersionTooltip => HasUpdate
        ? $"{Item.InstalledVersion} → {Item.AvailableVersion}"
        : Item.InstalledVersion;

    // ----- Badges ------------------------------------------------------------------------------

    public bool IsMajorUpdate => HasUpdate && PackageDisplay.IsMajorUpdate(Item.InstalledVersion, Item.AvailableVersion);

    public bool IsPreview => PackageDisplay.IsPreview(HasUpdate ? Item.AvailableVersion : Item.InstalledVersion, Item.Id);

    public bool ShowMajorBadge => IsMajorUpdate && State is PackageRowState.Idle or PackageRowState.Failed;

    public bool ShowPreviewBadge => IsPreview;

    // ----- Selection / policy flags ------------------------------------------------------------

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isPinned;

    [ObservableProperty]
    private bool _isExcluded;

    [ObservableProperty]
    private bool _isDetailsExpanded;

    // ----- Grouping header (shown when list is grouped by status) -------------------------------

    [ObservableProperty]
    private bool _showGroupHeader;

    [ObservableProperty]
    private string _groupHeaderTitle = string.Empty;

    [ObservableProperty]
    private int _groupHeaderCount;

    // ----- Row state ---------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsQueued))]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    [NotifyPropertyChangedFor(nameof(IsDone))]
    [NotifyPropertyChangedFor(nameof(IsFailed))]
    [NotifyPropertyChangedFor(nameof(ShowUpdateButton))]
    [NotifyPropertyChangedFor(nameof(ShowUpToDateVersion))]
    [NotifyPropertyChangedFor(nameof(ShowVersionTransition))]
    [NotifyPropertyChangedFor(nameof(ShowMajorBadge))]
    [NotifyPropertyChangedFor(nameof(ShowDetailsDrawer))]
    [NotifyPropertyChangedFor(nameof(ShowSecondaryId))]
    private PackageRowState _state = PackageRowState.Idle;

    public bool IsIdle => State == PackageRowState.Idle;
    public bool IsQueued => State == PackageRowState.Queued;
    public bool IsActive => State == PackageRowState.Active;
    public bool IsDone => State == PackageRowState.Done;
    public bool IsFailed => State == PackageRowState.Failed;

    public bool ShowUpdateButton => HasUpdate && State == PackageRowState.Idle;
    public bool ShowVersionTransition => HasUpdate && State is not PackageRowState.Done;
    public bool ShowUpToDateVersion => !HasUpdate;
    public bool ShowSecondaryId => State != PackageRowState.Failed;
    public bool ShowDetailsDrawer => State == PackageRowState.Failed && IsDetailsExpanded;

    partial void OnIsDetailsExpandedChanged(bool value) => OnPropertyChanged(nameof(ShowDetailsDrawer));

    [ObservableProperty]
    private double _upgradePercentage;

    [ObservableProperty]
    private bool _isUpgradeIndeterminate = true;

    /// <summary>Short verb shown while an update is running ("Downloading…", "Installing…").</summary>
    [ObservableProperty]
    private string _activeText = string.Empty;

    /// <summary>"Updated to 4.0.1"; set when the row reaches Done, so it survives the post-update refresh.</summary>
    [ObservableProperty]
    private string _updatedToVersion = string.Empty;

    public string DoneText => string.IsNullOrEmpty(UpdatedToVersion) ? "Updated" : $"Updated to {UpdatedToVersion}";

    partial void OnUpdatedToVersionChanged(string value) => OnPropertyChanged(nameof(DoneText));

    /// <summary>Plain-language failure sentence.</summary>
    [ObservableProperty]
    private string _failureMessage = string.Empty;

    /// <summary>Raw output for the collapsed diagnostics drawer.</summary>
    [ObservableProperty]
    private string _diagnostics = string.Empty;

    [RelayCommand]
    private void ToggleDetails() => IsDetailsExpanded = !IsDetailsExpanded;

    public string BuildDiagnosticReport()
        => UpgradeFailureMessages.FormatDiagnosticReport(Name, Id, Diagnostics);

    /// <summary>Applies the effects of a successful upgrade without waiting for a rescan.</summary>
    public void MarkUpgraded(string? newVersion)
    {
        var version = !string.IsNullOrWhiteSpace(newVersion) ? newVersion : Item.AvailableVersion;
        if (string.IsNullOrWhiteSpace(version)) return;

        UpdatedToVersion = PackageDisplay.HumanizeVersion(version).Short;
        Item = Item with
        {
            InstalledVersion = version ?? Item.InstalledVersion,
            AvailableVersion = null
        };
    }

    public void UpdateUpgradeProgress(UpgradeProgress progress)
    {
        switch (progress.State)
        {
            case UpgradeState.Queued:
                State = PackageRowState.Queued;
                break;

            case UpgradeState.Downloading:
            case UpgradeState.Installing:
                State = PackageRowState.Active;
                ActiveText = progress.State == UpgradeState.Downloading ? "Downloading…" : "Installing…";
                UpgradePercentage = progress.ProgressPercentage;
                IsUpgradeIndeterminate = progress.ProgressPercentage <= 0;
                break;

            case UpgradeState.Completed:
                MarkUpgraded(null);
                State = PackageRowState.Done;
                break;

            case UpgradeState.Failed:
                Diagnostics = UpgradeFailureMessages.SanitizeDiagnosticLog(progress.StatusMessage);
                FailureMessage = UpgradeFailureMessages.Describe(progress.StatusMessage);
                IsDetailsExpanded = false;
                State = PackageRowState.Failed;
                break;

            case UpgradeState.Cancelled:
                // The package still has its update available; go back to the normal Update button.
                State = PackageRowState.Idle;
                break;
        }
    }

    // ----- Icon --------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIcon))]
    private ImageSource? _iconSource;

    public bool HasIcon => IconSource is not null;

    public string Initials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Name)) return "?";
            var parts = Name.Split([' ', '.', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1)
            {
                return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0].ToUpperInvariant();
            }
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        }
    }

    /// <summary>Loads the icon once, the first time the row is realized by the list.</summary>
    public async Task EnsureIconAsync()
    {
        if (_iconRequested || _iconService is null) return;
        _iconRequested = true;

        try
        {
            var path = await _iconService.GetIconPathAsync(Item.Id, Item.Name);
            if (path is not null)
            {
                IconSource = new BitmapImage(new Uri(path)) { DecodePixelWidth = 64 };
            }
        }
        catch (Exception)
        {
            // Icons are decorative; the initials tile stays in place.
        }
    }

    public override string ToString() =>
        HasUpdate ? $"{Name}, update available {AvailableVersionShort}" : $"{Name}, {InstalledVersionShort}";
}
