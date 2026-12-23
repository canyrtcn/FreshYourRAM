using System.IO;
using System.Text.Json;
using FreshYourRAM.Models;
using Microsoft.Win32;

namespace FreshYourRAM.Services;

public sealed class SettingsService
{
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRunValueName = "FreshYourRAM";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _settingsPath;
    private readonly object _sync = new();

    public AppSettings Current { get; private set; }

    public SettingsService(string? customSettingsPath = null)
    {
        _settingsPath = customSettingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FreshYourRAM",
            "settings.json");

        Current = Load();
    }

    public AppSettings Load()
    {
        lock (_sync)
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    var json = File.ReadAllText(_settingsPath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded is not null)
                    {
                        loaded.Language = LocalizationService.Normalize(loaded.Language);
                        loaded.AutoCleanThresholdPercent = Math.Clamp(loaded.AutoCleanThresholdPercent, 60, 95);
                        loaded.AutoCleanCooldownMinutes = Math.Clamp(loaded.AutoCleanCooldownMinutes, 2, 120);
                        loaded.ExcludedProcessNames ??= [];
                        Current = loaded;
                        return Current;
                    }
                }
            }
            catch
            {
                // Corrupt or unreadable settings fall back cleanly to defaults
            }

            Current = new AppSettings();
            return Current;
        }
    }

    public void Save()
    {
        lock (_sync)
        {
            try
            {
                var dir = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var tempPath = _settingsPath + ".tmp";
                var json = JsonSerializer.Serialize(Current, JsonOptions);
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _settingsPath, overwrite: true);
            }
            catch
            {
                // Ignore transient IO failures cleanly
            }
        }
    }

    public bool ToggleExcludedProcess(string processKey)
    {
        if (string.IsNullOrWhiteSpace(processKey))
        {
            return false;
        }

        var normalized = processKey.Trim().ToLowerInvariant();
        bool isNowProtected;

        lock (_sync)
        {
            var existingIndex = Current.ExcludedProcessNames.FindIndex(
                x => string.Equals(x, normalized, StringComparison.OrdinalIgnoreCase));

            if (existingIndex >= 0)
            {
                Current.ExcludedProcessNames.RemoveAt(existingIndex);
                isNowProtected = false;
            }
            else
            {
                Current.ExcludedProcessNames.Add(normalized);
                isNowProtected = true;
            }
        }

        Save();
        return isNowProtected;
    }

    public void RecordCleanResult(CleanResult result)
    {
        lock (_sync)
        {
            Current.TotalCleanCount++;
            Current.TotalFreedActiveBytes += result.ActiveFreedBytes;
            Current.TotalStandbyClearedBytes += result.StandbyClearedBytes;
            Current.LastCleanUtc = result.TimestampUtc;
            Current.LastFreedActiveBytes = result.ActiveFreedBytes;
            Current.LastStandbyClearedBytes = result.StandbyClearedBytes;
        }

        Save();
    }

    public bool ApplyStartupRegistration(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: true);
            if (key is null)
            {
                return false;
            }

            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return false;
                }

                key.SetValue(AppRunValueName, $"\"{exePath}\" --minimized");
            }
            else
            {
                if (key.GetValue(AppRunValueName) is not null)
                {
                    key.DeleteValue(AppRunValueName, throwOnMissingValue: false);
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool IsStartupRegistered()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
            return key?.GetValue(AppRunValueName) is string val && !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }
}
