using System.Windows;
using FreshYourRAM.Services;

namespace FreshYourRAM;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\FreshYourRAM_SingleInstance_v1";
    private const string ShowWindowEventName = @"Local\FreshYourRAM_ShowWindow_v1";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private CancellationTokenSource? _signalListenerCts;

    private SettingsService? _settingsService;
    private MemoryService? _memoryService;
    private ForegroundMonitorService? _foregroundMonitor;
    private AutoCleanService? _autoCleanService;
    private TrayIconService? _trayIconService;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        bool elevatedRestart = e.Args.Any(a => a.Equals("--elevated-restart", StringComparison.OrdinalIgnoreCase));

        bool createdNew = AcquireSingleInstanceMutex(elevatedRestart);
        if (!createdNew)
        {
            // Signal the running instance in tray to bring its window forward
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(ShowWindowEventName);
                existingEvent.Set();
            }
            catch
            {
                // Ignore
            }

            Shutdown();
            return;
        }

        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        StartActivationListener();

        _settingsService = new SettingsService();
        LocalizationService.SetLanguage(_settingsService.Current.Language);

        _memoryService = new MemoryService();
        _foregroundMonitor = new ForegroundMonitorService();
        _autoCleanService = new AutoCleanService(_memoryService, _settingsService, _foregroundMonitor);
        _trayIconService = new TrayIconService(_settingsService.Current.AutoCleanEnabled);

        _mainWindow = new MainWindow(
            _memoryService,
            _settingsService,
            _foregroundMonitor,
            _autoCleanService,
            _trayIconService);

        _trayIconService.OpenRequested += (_, _) => Dispatcher.Invoke(ShowMainWindow);
        _trayIconService.QuickCleanRequested += (_, _) => Dispatcher.Invoke(() => _ = _mainWindow.TriggerQuickCleanFromTrayAsync(deep: false));
        _trayIconService.DeepCleanRequested += (_, _) => Dispatcher.Invoke(() => _ = _mainWindow.TriggerQuickCleanFromTrayAsync(deep: true));
        _trayIconService.AutoCleanToggleRequested += (_, _) => Dispatcher.Invoke(() => _mainWindow.ToggleAutoCleanFromTray());
        _trayIconService.ExitRequested += (_, _) => Dispatcher.Invoke(ExitApplication);

        if (startMinimized)
        {
            // Initialize background monitoring immediately without flashing a window
            _mainWindow.InitializeForBackgroundStart();
            _memoryService.TrimSelfMemory();
        }
        else
        {
            ShowMainWindow();
        }
    }

    private bool AcquireSingleInstanceMutex(bool waitBriefly)
    {
        _instanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        if (createdNew)
        {
            return true;
        }

        if (!waitBriefly)
        {
            return false;
        }

        try
        {
            return _instanceMutex.WaitOne(TimeSpan.FromSeconds(4));
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private void StartActivationListener()
    {
        _signalListenerCts = new CancellationTokenSource();
        var token = _signalListenerCts.Token;

        Task.Run(() =>
        {
            var handles = new WaitHandle[] { _showWindowEvent!, token.WaitHandle };
            while (!token.IsCancellationRequested)
            {
                int idx = WaitHandle.WaitAny(handles);
                if (idx == 0)
                {
                    Dispatcher.Invoke(ShowMainWindow);
                }
                else
                {
                    break;
                }
            }
        }, token);
    }

    public void ShowMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
            _mainWindow.OnRestoredFromTray();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    public void ExitApplication()
    {
        _signalListenerCts?.Cancel();
        _trayIconService?.Dispose();
        _mainWindow?.ForceClose();

        try
        {
            _instanceMutex?.ReleaseMutex();
        }
        catch
        {
            // Ignore
        }

        _instanceMutex?.Dispose();
        _showWindowEvent?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIconService?.Dispose();
        base.OnExit(e);
    }
}
