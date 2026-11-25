using System;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 跟踪前台窗口，记住最后一个「非本进程」的可置顶窗口。
/// 热键 / 按钮触发时若 WinAbove 自身正获得焦点，就用它作为目标。
/// </summary>
public sealed class ForegroundWatcher
{
    private readonly User32.WinEventProc _callback;
    private nint _hook;

    public ForegroundWatcher()
    {
        _callback = OnForegroundChanged;
    }

    /// <summary>最后一个可置顶的外部窗口句柄。</summary>
    public nint LastExternalWindow { get; private set; }

    /// <summary>当前应作用的窗口：前台窗口可用则用它，否则退回最后的外部窗口。</summary>
    public nint GetTarget()
    {
        nint foreground = WindowFilter.GetRootWindow(User32.GetForegroundWindow());
        return WindowFilter.IsPinnable(foreground) ? foreground : LastExternalWindow;
    }

    /// <summary>开始跟踪（须在带消息循环的线程上调用）。</summary>
    public void Start()
    {
        if (_hook != 0)
        {
            return;
        }

        nint previous = User32.GetForegroundWindow();
        nint previousRoot = WindowFilter.GetRootWindow(previous);
        if (WindowFilter.IsPinnable(previousRoot))
        {
            LastExternalWindow = previousRoot;
        }

        _hook = User32.SetWinEventHook(
            User32.EVENT_SYSTEM_FOREGROUND,
            User32.EVENT_SYSTEM_FOREGROUND,
            0,
            Marshal.GetFunctionPointerForDelegate(_callback),
            0,
            0,
            User32.WINEVENT_OUTOFCONTEXT | User32.WINEVENT_SKIPOWNPROCESS);
    }

    public void Stop()
    {
        if (_hook == 0)
        {
            return;
        }

        User32.UnhookWinEvent(_hook);
        _hook = 0;
    }

    private void OnForegroundChanged(nint hook, uint evt, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != User32.OBJID_WINDOW)
        {
            return;
        }

        nint root = WindowFilter.GetRootWindow(hwnd);
        if (WindowFilter.IsPinnable(root))
        {
            LastExternalWindow = root;
        }
    }
}
