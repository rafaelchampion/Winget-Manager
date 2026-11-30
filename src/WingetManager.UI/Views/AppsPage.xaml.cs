using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using WingetManager.UI.ViewModels;

namespace WingetManager.UI.Views;

public sealed partial class AppsPage : Page
{
    public AppsViewModel ViewModel { get; }

    public AppsPage()
    {
        ViewModel = ((App)Microsoft.UI.Xaml.Application.Current).Services.GetRequiredService<AppsViewModel>();
        InitializeComponent();
        Loaded += OnPageLoaded;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.InitializeDispatcher(DispatcherQueue);
        await ViewModel.InitializeAsync();
    }

    private void OnFilterAllClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.SetFilter("All");
    }

    private void OnFilterUpdatesClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.SetFilter("Updates");
    }

    private void OnFilterProtectedClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.SetFilter("Protected");
    }

    private void OnUpgradeItemClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is PackageItemViewModel package)
        {
            ViewModel.UpgradeSingleCommand.Execute(package);
        }
    }

    /// <summary>Icons load only for rows the list actually realizes (virtualization keeps this cheap).</summary>
    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not PackageItemViewModel package)
        {
            return;
        }

        _ = package.EnsureIconAsync();
    }

    /// <summary>
    /// Row keyboard shortcuts while a row itself has focus: Enter updates (or retries), Space toggles selection.
    /// Controls inside the row keep their normal key behavior.
    /// </summary>
    private void OnListKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.OriginalSource is not ListViewItem { Content: PackageItemViewModel package })
        {
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Enter when package.ShowUpdateButton || package.IsFailed:
                ViewModel.UpgradeSingleCommand.Execute(package);
                e.Handled = true;
                break;

            case VirtualKey.Space:
                package.IsSelected = !package.IsSelected;
                e.Handled = true;
                break;
        }
    }

    private async void OnRemoveOlderVersionsClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not PackageItemViewModel package || !package.HasDuplicates)
        {
            return;
        }

        var older = string.Join(", ", package.OtherInstalledVersions);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Remove older versions of {package.Name}?",
            Content = $"Version {package.InstalledVersionShort} stays installed. These older copies will be uninstalled: {older}.\n\n" +
                      "Windows may ask for administrator permission.",
            PrimaryButtonText = "Remove",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.RemoveOlderVersionsCommand.ExecuteAsync(package);
        }
    }

    private void OnTogglePinClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is PackageItemViewModel package)
        {
            ViewModel.TogglePinCommand.Execute(package);
        }
    }

    private void OnToggleExclusionClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is PackageItemViewModel package)
        {
            ViewModel.ToggleExclusionCommand.Execute(package);
        }
    }

    private void OnCopyPackageIdClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is PackageItemViewModel package)
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(package.Id);
            Clipboard.SetContent(dataPackage);
        }
    }

    private void OnCopyRowDiagnosticsClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is PackageItemViewModel package)
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(package.BuildDiagnosticReport());
            Clipboard.SetContent(dataPackage);
        }
    }
}
