using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FreshYourRAM.Native;

public static class WindowBackdropHelper
{
    public static void ApplyWindows11Chrome(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == nint.Zero)
        {
            return;
        }

        // Enable immersive dark mode
        int dark = 1;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));

        // Rounded corners on Windows 11
        int cornerPref = NativeMethods.DwmwcpRound;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));

        // Subtle matte neutral border (#272A32 in COLORREF BGR: 0x00322A27)
        int borderColor = 0x00322A27;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DwmwaBorderColor, ref borderColor, sizeof(int));

        // Try Mica backdrop on Windows 11 22H2+ (silently ignored on older builds)
        if (Environment.OSVersion.Version.Build >= 22621)
        {
            int backdrop = NativeMethods.DwmsbtMainWindow;
            _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DwmwaSystemBackdropType, ref backdrop, sizeof(int));
        }
    }
}
