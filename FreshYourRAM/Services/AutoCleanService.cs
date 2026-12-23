using FreshYourRAM.Models;

namespace FreshYourRAM.Services;

public sealed class AutoCleanService
{
    private readonly MemoryService _memoryService;
    private readonly SettingsService _settingsService;
    private readonly ForegroundMonitorService _foregroundMonitor;

    private DateTime _lastAutoCleanUtc = DateTime.MinValue;
    private int _isEvaluating;

    public event EventHandler<CleanResult>? AutoCleanCompleted;

    public string StatusSummary { get; private set; } = string.Empty;

    public AutoCleanService(
        MemoryService memoryService,
        SettingsService settingsService,
        ForegroundMonitorService foregroundMonitor)
    {
        _memoryService = memoryService;
        _settingsService = settingsService;
        _foregroundMonitor = foregroundMonitor;
    }

    public async Task EvaluateAsync(MemorySnapshot snapshot, ForegroundState foreground, CancellationToken ct = default)
    {
        var settings = _settingsService.Current;
        if (!settings.AutoCleanEnabled)
        {
            StatusSummary = LocalizationService.IdleBannerManual;
            return;
        }

        if (settings.PauseDuringFullscreenOrGaming && foreground.IsFullscreenOrBusy)
        {
            StatusSummary = LocalizationService.IdleBannerFullscreen(
                foreground.BusyReason ?? LocalizationService.FullscreenAppReason);
            return;
        }

        var cooldown = TimeSpan.FromMinutes(settings.AutoCleanCooldownMinutes);
        var elapsed = DateTime.UtcNow - _lastAutoCleanUtc;
        if (_lastAutoCleanUtc != DateTime.MinValue && elapsed < cooldown)
        {
            return;
        }

        if (snapshot.LoadPercent < settings.AutoCleanThresholdPercent)
        {
            StatusSummary = LocalizationService.IdleBannerAuto(settings.AutoCleanThresholdPercent);
            return;
        }

        if (Interlocked.CompareExchange(ref _isEvaluating, 1, 0) != 0)
        {
            return;
        }

        try
        {
            StatusSummary = LocalizationService.CleaningInProgressBanner;
            var options = new CleanOptions
            {
                IsAutomatic = true,
                ProtectForegroundApp = settings.ProtectForegroundApp,
                ForegroundProcessId = foreground.CurrentPid,
                ForegroundProcessKey = foreground.CurrentProcessKey,
                ExcludedProcessKeys = settings.GetExcludedSet()
            };

            var result = await _memoryService.CleanAsync(settings.AutoCleanMode, options, ct).ConfigureAwait(false);
            _lastAutoCleanUtc = DateTime.UtcNow;
            _settingsService.RecordCleanResult(result);

            AutoCleanCompleted?.Invoke(this, result);
        }
        catch
        {
            StatusSummary = LocalizationService.IdleBannerAuto(settings.AutoCleanThresholdPercent);
        }
        finally
        {
            Interlocked.Exchange(ref _isEvaluating, 0);
        }
    }
}
