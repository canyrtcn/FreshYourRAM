using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FreshYourRAM.Controls;
using FreshYourRAM.Models;
using FreshYourRAM.Native;
using FreshYourRAM.Services;

namespace FreshYourRAM;

public partial class MainWindow : Window
{
    private const string GitHubProfileUrl = "https://github.com/canyrtcn";

    private static readonly TimeSpan ActivePollInterval = TimeSpan.FromSeconds(2.0);
    private static readonly TimeSpan TrayPollInterval = TimeSpan.FromSeconds(5.0);

    private readonly MemoryService _memoryService;
    private readonly SettingsService _settingsService;
    private readonly ForegroundMonitorService _foregroundMonitor;
    private readonly AutoCleanService _autoCleanService;
    private readonly TrayIconService _trayIconService;
    private readonly UpdateService _updateService = new();

    private readonly DispatcherTimer _monitorTimer;
    private List<ProcessGroupInfo> _allProcesses = [];
    private ForegroundState? _lastForegroundState;
    private MemorySnapshot? _lastSnapshot;
    private UpdateCheckResult? _availableUpdate;
    private int _lastHeatPercentBucket = -1;
    private bool _isLoadingSettings;
    private bool _isCleaning;
    private bool _isCheckingUpdate;
    private bool _allowClose;
    private int _tickCount;

    public MainWindow(
        MemoryService memoryService,
        SettingsService settingsService,
        ForegroundMonitorService foregroundMonitor,
        AutoCleanService autoCleanService,
        TrayIconService trayIconService)
    {
        InitializeComponent();

        _memoryService = memoryService;
        _settingsService = settingsService;
        _foregroundMonitor = foregroundMonitor;
        _autoCleanService = autoCleanService;
        _trayIconService = trayIconService;

        _autoCleanService.AutoCleanCompleted += AutoCleanService_AutoCleanCompleted;

        SourceInitialized += (_, _) => WindowBackdropHelper.ApplyWindows11Chrome(this);
        Loaded += (_, _) =>
        {
            ApplyLanguageToUi();
            RefreshElevationIndicator();
            LoadSettingsIntoUi();
            PollOnceAndUpdateUi();
            UpdateIdleStatusBanner();

            // Compact cold startup pages once the UI has rendered, then run a quiet update check
            _ = Task.Run(async () =>
            {
                await Task.Delay(1800);
                _memoryService.TrimSelfMemory();
                await Task.Delay(4500);
                await SilentStartupUpdateCheckAsync();
            });
        };

        _monitorTimer = new DispatcherTimer
        {
            Interval = ActivePollInterval
        };
        _monitorTimer.Tick += MonitorTimer_Tick;
        _monitorTimer.Start();
    }

    public void InitializeForBackgroundStart()
    {
        _monitorTimer.Interval = TrayPollInterval;
        ApplyLanguageToUi();
        RefreshElevationIndicator();
        LoadSettingsIntoUi();
        PollOnceAndUpdateUi();
    }

    public void OnRestoredFromTray()
    {
        _monitorTimer.Interval = ActivePollInterval;
        PollOnceAndUpdateUi();
        MemorySparkline.RefreshVisual();
        UpdateIdleStatusBanner();
        AnimateElementEntrance(RootContentGrid, slideDistance: 0, durationMs: 140);
        MemoryGauge.ReplayIntroAnimation();
    }

    public void ForceClose()
    {
        _allowClose = true;
        _monitorTimer.Stop();
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose && _settingsService.Current.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        _monitorTimer.Stop();
        base.OnClosing(e);
    }

    private void HideToTray()
    {
        Hide();
        _monitorTimer.Interval = TrayPollInterval;
        _ = Task.Run(_memoryService.TrimSelfMemory);
    }

    private void ApplyLanguageToUi()
    {
        // Tabs
        TabOverviewRadio.Content = LocalizationService.TabOverview;
        TabAppsRadio.Content = LocalizationService.TabApps;
        TabSettingsRadio.Content = LocalizationService.TabSettings;

        // Window controls tooltips
        MinimizeButton.ToolTip = LocalizationService.TooltipMinimize;
        CloseButton.ToolTip = LocalizationService.TooltipClose;
        RefreshElevationIndicator();

        // Overview
        StatUsedLabel.Text = LocalizationService.StatUsed;
        StatAvailLabel.Text = LocalizationService.StatAvailable;
        LiveFlowTitleText.Text = LocalizationService.LiveMemoryFlow;
        CleanLevelTitleText.Text = LocalizationService.CleanLevelTitle;
        CleanSafeHintText.Text = LocalizationService.CleanSafeHint;

        ModeSoftRadio.Content = LocalizationService.ModeSoft;
        ModeBalancedRadio.Content = LocalizationService.ModeBalanced;
        ModeDeepRadio.Content = LocalizationService.ModeDeep;
        ModeDescriptionText.Text = GetSelectedMode().ToDescription();

        CleanButtonLabel.Text = _isCleaning
            ? LocalizationService.CleanButtonWorking
            : LocalizationService.CleanButtonIdle;

        // Apps tab
        AppsIntroText.Text = LocalizationService.AppsIntro;
        SearchPlaceholder.Text = LocalizationService.SearchPlaceholder;
        RefreshAppsLabel.Text = LocalizationService.RefreshButton;
        AppsStatusText.Text = LocalizationService.AppsFooterDefault;

        // Settings tab
        SettingLanguageTitle.Text = LocalizationService.SectionLanguageTitle;
        SettingLanguageDesc.Text = LocalizationService.SectionLanguageSubtitle;

        SectionProtectionTitle.Text = LocalizationService.SectionProtectionTitle;
        SettingProtectActiveTitle.Text = LocalizationService.SettingProtectActiveTitle;
        SettingProtectActiveDesc.Text = LocalizationService.SettingProtectActiveDesc;
        SettingFullscreenTitle.Text = LocalizationService.SettingFullscreenTitle;
        SettingFullscreenDesc.Text = LocalizationService.SettingFullscreenDesc;

        SectionAutoCleanTitle.Text = LocalizationService.SectionAutoCleanTitle;
        SectionAutoCleanDesc.Text = LocalizationService.SectionAutoCleanDesc;
        SettingThresholdLabel.Text = LocalizationService.SettingThresholdLabel;
        SettingCooldownLabel.Text = LocalizationService.SettingCooldownLabel;
        SettingAutoModeLabel.Text = LocalizationService.SettingAutoModeLabel;

        Cooldown5Radio.Content = LocalizationService.CooldownMin(5);
        Cooldown10Radio.Content = LocalizationService.CooldownMin(10);
        Cooldown15Radio.Content = LocalizationService.CooldownMin(15);
        Cooldown30Radio.Content = LocalizationService.CooldownMin(30);
        AutoModeSoftRadio.Content = LocalizationService.AutoModeSoftLabel;
        AutoModeBalancedRadio.Content = LocalizationService.AutoModeBalancedLabel;

        SectionTrayTitle.Text = LocalizationService.SectionTrayTitle;
        SettingMinimizeOnCloseTitle.Text = LocalizationService.SettingMinimizeOnCloseTitle;
        SettingMinimizeOnCloseDesc.Text = LocalizationService.SettingMinimizeOnCloseDesc;
        SettingStartWindowsTitle.Text = LocalizationService.SettingStartWindowsTitle;
        SettingStartWindowsDesc.Text = LocalizationService.SettingStartWindowsDesc;

        SectionStatsTitle.Text = LocalizationService.SectionStatsTitle;
        ExitAppButton.Content = LocalizationService.ExitAppButton;

        LicenseButtonLabel.Text = LocalizationService.AboutLicenseLabel;
        LicenseButton.ToolTip = LocalizationService.AboutLicenseTooltip;
        GitHubButton.ToolTip = LocalizationService.AboutGithubTooltip;
        AppsEmptyStateText.Text = LocalizationService.AppsEmptySearch;
        VersionTitleText.Text = $"FreshYourRAM {UpdateService.CurrentVersionTag}";

        if (!_isCheckingUpdate)
        {
            if (_availableUpdate?.Status == UpdateStatus.UpdateAvailable)
            {
                CheckUpdatesLabel.Text = LocalizationService.UpdateInstallButton;
                UpdateStatusText.Text = LocalizationService.UpdateAvailable(_availableUpdate.LatestTag ?? "");
            }
            else
            {
                CheckUpdatesLabel.Text = LocalizationService.CheckUpdatesButton;
                if (string.IsNullOrWhiteSpace(UpdateStatusText.Text) || UpdateStatusText.Text == "GitHub Releases")
                {
                    UpdateStatusText.Text = LocalizationService.UpdateUpToDate(UpdateService.CurrentVersionTag);
                }
            }
        }

        // Refresh dynamic values & tray strings
        int thVal = (int)Math.Round(ThresholdSlider.Value);
        ThresholdValueText.Text = LocalizationService.IsTurkish ? $"%{thVal}" : $"{thVal}%";

        if (_lastSnapshot is not null)
        {
            RamAvailablePillText.Text = $"{MemorySnapshot.FormatGigabytes(_lastSnapshot.AvailablePhysicalBytes)} {LocalizationService.AvailableSuffix}";
        }

        UpdateStatsSummaryUi();
        if (!_isCleaning)
        {
            UpdateIdleStatusBanner();
        }

        _trayIconService.RefreshLanguage();
    }

    private void RefreshElevationIndicator()
    {
        if (_memoryService.IsElevated)
        {
            ElevationShieldPath.Stroke = (Brush)FindResource("AccentPrimaryBrush");
            ElevationButton.ToolTip = LocalizationService.TooltipAdminElevated;
            StatCacheLabel.Text = LocalizationService.StatStandbyCache;
        }
        else
        {
            ElevationShieldPath.Stroke = (Brush)FindResource("TextSecondaryBrush");
            ElevationButton.ToolTip = LocalizationService.TooltipAdminStandard;
            StatCacheLabel.Text = LocalizationService.StatSystemCache;
        }
    }

    private void LoadSettingsIntoUi()
    {
        _isLoadingSettings = true;
        try
        {
            var s = _settingsService.Current;

            LangEnRadio.IsChecked = !LocalizationService.IsTurkish;
            LangTrRadio.IsChecked = LocalizationService.IsTurkish;

            ModeSoftRadio.IsChecked = s.DefaultCleanMode == CleanMode.Soft;
            ModeBalancedRadio.IsChecked = s.DefaultCleanMode == CleanMode.Balanced;
            ModeDeepRadio.IsChecked = s.DefaultCleanMode == CleanMode.Deep;
            ModeDescriptionText.Text = s.DefaultCleanMode.ToDescription();

            ProtectForegroundToggle.IsChecked = s.ProtectForegroundApp;
            PauseFullscreenToggle.IsChecked = s.PauseDuringFullscreenOrGaming;
            AutoCleanToggle.IsChecked = s.AutoCleanEnabled;

            ThresholdSlider.Value = s.AutoCleanThresholdPercent;
            ThresholdValueText.Text = LocalizationService.IsTurkish
                ? $"%{s.AutoCleanThresholdPercent}"
                : $"{s.AutoCleanThresholdPercent}%";
            MemorySparkline.ThresholdPercent = s.AutoCleanThresholdPercent;
            MemorySparkline.ShowThreshold = s.AutoCleanEnabled;

            Cooldown5Radio.IsChecked = s.AutoCleanCooldownMinutes == 5;
            Cooldown10Radio.IsChecked = s.AutoCleanCooldownMinutes == 10;
            Cooldown15Radio.IsChecked = s.AutoCleanCooldownMinutes == 15;
            Cooldown30Radio.IsChecked = s.AutoCleanCooldownMinutes == 30;
            if (Cooldown5Radio.IsChecked != true && Cooldown10Radio.IsChecked != true &&
                Cooldown15Radio.IsChecked != true && Cooldown30Radio.IsChecked != true)
            {
                Cooldown10Radio.IsChecked = true;
            }

            AutoModeSoftRadio.IsChecked = s.AutoCleanMode == CleanMode.Soft;
            AutoModeBalancedRadio.IsChecked = s.AutoCleanMode != CleanMode.Soft;

            MinimizeOnCloseToggle.IsChecked = s.MinimizeToTrayOnClose;
            StartWithWindowsToggle.IsChecked = _settingsService.IsStartupRegistered();

            UpdateStatsSummaryUi();
        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    private async void MonitorTimer_Tick(object? sender, EventArgs e)
    {
        _tickCount++;
        PollOnceAndUpdateUi();

        // Evaluate auto-clean roughly every ~5-6 seconds
        int evalStride = IsVisible ? 3 : 1;
        if (_tickCount % evalStride == 0 && _lastForegroundState is not null && _lastSnapshot is not null && !_isCleaning)
        {
            await _autoCleanService.EvaluateAsync(_lastSnapshot, _lastForegroundState);
            if (!_isCleaning && IsVisible)
            {
                UpdateIdleStatusBanner();
            }
        }

        // Refresh process list gently when Apps tab is visible
        if (IsVisible && AppsPanel.Visibility == Visibility.Visible && _tickCount % 3 == 0)
        {
            await RefreshProcessListAsync();
        }
    }

    private void PollOnceAndUpdateUi()
    {
        var snapshot = _memoryService.GetSnapshot();
        _lastSnapshot = snapshot;
        _lastForegroundState = _foregroundMonitor.Poll();
        _trayIconService.UpdateFromSnapshot(snapshot);

        // Store history silently when hidden so WPF does zero rendering work in tray mode
        MemorySparkline.AddSample(snapshot.LoadPercent, renderNow: IsVisible);

        if (!IsVisible)
        {
            return;
        }

        MemoryGauge.Percentage = snapshot.LoadPercent;
        RamPercentText.Text = $"{Math.Round(snapshot.LoadPercent):F0}%";
        RamUsedTotalText.Text = $"{MemorySnapshot.FormatGigabytes(snapshot.UsedPhysicalBytes)} / {MemorySnapshot.FormatGigabytes(snapshot.TotalPhysicalBytes)}";
        RamAvailablePillText.Text = $"{MemorySnapshot.FormatGigabytes(snapshot.AvailablePhysicalBytes)} {LocalizationService.AvailableSuffix}";

        // Sync dynamic thermal color across available pill & in-use indicator dot (cached per integer % to avoid per-tick allocations)
        int heatBucket = (int)Math.Round(snapshot.LoadPercent);
        if (heatBucket != _lastHeatPercentBucket)
        {
            _lastHeatPercentBucket = heatBucket;
            var heatColor = ThermalColorHelper.GetMediaColor(snapshot.LoadPercent);
            var heatBrush = new SolidColorBrush(heatColor);
            heatBrush.Freeze();
            var heatBorderBrush = new SolidColorBrush(Color.FromArgb(115, heatColor.R, heatColor.G, heatColor.B));
            heatBorderBrush.Freeze();
            var heatBgBrush = new SolidColorBrush(Color.FromArgb(28, heatColor.R, heatColor.G, heatColor.B));
            heatBgBrush.Freeze();

            RamAvailablePillBorder.BorderBrush = heatBorderBrush;
            RamAvailablePillBorder.Background = heatBgBrush;
            RamAvailablePillText.Foreground = heatBrush;
            StatUsedDot.Fill = heatBrush;
        }

        StatUsedText.Text = MemorySnapshot.FormatGigabytes(snapshot.UsedPhysicalBytes);
        StatCacheText.Text = MemorySnapshot.FormatGigabytes(snapshot.CacheDisplayBytes);
        StatAvailText.Text = MemorySnapshot.FormatGigabytes(snapshot.AvailablePhysicalBytes);
    }

    private void UpdateIdleStatusBanner()
    {
        var s = _settingsService.Current;
        if (s.PauseDuringFullscreenOrGaming && _lastForegroundState?.IsFullscreenOrBusy == true)
        {
            SetFeedbackBanner(
                LocalizationService.IdleBannerFullscreen(_lastForegroundState.BusyReason ?? LocalizationService.FullscreenAppReason),
                isHighlight: false);
            return;
        }

        if (s.AutoCleanEnabled)
        {
            SetFeedbackBanner(LocalizationService.IdleBannerAuto(s.AutoCleanThresholdPercent), isHighlight: false);
        }
        else if (s.ProtectForegroundApp)
        {
            SetFeedbackBanner(LocalizationService.IdleBannerProtected, isHighlight: false);
        }
        else
        {
            SetFeedbackBanner(LocalizationService.IdleBannerManual, isHighlight: false);
        }
    }

    private void UpdateStatsSummaryUi()
    {
        var s = _settingsService.Current;
        ulong combinedTotal = s.TotalFreedActiveBytes + s.TotalStandbyClearedBytes;
        LifetimeStatsText.Text = LocalizationService.FormatLifetimeStats(
            s.TotalCleanCount,
            MemorySnapshot.FormatBytes(combinedTotal));

        if (s.LastCleanUtc.HasValue)
        {
            var localTime = s.LastCleanUtc.Value.ToLocalTime();
            ulong lastTotal = s.LastFreedActiveBytes + s.LastStandbyClearedBytes;
            LastCleanSummaryText.Text = LocalizationService.FormatLastClean(
                MemorySnapshot.FormatBytes(lastTotal),
                localTime.ToString("HH:mm"));
            LastCleanSummaryText.Foreground = (Brush)FindResource("AccentSoftBrush");
        }
        else
        {
            LastCleanSummaryText.Text = LocalizationService.NoCleanYet;
            LastCleanSummaryText.Foreground = (Brush)FindResource("TextMutedBrush");
        }
    }

    private void SetFeedbackBanner(string message, bool isHighlight)
    {
        FeedbackBannerText.Text = message;
        if (isHighlight)
        {
            FeedbackBanner.Background = new SolidColorBrush(Color.FromRgb(38, 16, 16));
            FeedbackBanner.BorderBrush = new SolidColorBrush(Color.FromArgb(135, 220, 28, 28));
            FeedbackBannerText.Foreground = (Brush)FindResource("AccentSoftBrush");
            AnimateElementEntrance(FeedbackBanner, slideDistance: 4, durationMs: 180);
        }
        else
        {
            FeedbackBanner.Background = (Brush)FindResource("SurfaceInsetBrush");
            FeedbackBanner.BorderBrush = (Brush)FindResource("BorderSubtleBrush");
            FeedbackBannerText.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }
    }

    private CleanMode GetSelectedMode()
    {
        if (ModeSoftRadio.IsChecked == true) return CleanMode.Soft;
        if (ModeDeepRadio.IsChecked == true) return CleanMode.Deep;
        return CleanMode.Balanced;
    }

    private async void CleanNowButton_Click(object sender, RoutedEventArgs e)
    {
        await RunManualCleanAsync(GetSelectedMode(), fromTray: false);
    }

    public async Task TriggerQuickCleanFromTrayAsync(bool deep)
    {
        var mode = deep ? CleanMode.Deep : _settingsService.Current.DefaultCleanMode;
        await RunManualCleanAsync(mode, fromTray: true);
    }

    private async Task RunManualCleanAsync(CleanMode mode, bool fromTray)
    {
        if (_isCleaning)
        {
            return;
        }

        _isCleaning = true;
        CleanNowButton.IsEnabled = false;
        CleanButtonLabel.Text = LocalizationService.CleanButtonWorking;
        MemoryGauge.IsCleaning = true;
        SetFeedbackBanner(LocalizationService.CleaningInProgressBanner, isHighlight: false);

        try
        {
            var settings = _settingsService.Current;
            var fg = _foregroundMonitor.Poll();
            var options = new CleanOptions
            {
                IsAutomatic = false,
                ProtectForegroundApp = settings.ProtectForegroundApp,
                ForegroundProcessId = fg.CurrentPid == Environment.ProcessId ? fg.LastExternalPid : fg.CurrentPid,
                ForegroundProcessKey = fg.CurrentPid == Environment.ProcessId ? fg.LastExternalProcessKey : fg.CurrentProcessKey,
                ExcludedProcessKeys = settings.GetExcludedSet()
            };

            var result = await _memoryService.CleanAsync(mode, options);
            _settingsService.RecordCleanResult(result);

            PollOnceAndUpdateUi();
            UpdateStatsSummaryUi();

            string summary = BuildCleanFeedbackText(result);
            SetFeedbackBanner(summary, isHighlight: true);

            if (fromTray || !IsVisible)
            {
                _trayIconService.ShowBalloon(LocalizationService.BalloonTitle, summary);
            }

            if (AppsPanel.Visibility == Visibility.Visible)
            {
                await RefreshProcessListAsync();
            }
        }
        finally
        {
            _isCleaning = false;
            CleanNowButton.IsEnabled = true;
            CleanButtonLabel.Text = LocalizationService.CleanButtonIdle;
            MemoryGauge.IsCleaning = false;
        }
    }

    private static string BuildCleanFeedbackText(CleanResult result)
    {
        var parts = new List<string>();

        if (result.ActiveFreedBytes >= 1024 * 1024)
        {
            parts.Add(LocalizationService.IsTurkish
                ? $"{MemorySnapshot.FormatBytes(result.ActiveFreedBytes)} aktif RAM"
                : $"{MemorySnapshot.FormatBytes(result.ActiveFreedBytes)} active RAM");
        }

        if (result.StandbyClearedBytes >= 1024 * 1024)
        {
            parts.Add(LocalizationService.IsTurkish
                ? $"{MemorySnapshot.FormatBytes(result.StandbyClearedBytes)} Standby önbellek"
                : $"{MemorySnapshot.FormatBytes(result.StandbyClearedBytes)} Standby cache");
        }

        if (result.CombinedBytes >= 1024 * 1024)
        {
            parts.Add(LocalizationService.IsTurkish
                ? $"{MemorySnapshot.FormatBytes(result.CombinedBytes)} sayfa birleştirildi"
                : $"{MemorySnapshot.FormatBytes(result.CombinedBytes)} combined");
        }

        string mainText;
        if (parts.Count > 0)
        {
            mainText = LocalizationService.IsTurkish
                ? $"✓ {string.Join(" + ", parts)} serbest bırakıldı ({result.ProcessesTrimmed} işlem)."
                : $"✓ Released {string.Join(" + ", parts)} ({result.ProcessesTrimmed} processes).";
        }
        else
        {
            mainText = LocalizationService.IsTurkish
                ? $"✓ Bellek zaten ferah durumda ({result.ProcessesTrimmed} işlem kontrol edildi)."
                : $"✓ Memory is already clean ({result.ProcessesTrimmed} processes checked).";
        }

        if (!string.IsNullOrWhiteSpace(result.InfoNote))
        {
            return $"{mainText} {result.InfoNote}";
        }

        return LocalizationService.IsTurkish
            ? $"{mainText} Hiçbir uygulama kapatılmadı."
            : $"{mainText} No applications were closed.";
    }

    private void AutoCleanService_AutoCleanCompleted(object? sender, CleanResult result)
    {
        Dispatcher.Invoke(() =>
        {
            PollOnceAndUpdateUi();
            UpdateStatsSummaryUi();
            string prefix = LocalizationService.IsTurkish ? "[Otomatik]" : "[Auto]";
            SetFeedbackBanner($"{prefix} {BuildCleanFeedbackText(result)}", isHighlight: true);
        });
    }

    public void ToggleAutoCleanFromTray()
    {
        var s = _settingsService.Current;
        s.AutoCleanEnabled = !s.AutoCleanEnabled;
        _settingsService.Save();
        _trayIconService.UpdateAutoCleanState(s.AutoCleanEnabled);

        _isLoadingSettings = true;
        AutoCleanToggle.IsChecked = s.AutoCleanEnabled;
        MemorySparkline.ShowThreshold = s.AutoCleanEnabled;
        _isLoadingSettings = false;

        UpdateIdleStatusBanner();
    }

    // --- Navigation & Window Chrome Handlers ---
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsService.Current.MinimizeToTrayOnClose)
        {
            HideToTray();
        }
        else
        {
            ((App)Application.Current).ExitApplication();
        }
    }

    private void ExitAppButton_Click(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).ExitApplication();

    private void ElevationButton_Click(object sender, RoutedEventArgs e)
    {
        if (_memoryService.IsElevated)
        {
            SetFeedbackBanner(LocalizationService.ElevationAlreadyActive, isHighlight: true);
            return;
        }

        if (PrivilegeHelper.RelaunchAsAdministrator())
        {
            ((App)Application.Current).ExitApplication();
        }
        else
        {
            SetFeedbackBanner(LocalizationService.ElevationCancelled, isHighlight: false);
        }
    }

    private async void NavTab_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        OverviewPanel.Visibility = TabOverviewRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AppsPanel.Visibility = TabAppsRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsPanel.Visibility = TabSettingsRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        UIElement activePanel = TabOverviewRadio.IsChecked == true
            ? OverviewPanel
            : TabAppsRadio.IsChecked == true ? AppsPanel : SettingsPanel;

        AnimateElementEntrance(activePanel, slideDistance: 7, durationMs: 170);

        if (AppsPanel.Visibility == Visibility.Visible)
        {
            await RefreshProcessListAsync();
        }
        else if (SettingsPanel.Visibility == Visibility.Visible)
        {
            UpdateStatsSummaryUi();
        }
    }

    /// <summary>
    /// Runs a lightweight WPF composition animation directly, completely independent of Windows OS animation settings.
    /// </summary>
    private static void AnimateElementEntrance(UIElement element, double slideDistance, int durationMs)
    {
        var duration = TimeSpan.FromMilliseconds(durationMs);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var fade = new DoubleAnimation
        {
            From = 0.0,
            To = 1.0,
            Duration = duration,
            EasingFunction = ease
        };
        element.BeginAnimation(OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);

        if (slideDistance > 0)
        {
            if (element.RenderTransform is not TranslateTransform tt)
            {
                tt = new TranslateTransform();
                element.RenderTransform = tt;
            }

            var slide = new DoubleAnimation
            {
                From = slideDistance,
                To = 0.0,
                Duration = duration,
                EasingFunction = ease
            };
            tt.BeginAnimation(TranslateTransform.YProperty, slide, HandoffBehavior.SnapshotAndReplace);
        }
    }

    private void CleanMode_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isLoadingSettings) return;

        var mode = GetSelectedMode();
        ModeDescriptionText.Text = mode.ToDescription();
        _settingsService.Current.DefaultCleanMode = mode;
        _settingsService.Save();
    }

    // --- Apps Tab Handlers ---
    private async Task RefreshProcessListAsync()
    {
        var excluded = _settingsService.Current.GetExcludedSet();
        var fgKey = _lastForegroundState?.LastExternalProcessKey;
        _allProcesses = await Task.Run(() => _memoryService.GetProcessGroups(fgKey, excluded));
        ApplyProcessSearchFilter();
    }

    private void ApplyProcessSearchFilter()
    {
        string query = AppSearchBox.Text.Trim();
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;

        var filtered = string.IsNullOrEmpty(query)
            ? _allProcesses
            : _allProcesses
                .Where(p => p.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            p.ProcessKey.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

        ProcessListControl.ItemsSource = filtered;
        AppsEmptyStateText.Visibility = filtered.Count == 0 && !string.IsNullOrEmpty(query)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void AppSearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyProcessSearchFilter();

    private async void RefreshAppsButton_Click(object sender, RoutedEventArgs e) => await RefreshProcessListAsync();

    private async void ToggleProtectAppButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string processKey }) return;

        bool nowProtected = _settingsService.ToggleExcludedProcess(processKey);
        AppsStatusText.Text = LocalizationService.FormatProtectToggled(processKey, nowProtected);
        await RefreshProcessListAsync();
    }

    private async void TrimSingleAppButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string processKey) return;

        btn.IsEnabled = false;
        try
        {
            var (count, freed) = await _memoryService.TrimProcessGroupAsync(processKey);
            AppsStatusText.Text = LocalizationService.FormatSingleTrimResult(
                processKey,
                count,
                MemorySnapshot.FormatBytes(freed));

            PollOnceAndUpdateUi();
            await RefreshProcessListAsync();
        }
        finally
        {
            btn.IsEnabled = true;
        }
    }

    // --- Settings Handlers ---
    private async void LanguageRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings || !IsLoaded) return;

        string lang = LangTrRadio.IsChecked == true
            ? LocalizationService.Turkish
            : LocalizationService.English;

        _settingsService.Current.Language = lang;
        _settingsService.Save();

        LocalizationService.SetLanguage(lang);
        ApplyLanguageToUi();

        if (_allProcesses.Count > 0)
        {
            await RefreshProcessListAsync();
        }
    }

    private void SettingsToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings || !IsLoaded) return;

        var s = _settingsService.Current;
        s.ProtectForegroundApp = ProtectForegroundToggle.IsChecked == true;
        s.PauseDuringFullscreenOrGaming = PauseFullscreenToggle.IsChecked == true;
        s.AutoCleanEnabled = AutoCleanToggle.IsChecked == true;
        s.MinimizeToTrayOnClose = MinimizeOnCloseToggle.IsChecked == true;

        _settingsService.Save();
        _trayIconService.UpdateAutoCleanState(s.AutoCleanEnabled);
        MemorySparkline.ShowThreshold = s.AutoCleanEnabled;
        UpdateIdleStatusBanner();
    }

    private void ThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ThresholdValueText is null) return;

        int val = (int)Math.Round(e.NewValue);
        ThresholdValueText.Text = LocalizationService.IsTurkish ? $"%{val}" : $"{val}%";
        MemorySparkline.ThresholdPercent = val;

        if (_isLoadingSettings || !IsLoaded) return;

        _settingsService.Current.AutoCleanThresholdPercent = val;
        _settingsService.Save();
    }

    private void CooldownRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings || !IsLoaded) return;
        if (sender is RadioButton { Tag: string tagStr } && int.TryParse(tagStr, out int mins))
        {
            _settingsService.Current.AutoCleanCooldownMinutes = mins;
            _settingsService.Save();
        }
    }

    private void AutoModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings || !IsLoaded) return;
        _settingsService.Current.AutoCleanMode = AutoModeSoftRadio.IsChecked == true
            ? CleanMode.Soft
            : CleanMode.Balanced;
        _settingsService.Save();
    }

    private void StartWithWindowsToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings || !IsLoaded) return;

        bool enable = StartWithWindowsToggle.IsChecked == true;
        bool ok = _settingsService.ApplyStartupRegistration(enable);
        if (ok)
        {
            _settingsService.Current.StartWithWindows = enable;
            _settingsService.Save();
        }
    }

    private async Task SilentStartupUpdateCheckAsync()
    {
        var result = await _updateService.CheckForUpdatesAsync().ConfigureAwait(false);
        if (result.Status == UpdateStatus.UpdateAvailable)
        {
            _availableUpdate = result;
            Dispatcher.Invoke(() =>
            {
                CheckUpdatesLabel.Text = LocalizationService.UpdateInstallButton;
                UpdateStatusText.Text = LocalizationService.UpdateAvailable(result.LatestTag ?? "");
                UpdateStatusText.Foreground = (Brush)FindResource("AccentSoftBrush");
                SetFeedbackBanner(LocalizationService.UpdateAvailable(result.LatestTag ?? ""), isHighlight: true);
            });
        }
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isCheckingUpdate) return;
        _isCheckingUpdate = true;
        CheckUpdatesButton.IsEnabled = false;

        try
        {
            // If an update was already discovered, download & install it cleanly
            if (_availableUpdate?.Status == UpdateStatus.UpdateAvailable)
            {
                if (string.IsNullOrWhiteSpace(_availableUpdate.AssetDownloadUrl))
                {
                    OpenUrl(_availableUpdate.ReleaseUrl ?? UpdateService.ReleasesPageUrl);
                    return;
                }

                var progress = new Progress<int>(pct =>
                {
                    UpdateStatusText.Text = LocalizationService.UpdateDownloading(pct);
                });

                UpdateStatusText.Text = LocalizationService.UpdateDownloading(0);
                var (ok, err) = await _updateService.DownloadAndStageUpdateAsync(_availableUpdate, progress);
                if (ok)
                {
                    ((App)Application.Current).ExitApplication();
                    return;
                }

                UpdateStatusText.Text = LocalizationService.UpdateFailed(err ?? "Error");
                OpenUrl(_availableUpdate.ReleaseUrl ?? UpdateService.ReleasesPageUrl);
                return;
            }

            UpdateStatusText.Foreground = (Brush)FindResource("TextMutedBrush");
            UpdateStatusText.Text = LocalizationService.CheckingUpdatesText;

            var result = await _updateService.CheckForUpdatesAsync();
            switch (result.Status)
            {
                case UpdateStatus.UpdateAvailable:
                    _availableUpdate = result;
                    UpdateStatusText.Text = LocalizationService.UpdateAvailable(result.LatestTag ?? "");
                    UpdateStatusText.Foreground = (Brush)FindResource("AccentSoftBrush");
                    CheckUpdatesLabel.Text = LocalizationService.UpdateInstallButton;
                    break;

                case UpdateStatus.UpToDate:
                    _availableUpdate = null;
                    UpdateStatusText.Text = LocalizationService.UpdateUpToDate(UpdateService.CurrentVersionTag);
                    CheckUpdatesLabel.Text = LocalizationService.CheckUpdatesButton;
                    break;

                case UpdateStatus.NoPublicRelease:
                    _availableUpdate = null;
                    UpdateStatusText.Text = LocalizationService.UpdateNoPublicRelease;
                    break;

                default:
                    _availableUpdate = null;
                    UpdateStatusText.Text = LocalizationService.UpdateFailed(result.ErrorMessage ?? "Network error");
                    break;
            }
        }
        finally
        {
            _isCheckingUpdate = false;
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    private void LicenseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new LicenseDialog { Owner = this };
        dialog.ShowDialog();
    }

    private void GitHubButton_Click(object sender, RoutedEventArgs e) => OpenUrl(GitHubProfileUrl);

    private static void OpenUrl(string url)
    {
        if (!UpdateService.IsTrustedGitHubUrl(url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }
}
