using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using WingetManager.Application.Display;
using WingetManager.Domain.Entities;

namespace WingetManager.UI.ViewModels;

public partial class UpgradeProgressItemViewModel : ObservableObject
{
    [ObservableProperty]
    private string _packageId = string.Empty;

    [ObservableProperty]
    private string _packageName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFailed))]
    [NotifyPropertyChangedFor(nameof(ShowDiagnosticDrawer))]
    private UpgradeState _state = UpgradeState.Queued;

    [ObservableProperty]
    private double _progressPercentage;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _friendlyFailureMessage = string.Empty;

    [ObservableProperty]
    private string _diagnosticLog = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDiagnosticDrawer))]
    private bool _isDiagnosticsExpanded;

    [ObservableProperty]
    private bool _isIndeterminate = true;

    [ObservableProperty]
    private bool _canCancel = true;

    [ObservableProperty]
    private bool _canRetry;

    [ObservableProperty]
    private bool _isFinished;

    [ObservableProperty]
    private Visibility _cancelVisibility = Visibility.Visible;

    [ObservableProperty]
    private Visibility _dismissVisibility = Visibility.Collapsed;

    public bool IsFailed => State == UpgradeState.Failed;
    public bool ShowDiagnosticDrawer => IsFailed && IsDiagnosticsExpanded;

    public CancellationTokenSource CancellationTokenSource { get; set; } = new();

    [RelayCommand]
    private void ToggleDiagnostics() => IsDiagnosticsExpanded = !IsDiagnosticsExpanded;

    public string BuildDiagnosticReport()
        => UpgradeFailureMessages.FormatDiagnosticReport(PackageName, PackageId, DiagnosticLog);

    public void UpdateProgress(UpgradeProgress progress)
    {
        State = progress.State;
        ProgressPercentage = progress.ProgressPercentage;
        if (progress.State == UpgradeState.Failed)
        {
            FriendlyFailureMessage = UpgradeFailureMessages.Describe(progress.StatusMessage);
            DiagnosticLog = UpgradeFailureMessages.SanitizeDiagnosticLog(progress.StatusMessage);
            StatusMessage = FriendlyFailureMessage;
        }
        else
        {
            StatusMessage = progress.StatusMessage ?? progress.State.ToString();
        }

        IsIndeterminate = progress.ProgressPercentage <= 0 &&
            progress.State != UpgradeState.Queued &&
            progress.State != UpgradeState.Completed &&
            progress.State != UpgradeState.Failed &&
            progress.State != UpgradeState.Cancelled;
        CanCancel = progress.State == UpgradeState.Queued ||
            progress.State == UpgradeState.Downloading ||
            progress.State == UpgradeState.Installing;
        CanRetry = progress.State == UpgradeState.Failed || progress.State == UpgradeState.Cancelled;
        IsFinished = progress.State == UpgradeState.Completed || progress.State == UpgradeState.Failed || progress.State == UpgradeState.Cancelled;

        CancelVisibility = CanCancel ? Visibility.Visible : Visibility.Collapsed;
        DismissVisibility = IsFinished ? Visibility.Visible : Visibility.Collapsed;
    }
}
