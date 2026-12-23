using System.IO;
using FreshYourRAM.Models;
using FreshYourRAM.Services;
using Xunit;

namespace FreshYourRAM.Tests;

public sealed class MemorySafetyAndServiceTests
{
    [Fact]
    public void Snapshot_ReturnsValidPhysicalMemoryMetrics()
    {
        var service = new MemoryService();
        var snap = service.GetSnapshot();

        Assert.True(snap.TotalPhysicalBytes > 1024UL * 1024 * 512, "Total RAM should exceed 512 MB");
        Assert.True(snap.AvailablePhysicalBytes <= snap.TotalPhysicalBytes);
        Assert.InRange(snap.LoadPercent, 0.1, 100.0);
        Assert.Equal(snap.TotalPhysicalBytes - snap.AvailablePhysicalBytes, snap.UsedPhysicalBytes);
    }

    [Fact]
    public void ShouldProtectProcess_AlwaysProtectsCriticalAndSelfProcesses()
    {
        var service = new MemoryService();
        var options = new CleanOptions { ProtectForegroundApp = false, IsAutomatic = false };

        Assert.True(service.ShouldProtectProcess(Environment.ProcessId, "anything", options));
        Assert.True(service.ShouldProtectProcess(99999, "dwm", options));
        Assert.True(service.ShouldProtectProcess(99999, "audiodg", options));
        Assert.True(service.ShouldProtectProcess(99999, "svchost", options));
        Assert.True(service.ShouldProtectProcess(99999, "FreshYourRAM", options));
    }

    [Fact]
    public void ShouldProtectProcess_RespectsUserExclusionList_ForAllChromeProcesses()
    {
        var service = new MemoryService();
        var options = new CleanOptions
        {
            ProtectForegroundApp = false,
            IsAutomatic = false,
            ExcludedProcessKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome", "code" }
        };

        Assert.True(service.ShouldProtectProcess(1001, "chrome", options));
        Assert.True(service.ShouldProtectProcess(1002, "CHROME", options));
        Assert.True(service.ShouldProtectProcess(2001, "code", options));
        Assert.False(service.ShouldProtectProcess(3001, "notepad", options));
    }

    [Fact]
    public void ShouldProtectProcess_AutoCleanProtectsEntireForegroundApp_ManualProtectsActivePid()
    {
        var service = new MemoryService();

        var autoOpts = new CleanOptions
        {
            ProtectForegroundApp = true,
            IsAutomatic = true,
            ForegroundProcessId = 5000,
            ForegroundProcessKey = "chrome"
        };

        // Background Chrome tabs (different PID) are ALSO protected during automatic clean
        Assert.True(service.ShouldProtectProcess(5000, "chrome", autoOpts));
        Assert.True(service.ShouldProtectProcess(5001, "chrome", autoOpts));
        Assert.False(service.ShouldProtectProcess(6000, "discord", autoOpts));

        var manualOpts = new CleanOptions
        {
            ProtectForegroundApp = true,
            IsAutomatic = false,
            ForegroundProcessId = 5000,
            ForegroundProcessKey = "chrome"
        };

        // Active window PID is protected; background idle Chrome renderer PID can shed cold pages safely
        Assert.True(service.ShouldProtectProcess(5000, "chrome", manualOpts));
        Assert.False(service.ShouldProtectProcess(5001, "chrome", manualOpts));
    }

    [Fact]
    public void ProcessGrouping_AggregatesProcessesAndRespectsExclusions()
    {
        var service = new MemoryService();
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "explorer" };
        var groups = service.GetProcessGroups("explorer", excluded);

        Assert.NotEmpty(groups);
        // Ensure no duplicate ProcessKey entries
        var distinctKeys = groups.Select(g => g.ProcessKey).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Assert.Equal(groups.Count, distinctKeys);

        // Verify sorted descending by working set
        for (int i = 1; i < groups.Count; i++)
        {
            Assert.True(groups[i - 1].TotalWorkingSetBytes >= groups[i].TotalWorkingSetBytes);
        }

        var explorerGroup = groups.FirstOrDefault(g => g.ProcessKey.Equals("explorer", StringComparison.OrdinalIgnoreCase));
        if (explorerGroup is not null)
        {
            Assert.True(explorerGroup.IsProtected);
            Assert.True(explorerGroup.IsActiveForeground);
        }
    }

    [Fact]
    public void SettingsService_PersistsToggleAndStatsCleanly()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"FreshYourRAM_Test_{Guid.NewGuid():N}.json");
        try
        {
            var svc = new SettingsService(tempFile);
            Assert.Equal("en", svc.Current.Language);
            Assert.True(svc.Current.ProtectForegroundApp);
            Assert.True(svc.Current.AutoCleanEnabled);

            svc.Current.Language = "tr";
            bool added = svc.ToggleExcludedProcess("Chrome");
            Assert.True(added);
            Assert.Contains("chrome", svc.Current.GetExcludedSet());

            svc.Current.AutoCleanThresholdPercent = 85;
            svc.Save();

            var reloaded = new SettingsService(tempFile);
            Assert.Equal("tr", reloaded.Current.Language);
            Assert.Equal(85, reloaded.Current.AutoCleanThresholdPercent);
            Assert.Contains("chrome", reloaded.Current.GetExcludedSet());

            bool removed = reloaded.ToggleExcludedProcess("chrome");
            Assert.False(removed);
            Assert.DoesNotContain("chrome", reloaded.Current.GetExcludedSet());
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void LocalizationService_DefaultsToEnglishAndSwitchesLive()
    {
        LocalizationService.SetLanguage("en");
        Assert.False(LocalizationService.IsTurkish);
        Assert.Equal("Clean Memory Now", LocalizationService.CleanButtonIdle);

        LocalizationService.SetLanguage("tr");
        Assert.True(LocalizationService.IsTurkish);
        Assert.Equal("Belleği Temizle", LocalizationService.CleanButtonIdle);

        LocalizationService.SetLanguage("en");
        Assert.False(LocalizationService.IsTurkish);
    }

    [Fact]
    public async Task SoftClean_RunsSafelyWithoutKillingAnyProcess()
    {
        var service = new MemoryService();
        int beforeCount = System.Diagnostics.Process.GetProcesses().Length;

        var result = await service.CleanAsync(CleanMode.Soft, new CleanOptions
        {
            ProtectForegroundApp = true,
            IsAutomatic = false,
            ExcludedProcessKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome" }
        });

        int afterCount = System.Diagnostics.Process.GetProcesses().Length;

        Assert.Equal(CleanMode.Soft, result.Mode);
        Assert.True(result.Duration >= TimeSpan.Zero);
        Assert.True(result.Before.TotalPhysicalBytes > 0);
        Assert.True(result.After.TotalPhysicalBytes > 0);
        // Sanity check: processes were NOT mass-killed
        Assert.True(afterCount >= beforeCount - 15);
    }

    [Fact]
    public void FormatBytes_FormatsCleanHumanReadableStrings()
    {
        Assert.Equal("512 B", MemorySnapshot.FormatBytes(512));
        Assert.Equal("2 KB", MemorySnapshot.FormatBytes(2048));
        Assert.Equal("256.0 MB", MemorySnapshot.FormatBytes(256UL * 1024 * 1024));
        Assert.Equal("256 MB", MemorySnapshot.FormatBytes(256UL * 1024 * 1024, decimals: 0));
        Assert.Equal("2.50 GB", MemorySnapshot.FormatBytes((ulong)(2.5 * 1024 * 1024 * 1024)));
    }
}
