using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public sealed class PinnedWindowTracker
{
    private static readonly uint[] TrackedEvents =
    [
        User32.EVENT_OBJECT_LOCATIONCHANGE,
        User32.EVENT_OBJECT_DESTROY,
        User32.EVENT_SYSTEM_MOVESIZEEND,
    ];

    private readonly Dictionary<nint, uint> _trackedWindows = [];

    private readonly Dictionary<uint, List<nint>> _hooks = [];
    private readonly Lock _sync = new();
    private readonly User32.WinEventProc _callback;

    public event Action<nint>? WindowChanged;

    public event Action<nint>? WindowClosed;

    public PinnedWindowTracker()
    {
        _callback = OnWinEvent;
    }

    private static void OnHookThread(Action action)
    {
        if (InputHookThread.IsOnThread)
        {
            action();
        }
        else
        {
            InputHookThread.Invoke(action);
        }
    }

    public void Track(nint windowHandle)
    {
        if (windowHandle == 0)
        {
            return;
        }

        User32.GetWindowThreadProcessId(windowHandle, out uint processId);
        lock (_sync)
        {
            _trackedWindows[windowHandle] = processId;
            EnsureHooks(processId);
        }
    }

    public void Untrack(nint windowHandle)
    {
        lock (_sync)
        {
            if (!_trackedWindows.Remove(windowHandle, out uint processId) || processId == 0)
            {
                return;
            }

            if (!_trackedWindows.ContainsValue(processId))
            {
                RemoveHooks(processId);
            }
        }
    }

    /// <summary>
    /// 钩子按进程过滤：只收被置顶窗口所属进程的事件。
    /// 全桌面注册时 LOCATIONCHANGE 会把桌面上任何窗口的位置变化都投递进 UI 线程，
    /// 拖动窗口（鼠标事件最密集）时会被这些跨进程回调切成碎片。
    /// </summary>
    private void EnsureHooks(uint processId)
    {
        if (processId == 0 || _hooks.ContainsKey(processId))
        {
            return;
        }

        List<nint> hooks = [];
        foreach (uint evt in TrackedEvents)
        {
            nint hook = 0;
            OnHookThread(() => hook = User32.SetWinEventHook(
                evt,
                evt,
                0,
                Marshal.GetFunctionPointerForDelegate(_callback),
                processId,
                0,
                User32.WINEVENT_OUTOFCONTEXT | User32.WINEVENT_SKIPOWNPROCESS));
            if (hook != 0)
            {
                hooks.Add(hook);
            }
        }

        if (hooks.Count != 0)
        {
            _hooks[processId] = hooks;
        }
    }

    private void RemoveHooks(uint processId)
    {
        if (!_hooks.Remove(processId, out List<nint>? hooks))
        {
            return;
        }

        foreach (nint hook in hooks)
        {
            nint current = hook;
            OnHookThread(() => User32.UnhookWinEvent(current));
        }
    }

    private void OnWinEvent(nint hook, uint evt, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == 0 || idObject != User32.OBJID_WINDOW)
        {
            return;
        }

        lock (_sync)
        {
            if (!_trackedWindows.TryGetValue(hwnd, out uint processId))
            {
                return;
            }

            if (evt == User32.EVENT_OBJECT_DESTROY)
            {
                _trackedWindows.Remove(hwnd);
                if (processId != 0 && !_trackedWindows.ContainsValue(processId))
                {
                    RemoveHooks(processId);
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
