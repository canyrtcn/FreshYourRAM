using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace FreshYourRAM.Services;

public enum UpdateStatus
{
    UpToDate,
    UpdateAvailable,
    NoPublicRelease,
    Error
}

public sealed record UpdateCheckResult
{
    public UpdateStatus Status { get; init; }
    public required Version CurrentVersion { get; init; }
    public Version? LatestVersion { get; init; }
    public string? LatestTag { get; init; }
    public string? ReleaseUrl { get; init; }
    public string? ReleaseNotes { get; init; }
    public string? AssetDownloadUrl { get; init; }
    public string? AssetFileName { get; init; }
    public string? ChecksumsDownloadUrl { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class UpdateService
{
    public const string RepoOwner = "canyrtcn";
    public const string RepoName = "FreshYourRAM";
    public const string LatestReleaseApiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
    public const string ReleasesPageUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases";
    private const long MaxUpdateDownloadBytes = 150L * 1024 * 1024;

    private static readonly HttpClient Http = CreateHttpClient();

    public static bool IsTrustedGitHubUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string host = uri.Host;
        return host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("githubusercontent.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
    }

    public static Version CurrentVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v is not null ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(1, 0, 0);
        }
    }

    public static string CurrentVersionTag => $"v{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}";

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        var current = CurrentVersion;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");

            using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult
                {
                    Status = UpdateStatus.NoPublicRelease,
                    CurrentVersion = current
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    Status = UpdateStatus.Error,
                    CurrentVersion = current,
                    ErrorMessage = $"HTTP {(int)response.StatusCode}"
                };
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            return ParseReleaseJson(doc.RootElement, current, IsCurrentBinaryStandalone());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new UpdateCheckResult
            {
                Status = UpdateStatus.Error,
                CurrentVersion = current,
                ErrorMessage = ex.Message
            };
        }
    }

    public static UpdateCheckResult ParseReleaseJson(JsonElement root, Version currentVersion, bool preferStandaloneAsset)
    {
        string tag = root.TryGetProperty("tag_name", out var tagProp) ? (tagProp.GetString() ?? string.Empty).Trim() : string.Empty;
        string rawHtmlUrl = root.TryGetProperty("html_url", out var urlProp) ? (urlProp.GetString() ?? ReleasesPageUrl) : ReleasesPageUrl;
        string htmlUrl = IsTrustedGitHubUrl(rawHtmlUrl) ? rawHtmlUrl : ReleasesPageUrl;
        string body = root.TryGetProperty("body", out var bodyProp) ? (bodyProp.GetString() ?? string.Empty) : string.Empty;

        if (!TryParseSemanticVersion(tag, out var latestVersion))
        {
            return new UpdateCheckResult
            {
                Status = UpdateStatus.Error,
                CurrentVersion = currentVersion,
                ErrorMessage = "Invalid release version tag"
            };
        }

        string? matchingAssetUrl = null;
        string? matchingAssetName = null;
        string? fallbackExeUrl = null;
        string? fallbackExeName = null;
        string? checksumsUrl = null;

        if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsProp.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? string.Empty) : string.Empty;
                string dlUrl = asset.TryGetProperty("browser_download_url", out var u) ? (u.GetString() ?? string.Empty) : string.Empty;
                if (string.IsNullOrWhiteSpace(name) || !IsTrustedGitHubUrl(dlUrl))
                {
                    continue;
                }

                if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                {
                    checksumsUrl = dlUrl;
                    continue;
                }

                if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool isStandalone = name.Contains("standalone", StringComparison.OrdinalIgnoreCase);
                if (isStandalone == preferStandaloneAsset)
                {
                    matchingAssetUrl = dlUrl;
                    matchingAssetName = name;
                }
                else if (fallbackExeUrl is null)
                {
                    fallbackExeUrl = dlUrl;
                    fallbackExeName = name;
                }
            }
        }

        bool hasUpdate = latestVersion > currentVersion;
        return new UpdateCheckResult
        {
            Status = hasUpdate ? UpdateStatus.UpdateAvailable : UpdateStatus.UpToDate,
            CurrentVersion = currentVersion,
            LatestVersion = latestVersion,
            LatestTag = tag,
            ReleaseUrl = htmlUrl,
            ReleaseNotes = body,
            AssetDownloadUrl = matchingAssetUrl ?? fallbackExeUrl,
            AssetFileName = matchingAssetName ?? fallbackExeName,
            ChecksumsDownloadUrl = checksumsUrl
        };
    }

    public static bool TryParseSemanticVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        string cleaned = tag.Trim();
        if (cleaned.StartsWith('v') || cleaned.StartsWith('V'))
        {
            cleaned = cleaned[1..];
        }

        int dashIdx = cleaned.IndexOf('-');
        if (dashIdx >= 0)
        {
            cleaned = cleaned[..dashIdx];
        }

        int plusIdx = cleaned.IndexOf('+');
        if (plusIdx >= 0)
        {
            cleaned = cleaned[..plusIdx];
        }

        string[] parts = cleaned.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || parts.Length > 4)
        {
            return false;
        }

        if (!int.TryParse(parts[0], out int major) || !int.TryParse(parts[1], out int minor))
        {
            return false;
        }

        int patch = parts.Length >= 3 && int.TryParse(parts[2], out int p) ? p : 0;
        version = new Version(major, minor, patch);
        return true;
    }

    public static bool VerifyPeExecutableHeader(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return false;
        }

        var info = new FileInfo(filePath);
        if (info.Length < 64 * 1024)
        {
            return false;
        }

        Span<byte> header = stackalloc byte[2];
        using var fs = File.OpenRead(filePath);
        return fs.Read(header) == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
    }

    public static string? ExtractExpectedSha256(string checksumsContent, string fileName)
    {
        if (string.IsNullOrWhiteSpace(checksumsContent) || string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        foreach (var rawLine in checksumsContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length < 66)
            {
                continue;
            }

            var tokens = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length >= 2)
            {
                string hash = tokens[0].Trim();
                string listedName = tokens[^1].Trim().TrimStart('*');
                if (hash.Length == 64 && listedName.Equals(fileName, StringComparison.OrdinalIgnoreCase))
                {
                    return hash;
                }
            }
        }

        return null;
    }

    public async Task<(bool Success, string? ErrorMessage)> DownloadAndStageUpdateAsync(
        UpdateCheckResult update,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        if (!IsTrustedGitHubUrl(update.AssetDownloadUrl) || string.IsNullOrWhiteSpace(update.AssetFileName))
        {
            return (false, "No trusted GitHub executable asset found in release.");
        }

        string? currentExePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExePath)
            || !currentExePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || currentExePath.IndexOfAny(['"', '\r', '\n']) >= 0)
        {
            return (false, "Unable to resolve a safe executable path.");
        }

        string stagingDir = Path.Combine(Path.GetTempPath(), $"FreshYourRAM_Update_{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDir);
        string stagedExePath = Path.Combine(stagingDir, "FreshYourRAM_new.exe");

        try
        {
            using (var resp = await Http.GetAsync(update.AssetDownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                long? totalBytes = resp.Content.Headers.ContentLength;
                if (totalBytes is > MaxUpdateDownloadBytes)
                {
                    return (false, "Update package exceeds maximum allowed size.");
                }

                await using var netStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var fileStream = File.Create(stagedExePath);

                byte[] buffer = new byte[81920];
                long downloaded = 0;
                int read;
                while ((read = await netStream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    downloaded += read;
                    if (downloaded > MaxUpdateDownloadBytes)
                    {
                        fileStream.Close();
                        File.Delete(stagedExePath);
                        return (false, "Update package exceeds maximum allowed size.");
                    }

                    await fileStream.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    if (totalBytes is > 0)
                    {
                        int pct = (int)Math.Clamp(downloaded * 100 / totalBytes.Value, 0, 100);
                        progress?.Report(pct);
                    }
                }
            }

            if (!VerifyPeExecutableHeader(stagedExePath))
            {
                File.Delete(stagedExePath);
                return (false, "Downloaded file failed executable validation.");
            }

            // Optional SHA-256 verification if SHA256SUMS.txt is published in the release
            if (IsTrustedGitHubUrl(update.ChecksumsDownloadUrl))
            {
                string sumsText = await Http.GetStringAsync(update.ChecksumsDownloadUrl, ct).ConfigureAwait(false);
                string? expectedHash = ExtractExpectedSha256(sumsText, update.AssetFileName);
                if (!string.IsNullOrWhiteSpace(expectedHash))
                {
                    await using var fs = File.OpenRead(stagedExePath);
                    byte[] actualBytes = await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false);
                    string actualHash = Convert.ToHexString(actualBytes);
                    if (!actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
                    {
                        fs.Close();
                        File.Delete(stagedExePath);
                        return (false, "SHA-256 checksum mismatch.");
                    }
                }
            }

            // Launch safe detached swap script that waits for our PID to exit, swaps the exe, and relaunches
            string updaterScript = Path.Combine(stagingDir, "apply_update.cmd");
            int pid = Environment.ProcessId;
            string escapedTarget = currentExePath.Replace("%", "%%");
            string escapedSource = stagedExePath.Replace("%", "%%");
            string escapedDir = stagingDir.Replace("%", "%%");
            string scriptContent = $"""
                @echo off
                setlocal
                set "TARGET={escapedTarget}"
                set "SOURCE={escapedSource}"
                :waitloop
                tasklist /FI "PID eq {pid}" 2>NUL | find /I "{pid}" >NUL
                if not errorlevel 1 (
                    timeout /t 1 /nobreak >NUL
                    goto waitloop
                )
                copy /Y "%SOURCE%" "%TARGET%" >NUL
                if errorlevel 1 exit /b 1
                start "" "%TARGET%"
                del /F /Q "%SOURCE%" >NUL 2>&1
                rd /S /Q "{escapedDir}" >NUL 2>&1
                """;

            await File.WriteAllTextAsync(updaterScript, scriptContent, ct).ConfigureAwait(false);

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"{updaterScript}\"",
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            });

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static bool IsCurrentBinaryStandalone()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
            {
                // Framework-dependent single-file build is < 2 MB; self-contained standalone build is > 25 MB
                return new FileInfo(exe).Length > 10L * 1024 * 1024;
            }
        }
        catch
        {
            // Ignore
        }

        return false;
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"FreshYourRAM/{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}");
        return client;
    }
}
