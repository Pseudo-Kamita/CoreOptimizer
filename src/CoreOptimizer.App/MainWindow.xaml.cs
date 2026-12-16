using System.ComponentModel;
using System.Windows;
using CoreOptimizer.App.Services;
using CoreOptimizer.App.ViewModels;
using CoreOptimizer.App.Views;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Services;
using WpfFrameworkElement = System.Windows.FrameworkElement;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace CoreOptimizer.App;

public partial class MainWindow : Window
{
    private bool _allowRealClose;
    private bool _isHoveringRunningList;
    private int _openRunningDropdownCount;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = viewModel;

        SourceInitialized += (_, _) => ThemeService.ApplyTitleBarTheme(this);
        IsVisibleChanged += OnWindowVisibleChanged;
        Loaded += OnWindowLoaded;
    }

    public MainViewModel ViewModel { get; }

    public void ForceCloseForShutdown()
    {
        _allowRealClose = true;
        Close();
    }

    public void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        ViewModel.StartUiUpdates();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowRealClose && ViewModel.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            Hide();
            ViewModel.PauseUiUpdates();
            return;
        }

        ViewModel.PauseUiUpdates();
        base.OnClosing(e);
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        ThemeService.ApplyTitleBarTheme(this);
        if (IsVisible)
        {
            ViewModel.StartUiUpdates();
        }
    }

    private void OnWindowVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            ViewModel.StartUiUpdates();
        }
        else
        {
            ViewModel.PauseUiUpdates();
        }
    }

    private void OnNavTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is WpfFrameworkElement fe && fe.Tag is string tag && int.TryParse(tag, out int idx))
        {
            ViewModel.SelectedTabIndex = idx;
        }
    }

    private void OnToggleAdminPrivilegeClicked(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsElevated)
        {
            if (AutostartService.RestartAsStandardUser())
            {
                ForceCloseForShutdown();
                System.Windows.Application.Current.Shutdown();
            }
            else
            {
                ViewModel.ShowToast(LocalizationService.Format("ToastActionFailed", "Standard user restart unavailable"), isError: true);
            }
        }
        else
        {
            if (AutostartService.RestartAsAdmin())
            {
                ForceCloseForShutdown();
                System.Windows.Application.Current.Shutdown();
            }
        }
    }

    private void OnDismissBannerClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.ShowHomogeneousBanner = false;
    }

    private void OnRefreshClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.RefreshLiveState(forceProcessScan: true);
    }

    private void OnRunningListMouseEnter(object sender, WpfMouseEventArgs e)
    {
        _isHoveringRunningList = true;
        UpdateRunningInteractionPause();
    }

    private void OnRunningListMouseLeave(object sender, WpfMouseEventArgs e)
    {
        _isHoveringRunningList = false;
        UpdateRunningInteractionPause();
    }

    private void OnRunningComboDropDownOpened(object? sender, EventArgs e)
    {
        _openRunningDropdownCount++;
        UpdateRunningInteractionPause();
    }

    private void OnRunningComboDropDownClosed(object? sender, EventArgs e)
    {
        _openRunningDropdownCount = Math.Max(0, _openRunningDropdownCount - 1);
        UpdateRunningInteractionPause();
    }

    private void UpdateRunningInteractionPause()
    {
        ViewModel.IsRunningListInteractionPaused = _isHoveringRunningList || _openRunningDropdownCount > 0;
    }

    private void OnRunningAdvancedClicked(object sender, RoutedEventArgs e)
    {
        if ((sender as WpfFrameworkElement)?.DataContext is not RunningAppItem item) return;

        var dialog = new AdvancedCoreDialog(
            ViewModel.Topology,
            item.ExecutableName,
            item.SelectedPreset,
            item.CustomMask,
            item.EnforcementMode,
            item.Priority,
            item.EnableEcoQoS)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            item.SelectedPreset = dialog.ResultPreset;
            item.CustomMask = dialog.ResultCustomMask;
            item.EnforcementMode = dialog.ResultEnforcementMode;
            item.Priority = dialog.ResultPriority;
            item.EnableEcoQoS = dialog.ResultEnableEcoQoS;
            ViewModel.SaveNewRuleFromRunning(item);
        }
    }

    private void OnRunningSaveClicked(object sender, RoutedEventArgs e)
    {
        if ((sender as WpfFrameworkElement)?.DataContext is RunningAppItem item)
        {
            ViewModel.SaveNewRuleFromRunning(item);
        }
    }

    private void OnSavedAdvancedClicked(object sender, RoutedEventArgs e)
    {
        if ((sender as WpfFrameworkElement)?.DataContext is not SavedRuleItem item) return;

        var dialog = new AdvancedCoreDialog(
            ViewModel.Topology,
            item.ExecutableName,
            item.SelectedPreset,
            item.CustomMask,
            item.EnforcementMode,
            item.Priority,
            item.EnableEcoQoS)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            item.SelectedPreset = dialog.ResultPreset;
            item.CustomMask = dialog.ResultCustomMask;
            item.EnforcementMode = dialog.ResultEnforcementMode;
            item.Priority = dialog.ResultPriority;
            item.EnableEcoQoS = dialog.ResultEnableEcoQoS;
            ViewModel.SaveExistingRule(item);
        }
    }

    private void OnSavedSaveClicked(object sender, RoutedEventArgs e)
    {
        if ((sender as WpfFrameworkElement)?.DataContext is SavedRuleItem item && item.IsDirty)
        {
            ViewModel.SaveExistingRule(item);
        }
    }

    private void OnSavedDeleteClicked(object sender, RoutedEventArgs e)
    {
        if ((sender as WpfFrameworkElement)?.DataContext is SavedRuleItem item)
        {
            ViewModel.DeleteRule(item);
        }
    }

    private void OnAddExeManuallyClicked(object sender, RoutedEventArgs e)
    {
        var ofd = new Microsoft.Win32.OpenFileDialog
        {
            Title = LocalizationService.Get("FilterOpenExeTitle"),
            Filter = LocalizationService.Get("FilterOpenExeFilter"),
            CheckFileExists = true
        };

        if (ofd.ShowDialog(this) != true)
        {
            return;
        }

        CorePreset defaultPreset = ViewModel.Topology.GetDefaultSuggestedPreset();
        var dialog = new AdvancedCoreDialog(
            ViewModel.Topology,
            System.IO.Path.GetFileName(ofd.FileName),
            defaultPreset,
            ViewModel.Topology.ResolveMask(defaultPreset),
            EnforcementMode.HardAffinity,
            OptionalPriority.Unchanged,
            null)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            ViewModel.AddManualExecutableRule(
                ofd.FileName,
                dialog.ResultPreset,
                dialog.ResultCustomMask,
                dialog.ResultEnforcementMode,
                dialog.ResultPriority,
                dialog.ResultEnableEcoQoS);
        }
    }

    private void OnAutostartCheckClicked(object sender, RoutedEventArgs e)
    {
        bool targetEnabled = AutostartCheckBox.IsChecked == true;
        bool targetAdmin = targetEnabled && ViewModel.AutostartAsAdmin;
        ViewModel.ApplyAutostartPreference(targetEnabled, targetAdmin);
        AutostartCheckBox.IsChecked = ViewModel.AutostartEnabled;
        AutostartAdminCheckBox.IsChecked = ViewModel.AutostartAsAdmin;
    }

    private void OnAutostartAdminCheckClicked(object sender, RoutedEventArgs e)
    {
        bool targetAdmin = AutostartAdminCheckBox.IsChecked == true;
        ViewModel.ApplyAutostartPreference(enableAutostart: true, runAsAdmin: targetAdmin);
        AutostartCheckBox.IsChecked = ViewModel.AutostartEnabled;
        AutostartAdminCheckBox.IsChecked = ViewModel.AutostartAsAdmin;
    }

    private void OnOpenConfigFolderClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.OpenConfigFolder();
    }

    private void OnExportConfigClicked(object sender, RoutedEventArgs e)
    {
        var sfd = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON (*.json)|*.json",
            FileName = "core-optimizer-config.json"
        };

        if (sfd.ShowDialog(this) == true)
        {
            ViewModel.ExportConfig(sfd.FileName);
        }
    }

    private void OnImportConfigClicked(object sender, RoutedEventArgs e)
    {
        var ofd = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "JSON (*.json)|*.json",
            CheckFileExists = true
        };

        if (ofd.ShowDialog(this) == true)
        {
            ViewModel.ImportConfig(ofd.FileName);
        }
    }

    private void OnResetUiScaleClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetUiScale();
    }

    private void OnOpenGitHubClicked(object sender, RoutedEventArgs e) =>
        TryOpenExternalUri(DeveloperInfo.GitHubUrl);

    private void OnCopyGitHubClicked(object sender, RoutedEventArgs e) =>
        CopyToClipboardWithToast(DeveloperInfo.GitHubUrl);

    private void OnOpenEmailClicked(object sender, RoutedEventArgs e) =>
        TryOpenExternalUri($"mailto:{DeveloperInfo.Email}");

    private void OnCopyEmailClicked(object sender, RoutedEventArgs e) =>
        CopyToClipboardWithToast(DeveloperInfo.Email);

    private void OnOpenWebsiteClicked(object sender, RoutedEventArgs e) =>
        TryOpenExternalUri(DeveloperInfo.WebsiteUrl);

    private void OnCopyWebsiteClicked(object sender, RoutedEventArgs e) =>
        CopyToClipboardWithToast(DeveloperInfo.WebsiteUrl);

    private async void OnCheckUpdatesClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.CheckForUpdatesAsync();
        }
        catch
        {
            // ViewModel handles state transitions cleanly on failure.
        }
    }

    private void OnDownloadLatestClicked(object sender, RoutedEventArgs e)
    {
        if (CoreOptimizer.Core.Services.UpdateCheckService.IsSafeGitHubHttpsUrl(ViewModel.LatestDirectDownloadUrl))
        {
            TryOpenExternalUri(ViewModel.LatestDirectDownloadUrl);
        }
    }

    private void OnOpenLatestReleaseClicked(object sender, RoutedEventArgs e)
    {
        if (CoreOptimizer.Core.Services.UpdateCheckService.IsSafeGitHubHttpsUrl(ViewModel.LatestReleasePageUrl))
        {
            TryOpenExternalUri(ViewModel.LatestReleasePageUrl);
        }
    }

    private void TryOpenExternalUri(string uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ViewModel.ShowToast(LocalizationService.Format("ToastActionFailed", ex.Message), isError: true);
        }
    }

    private void CopyToClipboardWithToast(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(value);
            ViewModel.ShowToast(LocalizationService.Format("ToastCopied", value));
        }
        catch (Exception ex)
        {
            ViewModel.ShowToast(LocalizationService.Format("ToastActionFailed", ex.Message), isError: true);
        }
    }
}
