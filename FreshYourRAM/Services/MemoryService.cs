using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using FreshYourRAM.Models;
using FreshYourRAM.Native;

namespace FreshYourRAM.Services;

public sealed class MemoryService
{
    private const ulong MinProcessWorkingSetToTrimBytes = 12UL * 1024 * 1024; // Skip tiny <12 MB processes

    private static readonly HashSet<string> CriticalSystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "idle",
        "system",
        "registry",
        "smss",
        "csrss",
        "wininit",
        "services",
        "lsass",
        "lsaiso",
        "winlogon",
        "dwm",
        "fontdrvhost",
        "audiodg",
        "memory compression",
        "secure system",
        "ntoskrnl",
        "sihost",
        "ctfmon",
        "conhost",
        "wudfhost",
        "dashost",
        "svchost",
        "msmpeng",
        "securityhealthservice",
        "spoolsv",
        "freshyourram"
    };

    private static readonly Dictionary<string, string> KnownFriendlyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = "Google Chrome",
        ["msedge"] = "Microsoft Edge",
        ["firefox"] = "Mozilla Firefox",
        ["brave"] = "Brave Browser",
        ["opera"] = "Opera",
        ["vivaldi"] = "Vivaldi",
        ["code"] = "Visual Studio Code",
        ["devenv"] = "Visual Studio",
        ["rider64"] = "JetBrains Rider",
        ["idea64"] = "IntelliJ IDEA",
        ["discord"] = "Discord",
        ["spotify"] = "Spotify",
        ["telegram"] = "Telegram",
        ["whatsapp"] = "WhatsApp",
        ["slack"] = "Slack",
        ["ms-teams"] = "Microsoft Teams",
        ["steam"] = "Steam",
        ["steamwebhelper"] = "Steam Web Helper",
        ["explorer"] = "Windows Explorer",
        ["obsidian"] = "Obsidian",
        ["notion"] = "Notion",
        ["antigravity"] = "Antigravity",
        ["powershell"] = "Windows PowerShell",
        ["pwsh"] = "PowerShell",
        ["windowsterminal"] = "Windows Terminal",
        ["photoshop"] = "Adobe Photoshop",
        ["premiere"] = "Adobe Premiere Pro",
        ["blender"] = "Blender",
        ["obs64"] = "OBS Studio",
        ["vlc"] = "VLC Media Player",
        ["docker desktop"] = "Docker Desktop",
        ["vmmem"] = "WSL / Virtual Machine",
        ["vmmemwsl"] = "WSL2 Memory Engine"
    };

    private readonly ConcurrentDictionary<string, string> _displayNameCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _cleanLock = new(1, 1);
    private readonly int _selfPid = Environment.ProcessId;

    public bool IsElevated { get; }

    public MemoryService()
    {
        IsElevated = PrivilegeHelper.IsElevated();
        if (IsElevated)
        {
            PrivilegeHelper.EnableMemoryPrivileges();
        }
    }

    public static bool IsCriticalSystemProcess(string processKey) =>
        string.IsNullOrWhiteSpace(processKey) || CriticalSystemProcesses.Contains(processKey);

    public bool ShouldProtectProcess(int pid, string processKey, CleanOptions options)
    {
        if (pid == _selfPid || IsCriticalSystemProcess(processKey))
        {
            return true;
        }

        if (options.ExcludedProcessKeys.Contains(processKey))
        {
            return true;
        }

        if (options.ProtectForegroundApp)
        {
            if (options.IsAutomatic)
            {
                // During background auto-clean, protect the entire active foreground app family
                if (!string.IsNullOrWhiteSpace(options.ForegroundProcessKey) &&
                    string.Equals(processKey, options.ForegroundProcessKey, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (options.ForegroundProcessId.HasValue && pid == options.ForegroundProcessId.Value)
                {
                    return true;
                }
            }
            else
            {
                // During manual clean, protect the exact active window PID so active work stays silky smooth,
                // while background idle tabs/renderers can still safely shed cold pages (unless user pinned the app).
                if (options.ForegroundProcessId.HasValue && pid == options.ForegroundProcessId.Value)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public unsafe MemorySnapshot GetSnapshot()
    {
        var memStatus = new NativeMethods.MemoryStatusEx
        {
            dwLength = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>()
        };
        NativeMethods.GlobalMemoryStatusEx(ref memStatus);

        var perfInfo = new NativeMethods.PerformanceInformation
        {
            cb = (uint)Marshal.SizeOf<NativeMethods.PerformanceInformation>()
        };
        bool hasPerf = NativeMethods.GetPerformanceInfo(ref perfInfo, perfInfo.cb);

        ulong pageSize = hasPerf && perfInfo.PageSize > 0 ? (ulong)perfInfo.PageSize : 4096UL;
        ulong systemCacheBytes = hasPerf ? (ulong)perfInfo.SystemCache * pageSize : 0UL;
        ulong commitTotal = hasPerf ? (ulong)perfInfo.CommitTotal * pageSize : 0UL;
        ulong commitLimit = hasPerf ? (ulong)perfInfo.CommitLimit * pageSize : 0UL;
        uint processCount = hasPerf ? perfInfo.ProcessCount : 0u;

        bool hasDetailed = false;
        ulong standbyBytes = 0;
        ulong lowStandbyBytes = 0;
        ulong modifiedBytes = 0;
        ulong freeAndZeroBytes = 0;

        if (IsElevated)
        {
            NativeMethods.SystemMemoryListInfo listInfo = default;
            int size = sizeof(NativeMethods.SystemMemoryListInfo);
            int status = NativeMethods.NtQuerySystemInformation(
                NativeMethods.SystemMemoryListInformation,
                (nint)(&listInfo),
                size,
                out _);

            if (status == 0)
            {
                hasDetailed = true;
                ulong standbyPages = 0;
                for (int i = 0; i < 8; i++)
                {
                    standbyPages += listInfo.PageCountByPriority[i];
                }

                standbyBytes = standbyPages * pageSize;
                // Priorities 0..3 represent lowest-priority standby cache pages
                lowStandbyBytes = (listInfo.PageCountByPriority[0]
                    + listInfo.PageCountByPriority[1]
                    + listInfo.PageCountByPriority[2]
                    + listInfo.PageCountByPriority[3]) * pageSize;

                modifiedBytes = ((ulong)listInfo.ModifiedPageCount + (ulong)listInfo.ModifiedNoWritePageCount) * pageSize;
                freeAndZeroBytes = ((ulong)listInfo.FreePageCount + (ulong)listInfo.ZeroPageCount) * pageSize;
            }
        }

        return new MemorySnapshot
        {
            TotalPhysicalBytes = memStatus.ullTotalPhys,
            AvailablePhysicalBytes = memStatus.ullAvailPhys,
            StandbyBytes = standbyBytes,
            LowPriorityStandbyBytes = lowStandbyBytes,
            ModifiedBytes = modifiedBytes,
            FreeAndZeroBytes = freeAndZeroBytes,
            SystemCacheBytes = systemCacheBytes,
            CommitTotalBytes = commitTotal,
            CommitLimitBytes = commitLimit,
            ProcessCount = processCount,
            HasDetailedListInfo = hasDetailed,
            TimestampUtc = DateTime.UtcNow
        };
    }

    public List<ProcessGroupInfo> GetProcessGroups(string? activeForegroundKey, IReadOnlySet<string> excludedKeys)
    {
        var grouped = new Dictionary<string, (string DisplayName, int Count, ulong WorkingSet, ulong PrivateBytes)>(
            StringComparer.OrdinalIgnoreCase);

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return [];
        }

        foreach (var proc in processes)
        {
            using (proc)
            {
                try
                {
                    if (proc.Id <= 4 || proc.Id == _selfPid)
                    {
                        continue;
                    }

                    var key = proc.ProcessName.ToLowerInvariant();
                    if (IsCriticalSystemProcess(key))
                    {
                        continue;
                    }

                    ulong ws = (ulong)Math.Max(0, proc.WorkingSet64);
                    ulong priv = (ulong)Math.Max(0, proc.PrivateMemorySize64);
                    if (ws == 0)
                    {
                        continue;
                    }

                    if (grouped.TryGetValue(key, out var existing))
                    {
                        grouped[key] = (
                            existing.DisplayName,
                            existing.Count + 1,
                            existing.WorkingSet + ws,
                            existing.PrivateBytes + priv);
                    }
                    else
                    {
                        string displayName = ResolveFriendlyName(key, proc);
                        grouped[key] = (displayName, 1, ws, priv);
                    }
                }
                catch
                {
                    // Access denied or process exited
                }
            }
        }

        var ordered = grouped
            .Where(kv => kv.Value.WorkingSet >= 15UL * 1024 * 1024) // Show meaningful >= 15 MB apps
            .OrderByDescending(kv => kv.Value.WorkingSet)
            .Take(60)
            .ToList();

        ulong maxWs = ordered.Count > 0 ? Math.Max(1UL, ordered[0].Value.WorkingSet) : 1UL;

        var result = new List<ProcessGroupInfo>(ordered.Count);
        foreach (var (key, value) in ordered)
        {
            result.Add(new ProcessGroupInfo
            {
                ProcessKey = key,
                DisplayName = value.DisplayName,
                ProcessCount = value.Count,
                TotalWorkingSetBytes = value.WorkingSet,
                TotalPrivateBytes = value.PrivateBytes,
                IsProtected = excludedKeys.Contains(key),
                IsActiveForeground = !string.IsNullOrWhiteSpace(activeForegroundKey) &&
                                     string.Equals(key, activeForegroundKey, StringComparison.OrdinalIgnoreCase),
                BarPercent = Math.Clamp((double)value.WorkingSet / maxWs * 100.0, 4.0, 100.0)
            });
        }

        return result;
    }

    public async Task<CleanResult> CleanAsync(CleanMode mode, CleanOptions options, CancellationToken ct = default)
    {
        await _cleanLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => ExecuteClean(mode, options, ct), ct).ConfigureAwait(false);
        }
        finally
        {
            _cleanLock.Release();
        }
    }

    private unsafe CleanResult ExecuteClean(CleanMode mode, CleanOptions options, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var before = GetSnapshot();

        int trimmedCount = 0;
        int protectedCount = 0;
        ulong combinedBytes = 0;
        bool standbyPurged = false;
        bool systemCacheTrimmed = false;
        bool modifiedFlushed = false;

        // 1. Safe per-process Working Set trim (NEVER terminates or suspends any process!)
        Process[] processes = [];
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            // Ignore
        }

        foreach (var proc in processes)
        {
            using (proc)
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }

                try
                {
                    int pid = proc.Id;
                    if (pid <= 4)
                    {
                        continue;
                    }

                    string key = proc.ProcessName.ToLowerInvariant();
                    if (ShouldProtectProcess(pid, key, options))
                    {
                        if (!IsCriticalSystemProcess(key))
                        {
                            protectedCount++;
                        }
                        continue;
                    }

                    // Skip very small processes in Soft mode for minimal overhead
                    if (mode == CleanMode.Soft && (ulong)Math.Max(0, proc.WorkingSet64) < MinProcessWorkingSetToTrimBytes)
                    {
                        continue;
                    }

                    if (TryTrimProcessWorkingSet(pid))
                    {
                        trimmedCount++;
                    }
                }
                catch
                {
                    // Process exited or protected by OS PPL
                }
            }
        }

        // 2. Kernel-level safe memory optimizations (requires Administrator privileges)
        if (IsElevated && !ct.IsCancellationRequested)
        {
            // Deduplicate identical RAM pages across Chrome/Electron processes without closing anything
            combinedBytes = TryCombinePhysicalMemory();

            switch (mode)
            {
                case CleanMode.Soft:
                    standbyPurged = TryExecuteMemoryListCommand(NativeMethods.MemoryPurgeLowPriorityStandbyList);
                    break;

                case CleanMode.Balanced:
                    systemCacheTrimmed = TryTrimSystemFileCache();
                    standbyPurged = TryExecuteMemoryListCommand(NativeMethods.MemoryPurgeStandbyList);
                    break;

                case CleanMode.Deep:
                    modifiedFlushed = TryExecuteMemoryListCommand(NativeMethods.MemoryFlushModifiedList);
                    systemCacheTrimmed = TryTrimSystemFileCache();
                    standbyPurged = TryExecuteMemoryListCommand(NativeMethods.MemoryPurgeStandbyList);
                    break;
            }
        }

        // Give Windows memory manager a brief moment to update performance counters
        Thread.Sleep(180);

        var after = GetSnapshot();
        sw.Stop();

        string? infoNote = null;
        if (!IsElevated && mode is CleanMode.Balanced or CleanMode.Deep)
        {
            infoNote = LocalizationService.AdminRecommendedNote;
        }

        string? protectedFgLabel = null;
        if (options.ProtectForegroundApp && !string.IsNullOrWhiteSpace(options.ForegroundProcessKey))
        {
            protectedFgLabel = KnownFriendlyNames.TryGetValue(options.ForegroundProcessKey, out var known)
                ? known
                : options.ForegroundProcessKey;
        }

        return new CleanResult
        {
            Mode = mode,
            WasAutomatic = options.IsAutomatic,
            TimestampUtc = DateTime.UtcNow,
            Duration = sw.Elapsed,
            Before = before,
            After = after,
            CombinedBytes = combinedBytes,
            ProcessesTrimmed = trimmedCount,
            ProcessesProtected = protectedCount,
            ProtectedForegroundName = protectedFgLabel,
            UsedAdminPrivileges = IsElevated,
            StandbyPurged = standbyPurged,
            SystemCacheTrimmed = systemCacheTrimmed,
            ModifiedFlushed = modifiedFlushed,
            InfoNote = infoNote
        };
    }

    public async Task<(int TrimmedProcesses, ulong FreedBytes)> TrimProcessGroupAsync(
        string processKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(processKey) || IsCriticalSystemProcess(processKey))
        {
            return (0, 0);
        }

        return await Task.Run(() =>
        {
            int count = 0;
            ulong totalBefore = 0;
            ulong totalAfter = 0;
            var targetPids = new List<int>();

            foreach (var proc in Process.GetProcessesByName(processKey))
            {
                using (proc)
                {
                    try
                    {
                        if (proc.Id <= 4 || proc.Id == _selfPid)
                        {
                            continue;
                        }

                        totalBefore += (ulong)Math.Max(0, proc.WorkingSet64);
                        if (TryTrimProcessWorkingSet(proc.Id))
                        {
                            count++;
                            targetPids.Add(proc.Id);
                        }
                    }
                    catch
                    {
                        // Ignore
                    }
                }
            }

            if (count > 0)
            {
                Thread.Sleep(120);
                foreach (int pid in targetPids)
                {
                    if (ct.IsCancellationRequested) break;
                    try
                    {
                        using var p = Process.GetProcessById(pid);
                        totalAfter += (ulong)Math.Max(0, p.WorkingSet64);
                    }
                    catch
                    {
                        // Process exited
                    }
                }
            }

            ulong freed = totalBefore > totalAfter ? totalBefore - totalAfter : 0;
            return (count, freed);
        }, ct).ConfigureAwait(false);
    }

    public void TrimSelfMemory()
    {
        try
        {
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            NativeMethods.EmptyWorkingSet(NativeMethods.GetCurrentProcess());
        }
        catch
        {
            // Safe no-op
        }
    }

    private static bool TryTrimProcessWorkingSet(int pid)
    {
        nint handle = NativeMethods.OpenProcess(
            NativeMethods.ProcessQueryLimitedInformation | NativeMethods.ProcessSetQuota,
            false,
            pid);

        if (handle == nint.Zero)
        {
            return false;
        }

        try
        {
            return NativeMethods.EmptyWorkingSet(handle);
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    private static unsafe bool TryExecuteMemoryListCommand(int command)
    {
        int cmd = command;
        int status = NativeMethods.NtSetSystemInformation(
            NativeMethods.SystemMemoryListInformation,
            (nint)(&cmd),
            sizeof(int));

        return status == 0;
    }

    private static bool TryTrimSystemFileCache()
    {
        try
        {
            // Officially documented by Microsoft: passing (SIZE_T)-1 for both min & max flushes the system file cache.
            return NativeMethods.SetSystemFileCacheSize(nuint.MaxValue, nuint.MaxValue, 0);
        }
        catch
        {
            return false;
        }
    }

    private static unsafe ulong TryCombinePhysicalMemory()
    {
        try
        {
            var combineInfo = new NativeMethods.MemoryCombineInformationEx();
            int status = NativeMethods.NtSetSystemInformation(
                NativeMethods.SystemCombinePhysicalMemoryInformation,
                (nint)(&combineInfo),
                sizeof(NativeMethods.MemoryCombineInformationEx));

            if (status == 0 && combineInfo.PagesCombined > 0)
            {
                return (ulong)combineInfo.PagesCombined * 4096UL;
            }
        }
        catch
        {
            // Not supported or insufficient privileges
        }

        return 0;
    }

    private string ResolveFriendlyName(string key, Process proc)
    {
        if (KnownFriendlyNames.TryGetValue(key, out var known))
        {
            return known;
        }

        if (_displayNameCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        string resolved = ToReadableFallbackName(proc.ProcessName);
        try
        {
            var desc = proc.MainModule?.FileVersionInfo?.FileDescription;
            if (!string.IsNullOrWhiteSpace(desc) && desc.Length <= 42)
            {
                resolved = desc.Trim();
            }
        }
        catch
        {
            // Access denied on MainModule for some protected processes
        }

        _displayNameCache[key] = resolved;
        return resolved;
    }

    private static string ToReadableFallbackName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "App";
        }

        return char.ToUpperInvariant(raw[0]) + raw[1..];
    }
}
