namespace FreshYourRAM.Models;

public sealed record MemorySnapshot
{
    public ulong TotalPhysicalBytes { get; init; }
    public ulong AvailablePhysicalBytes { get; init; }
    public ulong UsedPhysicalBytes => TotalPhysicalBytes > AvailablePhysicalBytes
        ? TotalPhysicalBytes - AvailablePhysicalBytes
        : 0;

    public double LoadPercent => TotalPhysicalBytes > 0
        ? Math.Clamp((double)UsedPhysicalBytes / TotalPhysicalBytes * 100.0, 0.0, 100.0)
        : 0.0;

    public ulong StandbyBytes { get; init; }
    public ulong LowPriorityStandbyBytes { get; init; }
    public ulong ModifiedBytes { get; init; }
    public ulong FreeAndZeroBytes { get; init; }
    public ulong SystemCacheBytes { get; init; }
    public ulong CommitTotalBytes { get; init; }
    public ulong CommitLimitBytes { get; init; }
    public uint ProcessCount { get; init; }
    public bool HasDetailedListInfo { get; init; }
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Best representation of reclaimable cached memory (Standby if elevated, otherwise SystemCache).
    /// </summary>
    public ulong CacheDisplayBytes => HasDetailedListInfo ? StandbyBytes : SystemCacheBytes;

    public static string FormatBytes(ulong bytes, int decimals = 2)
    {
        const double kb = 1024.0;
        const double mb = kb * 1024.0;
        const double gb = mb * 1024.0;

        if (bytes >= gb)
        {
            return $"{bytes / gb:F2} GB";
        }

        if (bytes >= mb)
        {
            return decimals == 0
                ? $"{bytes / mb:F0} MB"
                : $"{bytes / mb:F1} MB";
        }

        if (bytes >= kb)
        {
            return $"{bytes / kb:F0} KB";
        }

        return $"{bytes} B";
    }

    public static string FormatGigabytes(ulong bytes)
    {
        const double gb = 1024.0 * 1024.0 * 1024.0;
        return $"{bytes / gb:F1} GB";
    }
}
