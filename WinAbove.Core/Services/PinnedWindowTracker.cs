using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 通过 WinEvent 跟踪被置顶窗口的位置变化与销毁，事件只按已跟踪窗口过滤。
/// 与 PowerToys AlwaysOnTop 一致：LOCATIONCHANGE 实时跟随，MOVESIZEEND 收尾校正。
/// </summary>
public sealed class PinnedWindowTracker
{
    private readonly HashSet<nint> _trackedWindows = [];
    private readonly object _sync = new();
    private readonly User32.WinEventProc _callback;
    private readonly List<nint> _hooks = [];

    /// <summary>被跟踪窗口移动 / 改变大小。</summary>
    public event Action<nint>? WindowChanged;

    /// <summary>被跟踪窗口被销毁。</summary>
    public event Action<nint>? WindowClosed;

    public PinnedWindowTracker()
    {
        _callback = OnWinEvent;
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
            EnsureHooks();
        }
    }

    public void Untrack(nint windowHandle)
    {
        lock (_sync)
        {
            if (_trackedWindows.Remove(windowHandle) && _trackedWindows.Count == 0)
            {
                RemoveHooks();
            }
        }
    }

    private void EnsureHooks()
    {
        if (_hooks.Count != 0)
        {
            return;
        }

        uint[] events =
        [
            User32.EVENT_OBJECT_LOCATIONCHANGE,
            User32.EVENT_OBJECT_DESTROY,
            User32.EVENT_SYSTEM_MOVESIZEEND,
        ];

        foreach (uint evt in events)
        {
            nint hook = User32.SetWinEventHook(
                evt,
                evt,
                0,
                Marshal.GetFunctionPointerForDelegate(_callback),
                0,
                0,
                User32.WINEVENT_OUTOFCONTEXT | User32.WINEVENT_SKIPOWNPROCESS);
            if (hook != 0)
            {
                _hooks.Add(hook);
            }
        }
    }

    private void RemoveHooks()
    {
        foreach (nint hook in _hooks)
        {
            User32.UnhookWinEvent(hook);
        }

        _hooks.Clear();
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
                    RemoveHooks();
                }
            }
        }

        if (evt == User32.EVENT_OBJECT_DESTROY)
        {
            WindowClosed?.Invoke(hwnd);
        }
        else if (evt is User32.EVENT_OBJECT_LOCATIONCHANGE or User32.EVENT_SYSTEM_MOVESIZEEND)
        {
            WindowChanged?.Invoke(hwnd);
        }
    }
}
