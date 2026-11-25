using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 通过 WinEvent 钩子跟踪被置顶窗口的位置变化与销毁。
/// Track / Untrack / 事件回调都必须发生在安装钩子的线程上（要求带消息循环，即 UI 线程）。
/// </summary>
public sealed class PinnedWindowTracker
{
    private readonly HashSet<nint> _trackedWindows = [];
    private readonly object _sync = new();
    private readonly User32.WinEventProc _winEventCallback;
    private nint _hook;

    /// <summary>被跟踪窗口移动 / 改变大小。</summary>
    public event Action<nint>? WindowChanged;

    /// <summary>被跟踪窗口被销毁。</summary>
    public event Action<nint>? WindowClosed;

    public PinnedWindowTracker()
    {
        _winEventCallback = OnWinEvent;
    }

    public void Track(nint windowHandle)
    {
        if (windowHandle == 0)
        {
            return;
        }

        lock (_sync)
        {
            _trackedWindows.Add(windowHandle);
            EnsureHook();
        }
    }

    public void Untrack(nint windowHandle)
    {
        lock (_sync)
        {
            if (_trackedWindows.Remove(windowHandle) && _trackedWindows.Count == 0)
            {
                ReleaseHook();
            }
        }
    }

    private void EnsureHook()
    {
        if (_hook != 0)
        {
            return;
        }

        _hook = User32.SetWinEventHook(
            User32.EVENT_OBJECT_DESTROY,
            User32.EVENT_OBJECT_LOCATIONCHANGE,
            0,
            Marshal.GetFunctionPointerForDelegate(_winEventCallback),
            0,
            0,
            User32.WINEVENT_OUTOFCONTEXT | User32.WINEVENT_SKIPOWNPROCESS);
    }

    private void ReleaseHook()
    {
        if (_hook == 0)
        {
            return;
        }

        User32.UnhookWinEvent(_hook);
        _hook = 0;
    }

    private void OnWinEvent(nint hook, uint evt, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == 0 || idObject != User32.OBJID_WINDOW)
        {
            return;
        }

        lock (_sync)
        {
            if (!_trackedWindows.Contains(hwnd))
            {
                return;
            }

            if (evt == User32.EVENT_OBJECT_DESTROY)
            {
                _trackedWindows.Remove(hwnd);
                if (_trackedWindows.Count == 0)
                {
                    ReleaseHook();
                }
            }
        }

        if (evt == User32.EVENT_OBJECT_DESTROY)
        {
            WindowClosed?.Invoke(hwnd);
        }
        else
        {
            WindowChanged?.Invoke(hwnd);
        }
    }
}
