using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace FreshYourRAM.Native;

public static class PrivilegeHelper
{
    public const string SeProfileSingleProcessPrivilege = "SeProfileSingleProcessPrivilege";
    public const string SeIncreaseQuotaPrivilege = "SeIncreaseQuotaPrivilege";
    public const string SeDebugPrivilege = "SeDebugPrivilege";

    public static bool IsElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool EnablePrivilege(string privilegeName)
    {
        if (!NativeMethods.OpenProcessToken(
                NativeMethods.GetCurrentProcess(),
                NativeMethods.TokenAdjustPrivileges | NativeMethods.TokenQuery,
                out nint tokenHandle))
        {
            return false;
        }

        try
        {
            if (!NativeMethods.LookupPrivilegeValue(null, privilegeName, out var luid))
            {
                return false;
            }

            var tp = new NativeMethods.TokenPrivileges
            {
                PrivilegeCount = 1,
                Privileges = new NativeMethods.LuidAndAttributes
                {
                    Luid = luid,
                    Attributes = NativeMethods.SePrivilegeEnabled
                }
            };

            if (!NativeMethods.AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, nint.Zero, nint.Zero))
            {
                return false;
            }

            return Marshal.GetLastWin32Error() != NativeMethods.ErrorNotAllAssigned;
        }
        finally
        {
            NativeMethods.CloseHandle(tokenHandle);
        }
    }

    public static void EnableMemoryPrivileges()
    {
        EnablePrivilege(SeProfileSingleProcessPrivilege);
        EnablePrivilege(SeIncreaseQuotaPrivilege);
        EnablePrivilege(SeDebugPrivilege);
    }

    public static bool RelaunchAsAdministrator()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                return false;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "--elevated-restart",
                UseShellExecute = true,
                Verb = "runas"
            };

            Process.Start(startInfo);
            return true;
        }
        catch
        {
            // User declined UAC prompt or launch failed
            return false;
        }
    }
}
