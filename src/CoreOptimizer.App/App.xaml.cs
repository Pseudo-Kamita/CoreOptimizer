using System.Windows;
using CoreOptimizer.App.Services;
using CoreOptimizer.App.ViewModels;
using CoreOptimizer.App.Views;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;
using CoreOptimizer.Core.Services;

namespace CoreOptimizer.App;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = "CoreOptimizer_SingleInstance_Mutex";
    private const string ShowWindowEventName = "CoreOptimizer_ShowWindow_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private CancellationTokenSource? _ipcCts;
    private TrayIconService? _trayService;
    private RuleEngine? _ruleEngine;
    private MainViewModel? _mainViewModel;
    private MainWindow? _mainWindow;
    private bool _isShuttingDown;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string[] args = e.Args;

        // Elevated CLI helper modes (exit immediately after Task Scheduler update)
        if (args.Contains("--install-admin-autostart", StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                AutostartService.EnableAdminScheduledTask();
                Environment.Exit(0);
            }
            catch
            {
                Environment.Exit(1);
            }
            return;
        }

        if (args.Contains("--remove-admin-autostart", StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                AutostartService.Disable();
                Environment.Exit(0);
            }
            catch
            {
                Environment.Exit(1);
            }
            return;
        }

        // Self-check / smoke-test mode for release verification
        if (args.Contains("--smoke-test", StringComparer.OrdinalIgnoreCase))
        {
            int code = RunSmokeTest();
            Environment.Exit(code);
            return;
        }

        bool allowRestart = args.Contains("--allow-restart", StringComparer.OrdinalIgnoreCase);

        // Single-instance check (retries briefly when restarting as admin)
        bool createdNew = false;
        for (int attempt = 0; attempt < (allowRestart ? 10 : 1); attempt++)
        {
            _instanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out createdNew);
            if (createdNew) break;

            if (!allowRestart)
            {
                TrySignalExistingInstance();
                Shutdown(0);
                return;
            }

            _instanceMutex.Dispose();
            _instanceMutex = null;
            await Task.Delay(250);
        }

        if (!createdNew)
        {
            TrySignalExistingInstance();
            Shutdown(0);
            return;
        }

        CpuTopology topology = CpuTopologyDetector.Detect();
        var configStore = new ConfigStore();
        AppConfig config = configStore.Load();

        LocalizationService.ApplyLanguage(config.Language);
        ThemeService.ApplyTheme(config.Theme);
        ThemeService.ApplyUiScale(config.UiScalePercent);

        _ruleEngine = new RuleEngine(topology, config.PollingIntervalMs);
        _ruleEngine.ReplaceRules(config.Rules);
        _ruleEngine.Start();

        _mainViewModel = new MainViewModel(topology, configStore, config, _ruleEngine);
        _mainWindow = new MainWindow(_mainViewModel);
        _mainWindow.Closed += (_, _) =>
        {
            if (!_isShuttingDown)
            {
                ExitApplicationCleanly();
            }
        };
        MainWindow = _mainWindow;

        _trayService = new TrayIconService();
        _trayService.UpdateActiveRuleCount(_ruleEngine.ActiveRuleCount);
        _trayService.OpenRequested += () => Dispatcher.Invoke(() => _mainWindow.RestoreFromTray());
        _trayService.ExitRequested += () => Dispatcher.Invoke(ExitApplicationCleanly);

        _mainViewModel.ActiveRuleCountChanged += count =>
            Dispatcher.Invoke(() => _trayService?.UpdateActiveRuleCount(count));

        StartShowWindowListener();

        bool startMinimized = args.Contains("--minimized", StringComparer.OrdinalIgnoreCase);
        if (!startMinimized)
        {
            _mainWindow.Show();

            if (topology.ArchitectureKind == CpuArchitectureKind.Homogeneous &&
                !config.SuppressHomogeneousCpuWarning)
            {
                var notice = new HomogeneousCpuNoticeDialog(topology.CpuName)
                {
                    Owner = _mainWindow
                };
                notice.ShowDialog();
                if (notice.DontShowAgain)
                {
                    _mainViewModel.SuppressHomogeneousWarningPermanently();
                }
            }
        }
    }

    private int RunSmokeTest()
    {
        try
        {
            CpuTopology topology = CpuTopologyDetector.Detect();
            string tempConfigPath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"coreoptimizer_smoke_{Guid.NewGuid():N}.json");

            try
            {
                var configStore = new ConfigStore(tempConfigPath);
                AppConfig config = configStore.Load();
                LocalizationService.ApplyLanguage("en");
                LocalizationService.ApplyLanguage("ko");
                ThemeService.ApplyTheme(AppThemePreference.Light);
                ThemeService.ApplyTheme(AppThemePreference.Dark);
                ThemeService.ApplyTheme(AppThemePreference.System);
                ThemeService.ApplyUiScale(80);
                ThemeService.ApplyUiScale(120);
                ThemeService.ApplyUiScale(100);

                var fontFamily = TryFindResource("AppFontFamily") as System.Windows.Media.FontFamily;
                if (fontFamily is null || fontFamily.GetTypefaces().Count < 2)
                {
                    Console.Error.WriteLine("Embedded AppFontFamily failed to load expected typefaces.");
                    return 3;
                }

                var engine = new RuleEngine(topology, 1000);
                using var vm = new MainViewModel(topology, configStore, config, engine);
                var win = new MainWindow(vm);
                var adv = new AdvancedCoreDialog(
                    topology,
                    "smoke-test.exe",
                    topology.GetDefaultSuggestedPreset(),
                    topology.AllCoresMask,
                    EnforcementMode.HardAffinity,
                    OptionalPriority.Unchanged,
                    null);
                var notice = new HomogeneousCpuNoticeDialog(topology.CpuName);
                notice.Close();
                adv.Close();
                win.ForceCloseForShutdown();
                engine.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            finally
            {
                try { System.IO.File.Delete(tempConfigPath); } catch { /* ignore */ }
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 2;
        }
    }

    private void StartShowWindowListener()
    {
        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        _ipcCts = new CancellationTokenSource();
        var token = _ipcCts.Token;

        Task.Run(() =>
        {
            while (!token.IsCancellationRequested)
            {
                int signaled = WaitHandle.WaitAny(new[] { _showWindowEvent, token.WaitHandle });
                if (signaled == 0)
                {
                    Dispatcher.BeginInvoke(() => _mainWindow?.RestoreFromTray());
                }
            }
        }, token);
    }

    private static void TrySignalExistingInstance()
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(ShowWindowEventName);
            ev.Set();
        }
        catch
        {
            // Ignore if existing instance is still initializing
        }
    }

    private async void ExitApplicationCleanly()
    {
        if (_isShuttingDown) return;
        _isShuttingDown = true;

        _ipcCts?.Cancel();
        _trayService?.Dispose();

        if (_ruleEngine is not null)
        {
            await _ruleEngine.DisposeAsync();
        }

        _mainWindow?.ForceCloseForShutdown();
        _mainViewModel?.Dispose();
        _showWindowEvent?.Dispose();

        if (_instanceMutex is not null)
        {
            try { _instanceMutex.ReleaseMutex(); } catch { /* ignore */ }
            _instanceMutex.Dispose();
        }

        Shutdown(0);
    }
}
