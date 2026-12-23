using System.Diagnostics;
using FreshYourRAM.Native;

namespace FreshYourRAM.Services;

public sealed record ForegroundState(
    int? CurrentPid,
    string? CurrentProcessKey,
    int? LastExternalPid,
    string? LastExternalProcessKey,
    bool IsFullscreenOrBusy,
    string? BusyReason);

public sealed class ForegroundMonitorService
{
    private readonly int _selfPid = Environment.ProcessId;
    private int _cachedPid;
    private string? _cachedKey;
    private int? _lastExternalPid;
    private string? _lastExternalProcessKey;
    private DateTime _lastExternalUpdatedUtc = DateTime.MinValue;

    public ForegroundState Poll()
    {
        int? currentPid = null;
        string? currentKey = null;

        try
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd != nint.Zero)
            {
                _ = NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid > 0)
                {
                    int pidInt = (int)pid;
                    currentPid = pidInt;

                    // Cache PID -> process name so repeated polls avoid redundant Process lookups
                    if (pidInt == _cachedPid && !string.IsNullOrEmpty(_cachedKey))
                    {
                        currentKey = _cachedKey;
                    }
                    else
                    {
                        using var proc = Process.GetProcessById(pidInt);
                        currentKey = proc.ProcessName.ToLowerInvariant();
                        _cachedPid = pidInt;
                        _cachedKey = currentKey;
                    }

                    if (pidInt != _selfPid && !string.IsNullOrWhiteSpace(currentKey))
                    {
                        _lastExternalPid = pidInt;
                        _lastExternalProcessKey = currentKey;
                        _lastExternalUpdatedUtc = DateTime.UtcNow;
                    }
                }
            }
        }
        catch
        {
            _cachedPid = 0;
            _cachedKey = null;
        }

        if ((DateTime.UtcNow - _lastExternalUpdatedUtc) > TimeSpan.FromMinutes(2))
        {
            _lastExternalPid = null;
            _lastExternalProcessKey = null;
        }

        var (isBusy, reason) = DetectFullscreenOrBusy();

        return new ForegroundState(
            currentPid,
            currentKey,
            _lastExternalPid,
            _lastExternalProcessKey,
            isBusy,
            reason);
    }

    private static (bool IsBusy, string? Reason) DetectFullscreenOrBusy()
    {
        try
        {
            int hr = NativeMethods.SHQueryUserNotificationState(out var state);
            if (hr != 0)
            {
                return (false, null);
            }

            return state switch
            {
                NativeMethods.QueryUserNotificationState.RunningD3DFullScreen => (true, LocalizationService.FullscreenGameReason),
                NativeMethods.QueryUserNotificationState.PresentationMode => (true, LocalizationService.PresentationReason),
                NativeMethods.QueryUserNotificationState.Busy => (true, LocalizationService.FullscreenAppReason),
                _ => (false, null)
            };
        }
        catch
        {
            return (false, null);
        }
    }
}
