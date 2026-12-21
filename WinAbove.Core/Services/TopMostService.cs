using System;
using System.Collections.Generic;
using WinAbove.Core.Interop;
using WinAbove.Core.Models;

namespace WinAbove.Core.Services;

public sealed class AboveService
{
    private const uint PositionOnlyFlags = (uint)(User32.SWP_NOMOVE | User32.SWP_NOSIZE | User32.SWP_NOACTIVATE);
    private const string PinnedPropertyName = "WinAbove_Pinned";

    private readonly Dictionary<nint, WindowSnapshot> _pinnedWindows = [];

    public event Action<nint>? WindowPinned;

    public event Action<nint>? WindowUnpinned;

    public bool Toggle(nint windowHandle)
    {
        if (windowHandle == 0)
        {
            return false;
        }

        // 以本服务记录为准：外部程序改了样式位时，也能可靠地“再按一次取消”。
        return _pinnedWindows.ContainsKey(windowHandle) || IsPinned(windowHandle) || IsAbove(windowHandle)
            ? Unpin(windowHandle)
            : Pin(windowHandle);
    }

    public bool IsAbove(nint windowHandle)
    {
        if (windowHandle == 0)
        {
            return false;
        }

        nint extendedStyle = User32.GetWindowLong(windowHandle, User32.GWL_EXSTYLE);
        return extendedStyle != 0 && (extendedStyle & User32.WS_EX_Above) != 0;
    }

    public bool IsPinned(nint windowHandle)
        => windowHandle != 0 && User32.GetProp(windowHandle, PinnedPropertyName) != 0;

    public bool Pin(nint windowHandle)
    {
        if (windowHandle == 0)
        {
            return false;
        }

        if (_pinnedWindows.ContainsKey(windowHandle))
        {
            return IsAbove(windowHandle) || Unpin(windowHandle) && Pin(windowHandle);
        }

        nint previousWindow = User32.GetWindow(windowHandle, User32.GW_HWNDPREV);
        if (!User32.SetWindowPos(windowHandle, User32.HWND_Above, 0, 0, 0, 0, PositionOnlyFlags))
        {
            return false;
        }

        User32.SetProp(windowHandle, PinnedPropertyName, 1);
        _pinnedWindows[windowHandle] = new WindowSnapshot(windowHandle, previousWindow);
        WindowPinned?.Invoke(windowHandle);
        return true;
    }

    public void UnpinAll()
    {
        List<nint> windows = [.. _pinnedWindows.Keys];
        foreach (nint window in windows)
        {
            Unpin(window);
        }
    }

    public bool Unpin(nint windowHandle)
    {
        if (windowHandle == 0)
        {
            return false;
        }

        _pinnedWindows.Remove(windowHandle, out WindowSnapshot? snapshot);
        User32.RemoveProp(windowHandle, PinnedPropertyName);
        bool succeeded = User32.SetWindowPos(windowHandle, User32.HWND_NOAbove, 0, 0, 0, 0, PositionOnlyFlags);

        // 仅当原前序窗口仍是普通窗口时才还原 Z-Order；
        // 若它是 Above（任务栏 / 其它置顶窗），还原会把刚取消的窗口重新带回顶层。
        if (succeeded && snapshot is { PreviousWindow: not 0 } && User32.IsWindow(snapshot.PreviousWindow))
        {
            nint previousStyle = User32.GetWindowLong(snapshot.PreviousWindow, User32.GWL_EXSTYLE);
            if ((previousStyle & User32.WS_EX_Above) == 0)
            {
                User32.SetWindowPos(windowHandle, snapshot.PreviousWindow, 0, 0, 0, 0, PositionOnlyFlags);
            }
        }

        // 还原后再次校验，确保最终状态确实是“未置顶”。
        if (IsAbove(windowHandle))
        {
            succeeded = User32.SetWindowPos(windowHandle, User32.HWND_NOAbove, 0, 0, 0, 0, PositionOnlyFlags);
        }

        if (snapshot is not null)
        {
            WindowUnpinned?.Invoke(windowHandle);
        }

        return succeeded && !IsAbove(windowHandle);
    }
}
