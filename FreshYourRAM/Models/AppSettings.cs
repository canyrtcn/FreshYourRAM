namespace FreshYourRAM.Models;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public CleanMode DefaultCleanMode { get; set; } = CleanMode.Balanced;
    public bool ProtectForegroundApp { get; set; } = true;
    public bool PauseDuringFullscreenOrGaming { get; set; } = true;

    public bool AutoCleanEnabled { get; set; } = true;
    public int AutoCleanThresholdPercent { get; set; } = 80;
    public int AutoCleanCooldownMinutes { get; set; } = 10;
    public CleanMode AutoCleanMode { get; set; } = CleanMode.Soft;

    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;

    public List<string> ExcludedProcessNames { get; set; } = [];

    // Lifetime lightweight telemetry (stored strictly locally)
    public ulong TotalFreedActiveBytes { get; set; }
    public ulong TotalStandbyClearedBytes { get; set; }
    public int TotalCleanCount { get; set; }
    public DateTime? LastCleanUtc { get; set; }
    public ulong LastFreedActiveBytes { get; set; }
    public ulong LastStandbyClearedBytes { get; set; }

    public HashSet<string> GetExcludedSet() =>
        new(ExcludedProcessNames.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim().ToLowerInvariant()),
            StringComparer.OrdinalIgnoreCase);
}
