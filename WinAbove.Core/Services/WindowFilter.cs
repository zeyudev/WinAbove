using System;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>判断窗口能否作为置顶目标：排除自身进程窗口、桌面与任务栏。</summary>
public static unsafe class WindowFilter
{
    private const int ClassNameCapacity = 256;

    /// <summary>取窗口所属的顶层窗口（处理 XAML Islands 等子窗口）。</summary>
    public static nint GetRootWindow(nint windowHandle)
        => windowHandle == 0 ? 0 : User32.GetAncestor(windowHandle, User32.GA_ROOT);

    /// <summary>是否可作为置顶 / 预览目标。</summary>
    public static bool IsPinnable(nint windowHandle)
    {
        if (windowHandle == 0 || !User32.IsWindow(windowHandle) || !User32.IsWindowVisible(windowHandle))
        {
            return false;
        }

        return !IsOwnWindow(windowHandle) && !IsShellWindow(windowHandle);
    }

    /// <summary>是否属于 WinAbove 自身进程。</summary>
    public static bool IsOwnWindow(nint windowHandle)
    {
        User32.GetWindowThreadProcessId(windowHandle, out uint processId);
        return processId != 0 && processId == (uint)Environment.ProcessId;
    }

    /// <summary>是否为桌面 / 任务栏等外壳窗口。</summary>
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
