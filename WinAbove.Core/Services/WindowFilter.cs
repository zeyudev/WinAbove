using System;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public static unsafe class WindowFilter
{
    private const int ClassNameCapacity = 256;

    public static nint GetRootWindow(nint windowHandle)
        => windowHandle == 0 ? 0 : User32.GetAncestor(windowHandle, User32.GA_ROOT);

    public static bool IsPinnable(nint windowHandle)
    {
        if (windowHandle == 0 || !User32.IsWindow(windowHandle) || !User32.IsWindowVisible(windowHandle))
        {
            return false;
        }

        return !IsOwnWindow(windowHandle) && !IsShellWindow(windowHandle);
    }

    public static bool IsOwnWindow(nint windowHandle)
    {
        User32.GetWindowThreadProcessId(windowHandle, out uint processId);
        return processId != 0 && processId == (uint)Environment.ProcessId;
    }

    public static bool IsShellWindow(nint windowHandle)
    {
        string className = GetClassName(windowHandle);
        return className is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW";
    }

    private static string GetClassName(nint windowHandle)
    {
        char* buffer = stackalloc char[ClassNameCapacity];
        int length = User32.GetClassName(windowHandle, buffer, ClassNameCapacity);
        return length <= 0 ? string.Empty : new string(buffer, 0, length);
    }
}
