using FreshYourRAM.Services;

namespace FreshYourRAM.Models;

public sealed class ProcessGroupInfo
{
    public required string ProcessKey { get; init; }
    public required string DisplayName { get; init; }
    public int ProcessCount { get; init; }
    public ulong TotalWorkingSetBytes { get; init; }
    public ulong TotalPrivateBytes { get; init; }
    public bool IsProtected { get; set; }
    public bool IsActiveForeground { get; init; }
    public double BarPercent { get; init; }

    public string FormattedMemory => MemorySnapshot.FormatBytes(TotalWorkingSetBytes, decimals: 0);
    public string ProcessCountLabel => LocalizationService.FormatProcessCount(ProcessCount);
    public string ProtectedBadgeText => LocalizationService.ProtectedBadge;
    public string TrimButtonText => LocalizationService.TrimButton;
    public string ProtectTooltip => LocalizationService.ProtectButtonTooltip;
    public string TrimTooltip => LocalizationService.TrimButtonTooltip;
}
