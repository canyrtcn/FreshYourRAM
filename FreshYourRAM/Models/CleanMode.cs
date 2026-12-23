using FreshYourRAM.Services;

namespace FreshYourRAM.Models;

public enum CleanMode
{
    Soft = 0,
    Balanced = 1,
    Deep = 2
}

public static class CleanModeExtensions
{
    public static string ToDisplayName(this CleanMode mode) => mode switch
    {
        CleanMode.Soft => LocalizationService.ModeSoft,
        CleanMode.Balanced => LocalizationService.ModeBalanced,
        CleanMode.Deep => LocalizationService.ModeDeep,
        _ => LocalizationService.ModeBalanced
    };

    public static string ToDescription(this CleanMode mode) => mode switch
    {
        CleanMode.Soft => LocalizationService.ModeSoftDesc,
        CleanMode.Balanced => LocalizationService.ModeBalancedDesc,
        CleanMode.Deep => LocalizationService.ModeDeepDesc,
        _ => string.Empty
    };
}
