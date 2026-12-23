namespace FreshYourRAM.Models;

public sealed record CleanOptions
{
    public bool ProtectForegroundApp { get; init; } = true;
    public bool IsAutomatic { get; init; }
    public int? ForegroundProcessId { get; init; }
    public string? ForegroundProcessKey { get; init; }
    public IReadOnlySet<string> ExcludedProcessKeys { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}

public sealed record CleanResult
{
    public CleanMode Mode { get; init; }
    public bool WasAutomatic { get; init; }
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
    public TimeSpan Duration { get; init; }

    public required MemorySnapshot Before { get; init; }
    public required MemorySnapshot After { get; init; }

    /// <summary>
    /// Direct reduction in active in-use physical memory (Working Sets trimmed).
    /// </summary>
    public ulong ActiveFreedBytes => Before.UsedPhysicalBytes > After.UsedPhysicalBytes
        ? Before.UsedPhysicalBytes - After.UsedPhysicalBytes
        : 0;

    /// <summary>
    /// Reduction in Standby Cache list (when elevated and Standby purge ran).
    /// </summary>
    public ulong StandbyClearedBytes => Before.HasDetailedListInfo && After.HasDetailedListInfo && Before.StandbyBytes > After.StandbyBytes
        ? Before.StandbyBytes - After.StandbyBytes
        : 0;

    /// <summary>
    /// Bytes reclaimed via kernel physical page combining (deduplication).
    /// </summary>
    public ulong CombinedBytes { get; init; }

    /// <summary>
    /// Estimated total breathing room reclaimed across active working sets and standby cache.
    /// </summary>
    public ulong TotalReclaimedBytes => ActiveFreedBytes + StandbyClearedBytes;

    public int ProcessesTrimmed { get; init; }
    public int ProcessesProtected { get; init; }
    public string? ProtectedForegroundName { get; init; }
    public bool UsedAdminPrivileges { get; init; }
    public bool StandbyPurged { get; init; }
    public bool SystemCacheTrimmed { get; init; }
    public bool ModifiedFlushed { get; init; }
    public string? InfoNote { get; init; }
}
