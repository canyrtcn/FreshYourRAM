namespace FreshYourRAM.Services;

public static class LocalizationService
{
    public const string English = "en";
    public const string Turkish = "tr";

    private static string _language = English;

    public static string CurrentLanguage => _language;
    public static bool IsTurkish => string.Equals(_language, Turkish, StringComparison.OrdinalIgnoreCase);

    public static event EventHandler? LanguageChanged;

    public static void SetLanguage(string? languageCode)
    {
        var normalized = Normalize(languageCode);
        if (string.Equals(_language, normalized, StringComparison.Ordinal))
        {
            return;
        }

        _language = normalized;
        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    public static string Normalize(string? languageCode) =>
        string.Equals(languageCode?.Trim(), Turkish, StringComparison.OrdinalIgnoreCase)
            ? Turkish
            : English;

    public static string Pick(string en, string tr) => IsTurkish ? tr : en;

    // Navigation
    public static string TabOverview => Pick("Overview", "Genel");
    public static string TabApps => Pick("Apps", "Uygulamalar");
    public static string TabSettings => Pick("Settings", "Ayarlar");

    // Window chrome tooltips
    public static string TooltipAdminElevated => Pick(
        "Administrator privileges active (Standby & System Cache cleanup enabled)",
        "Yönetici yetkisi aktif (Standby ve Sistem Önbelleği temizliği açık)");
    public static string TooltipAdminStandard => Pick(
        "Run as Administrator (unlocks Standby & System Cache cleanup)",
        "Yönetici olarak yeniden başlat (Standby ve Sistem Önbelleği temizliğini açar)");
    public static string TooltipMinimize => Pick("Minimize to system tray", "Sistem tepsisine küçült");
    public static string TooltipClose => Pick("Close", "Kapat");

    // Overview
    public static string AvailableSuffix => Pick("available", "boşta");
    public static string StatUsed => Pick("In Use", "Kullanılan");
    public static string StatStandbyCache => Pick("Standby Cache", "Standby Önbellek");
    public static string StatSystemCache => Pick("System Cache", "Sistem Önbelleği");
    public static string StatAvailable => Pick("Available", "Kullanılabilir");
    public static string LiveMemoryFlow => Pick("Live Memory Usage", "Canlı Bellek Akışı");
    public static string NoCleanYet => Pick("No cleanup yet", "Henüz temizlik yapılmadı");
    public static string CleanLevelTitle => Pick("Cleanup Level", "Temizlik Seviyesi");
    public static string CleanSafeHint => Pick("Open apps are never closed", "Açık uygulamalar kapatılmaz");

    public static string ModeSoft => Pick("Soft", "Hafif");
    public static string ModeBalanced => Pick("Balanced", "Dengeli");
    public static string ModeDeep => Pick("Deep", "Derin");

    public static string ModeSoftDesc => Pick(
        "Gently trims unused working-set pages and low-priority standby cache without touching active apps or tabs.",
        "Açık uygulamaları kapatmadan sadece kullanılmayan bellek sayfalarını ve düşük öncelikli önbelleği yumuşakça temizler.");
    public static string ModeBalancedDesc => Pick(
        "Trims idle process working sets, flushes system file cache, and clears the standby list safely. No tabs are closed.",
        "Kullanılmayan bellek sayfalarını sıkıştırır, sistem önbelleğini ve Standby listesini güvenle boşaltır. Hiçbir sekme kapanmaz.");
    public static string ModeDeepDesc => Pick(
        "Flushes modified pages, combines duplicate pages, and maximizes free RAM. All open apps still remain untouched.",
        "Modified sayfaları diske yazar, özdeş sayfaları birleştirir ve maksimum RAM açar. Açık uygulamalarınız yine de kapatılmaz.");

    public static string CleanButtonIdle => Pick("Clean Memory Now", "Belleği Temizle");
    public static string CleanButtonWorking => Pick("Cleaning memory...", "Temizleniyor...");
    public static string CleaningInProgressBanner => Pick(
        "Releasing unused memory pages safely (open apps stay untouched)...",
        "Kullanılmayan bellek sayfaları güvenle serbest bırakılıyor (açık uygulamalar korunur)...");

    // Apps Tab
    public static string AppsIntro => Pick(
        "Click the shield to protect an app permanently, or trim its unused RAM without closing it.",
        "Kalkan simgesiyle bir uygulamayı kalıcı olarak koruyabilir veya kapatmadan kullanılmayan belleğini sıkıştırabilirsin.");
    public static string SearchPlaceholder => Pick(
        "Search apps (e.g. Chrome, Code, Discord)...",
        "Uygulama ara (ör. Chrome, Code, Discord)...");
    public static string RefreshButton => Pick("Refresh", "Yenile");
    public static string ProtectedBadge => Pick("Protected", "Korunuyor");
    public static string TrimButton => Pick("Trim", "Sıkıştır");
    public static string ProtectButtonTooltip => Pick("Add / remove from protection list", "Koruma listesine ekle / çıkar");
    public static string TrimButtonTooltip => Pick("Trim unused memory without closing the app", "Uygulamayı kapatmadan kullanılmayan belleğini sıkıştır");
    public static string AppsFooterDefault => Pick(
        "Protected apps are completely skipped during both manual and automatic cleanup.",
        "Korumalı uygulamalar hem manuel hem otomatik temizlikte tamamen atlanır.");

    public static string FormatProcessCount(int count) => IsTurkish
        ? $"{count} işlem"
        : count == 1 ? "1 process" : $"{count} processes";

    // Settings Tab
    public static string SectionLanguageTitle => Pick("Language", "Dil");
    public static string SectionLanguageSubtitle => Pick(
        "Interface language (saved automatically).",
        "Uygulama arayüz dili (otomatik hatırlanır).");

    public static string SectionProtectionTitle => Pick("Uninterrupted Work Protection", "Kesintisiz Çalışma Koruması");
    public static string SettingProtectActiveTitle => Pick("Protect active application", "Aktif uygulamayı koru");
    public static string SettingProtectActiveDesc => Pick(
        "Skips the window you are currently focused on so your workflow never stutters.",
        "O an kullandığın pencereye dokunmaz, akışını bozmaz.");
    public static string SettingFullscreenTitle => Pick("Gaming & fullscreen pause", "Oyun ve tam ekran koruması");
    public static string SettingFullscreenDesc => Pick(
        "Pauses automatic cleanup during fullscreen games, videos, or presentations.",
        "Tam ekran oyun, film veya sunum sırasında otomatik temizliği duraklatır.");

    public static string SectionAutoCleanTitle => Pick("Smart Auto-Clean", "Akıllı Otomatik Temizlik");
    public static string SectionAutoCleanDesc => Pick(
        "Quietly frees memory in the background whenever usage crosses your threshold.",
        "RAM belirlediğin eşiği aşınca arka planda sessizce temizler.");
    public static string SettingThresholdLabel => Pick("Trigger threshold", "Tetikleme eşiği");
    public static string SettingCooldownLabel => Pick("Minimum cooldown interval", "Minimum bekleme aralığı");
    public static string SettingAutoModeLabel => Pick("Auto-clean level", "Otomatik temizlik seviyesi");
    public static string AutoModeSoftLabel => Pick("Soft (Recommended)", "Hafif (Önerilen)");
    public static string AutoModeBalancedLabel => Pick("Balanced", "Dengeli");
    public static string CooldownMin(int mins) => IsTurkish ? $"{mins} dk" : $"{mins} min";

    public static string SectionTrayTitle => Pick("System Tray & Startup", "Sistem Tepsisi ve Başlangıç");
    public static string SettingMinimizeOnCloseTitle => Pick("Minimize to tray on close", "Kapatınca tepsiye küçült");
    public static string SettingMinimizeOnCloseDesc => Pick(
        "Stays quietly in the system tray with minimal background memory usage.",
        "Arka planda minimum bellek tüketerek saat yanında çalışmaya devam eder.");
    public static string SettingStartWindowsTitle => Pick("Start with Windows", "Windows ile başlat");
    public static string SettingStartWindowsDesc => Pick(
        "Starts minimized directly in the system tray when Windows boots.",
        "Bilgisayar açıldığında pencere açmadan doğrudan sistem tepsisinde başlar.");

    public static string SectionStatsTitle => Pick("Total Reclaimed", "Toplam Kazanım");
    public static string ExitAppButton => Pick("Exit", "Çıkış");

    // About & License & Updates
    public static string AboutLicenseLabel => Pick("MIT License", "MIT Lisansı");
    public static string AboutLicenseTooltip => Pick("View MIT License", "MIT Lisansını görüntüle");
    public static string AboutGithubTooltip => Pick("Open GitHub profile (canyrtcn)", "GitHub profilini aç (canyrtcn)");
    public static string LicenseDialogTitle => Pick("MIT License — FreshYourRAM", "MIT Lisansı — FreshYourRAM");
    public static string CloseDialogButton => Pick("Close", "Kapat");

    public static string CheckUpdatesButton => Pick("Check Updates", "Güncelleme Kontrol");
    public static string CheckingUpdatesText => Pick("Checking GitHub releases...", "GitHub sürümleri kontrol ediliyor...");
    public static string UpdateUpToDate(string ver) => IsTurkish
        ? $"Güncel sürüm kullanıyorsun ({ver})."
        : $"You're up to date ({ver}).";
    public static string UpdateAvailable(string ver) => IsTurkish
        ? $"Yeni sürüm hazır: {ver}"
        : $"New version available: {ver}";
    public static string UpdateInstallButton => Pick("Install Update", "Güncellemeyi Kur");
    public static string UpdateDownloading(int pct) => IsTurkish
        ? $"İndiriliyor... %{pct}"
        : $"Downloading... {pct}%";
    public static string UpdateNoPublicRelease => Pick(
        "No public releases found yet.",
        "Henüz herkese açık sürüm bulunamadı.");
    public static string UpdateFailed(string detail) => IsTurkish
        ? $"Güncelleme kontrolü başarısız: {detail}"
        : $"Update check failed: {detail}";
    public static string AppsEmptySearch => Pick(
        "No running applications match your filter.",
        "Aramanla eşleşen çalışan uygulama bulunamadı.");

    // Tray Menu
    public static string TrayOpen => Pick("Open FreshYourRAM", "FreshYourRAM'ı Aç");
    public static string TrayQuickClean => Pick("Quick Clean", "Hızlı Temizle");
    public static string TrayDeepClean => Pick("Deep Clean", "Derin Temizlik");
    public static string TrayExit => Pick("Exit", "Çıkış");
    public static string TrayAutoClean(bool enabled) => IsTurkish
        ? (enabled ? "✓ Otomatik Temizlik: Açık" : "○ Otomatik Temizlik: Kapalı")
        : (enabled ? "✓ Auto-Clean: On" : "○ Auto-Clean: Off");

    // Dynamic Banners & Notifications
    public static string BalloonTitle => Pick("FreshYourRAM — Cleanup Complete", "FreshYourRAM — Temizlik Tamamlandı");
    public static string ElevationAlreadyActive => Pick(
        "Administrator privileges are already active.",
        "Yönetici yetkisi zaten etkin.");
    public static string ElevationCancelled => Pick(
        "Administrator elevation was cancelled. Continuing in standard mode.",
        "Yönetici izni iptal edildi. Standart modda çalışmaya devam ediliyor.");
    public static string AdminRecommendedNote => Pick(
        "Enable Administrator mode (top-right shield) to also clear Standby & System Cache.",
        "Standby ve sistem önbelleği temizliği için sağ üstteki kalkanla Yönetici Modunu açabilirsin.");

    public static string FullscreenGameReason => Pick("Fullscreen game detected", "Tam ekran oyun algılandı");
    public static string PresentationReason => Pick("Presentation mode detected", "Sunum modu algılandı");
    public static string FullscreenAppReason => Pick("Fullscreen app detected", "Tam ekran uygulama algılandı");

    public static string IdleBannerFullscreen(string reason) => IsTurkish
        ? $"{reason} — otomatik temizlik duraklatıldı."
        : $"{reason} — auto-clean paused.";
    public static string IdleBannerAuto(int threshold) => IsTurkish
        ? $"Otomatik izleme açık (%{threshold} eşik) • Aktif pencere korunuyor."
        : $"Auto-clean active ({threshold}% threshold) • Active window protected.";
    public static string IdleBannerProtected => Pick(
        "Active app protection enabled • Open applications are never closed.",
        "Aktif uygulama koruması etkin • Açık uygulamalar kapatılmaz.");
    public static string IdleBannerManual => Pick(
        "Manual mode • Open applications are never closed during cleanup.",
        "Manuel mod • Temizlik sırasında hiçbir uygulama kapatılmaz.");

    public static string FormatLifetimeStats(int count, string totalFormatted) => IsTurkish
        ? $"{count} temizlik • Toplam {totalFormatted} açıldı"
        : $"{count} {(count == 1 ? "cleanup" : "cleanups")} • {totalFormatted} reclaimed";

    public static string FormatLastClean(string amount, string timeHm) => IsTurkish
        ? $"Son: {amount} ({timeHm})"
        : $"Last: {amount} ({timeHm})";

    public static string FormatProtectToggled(string processKey, bool added) => IsTurkish
        ? (added
            ? $"'{processKey}' koruma listesine eklendi — temizlikte hiçbir zaman dokunulmayacak."
            : $"'{processKey}' koruma listesinden çıkarıldı.")
        : (added
            ? $"'{processKey}' added to protection list — it will never be touched during cleanup."
            : $"'{processKey}' removed from protection list.");

    public static string FormatSingleTrimResult(string processKey, int count, string freedFormatted) => IsTurkish
        ? (count > 0
            ? $"'{processKey}' ({count} işlem) kapatılmadan sıkıştırıldı: {freedFormatted} serbest bırakıldı."
            : $"'{processKey}' için ek bellek sıkıştırması yapılamadı (korumalı veya zaten kompakt).")
        : (count > 0
            ? $"Trimmed '{processKey}' ({count} {(count == 1 ? "process" : "processes")}) safely: {freedFormatted} released."
            : $"No additional memory could be trimmed for '{processKey}'.");

    public static string FormatTrayTooltip(int percent, string usedGb, string totalGb)
    {
        string raw = IsTurkish
            ? $"FreshYourRAM • RAM %{percent}\n{usedGb} / {totalGb} kullanımda"
            : $"FreshYourRAM • RAM {percent}%\n{usedGb} / {totalGb} in use";
        return raw.Length > 63 ? raw[..63] : raw;
    }

    public const string MitLicenseFullText = """
MIT License

Copyright (c) 2026 canyrtcn

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
""";
}
