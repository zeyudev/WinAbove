using System;
using System.Collections.Generic;
using WinAbove.Core.Interop;
using WinAbove.Core.Models;

namespace WinAbove.Core.Services;

/// <summary>
/// 窗口置顶服务：基于 SetWindowPos(HWND_Above) 切换置顶，记录原 Z-Order 并支持还原。
/// 不负责边框绘制（由 BorderOverlayService 承担），只维护并广播置顶状态。
/// </summary>
public sealed class AboveService
{
    private const uint PositionOnlyFlags = (uint)(User32.SWP_NOMOVE | User32.SWP_NOSIZE | User32.SWP_NOACTIVATE);
    private const string PinnedPropertyName = "WinAbove_Pinned";

    private readonly Dictionary<nint, WindowSnapshot> _pinnedWindows = [];

    /// <summary>窗口被置顶后触发（发起调用的线程）。</summary>
    public event Action<nint>? WindowPinned;

    /// <summary>窗口被取消置顶后触发（发起调用的线程）。</summary>
    public event Action<nint>? WindowUnpinned;

    /// <summary>切换指定窗口的置顶状态。</summary>
    /// <returns>切换后该窗口是否处于置顶。</returns>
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

    /// <summary>查询窗口是否处于 Above 层。</summary>
    public bool IsAbove(nint windowHandle)
    {
        if (windowHandle == 0)
        {
            return false;
        }

        nint extendedStyle = User32.GetWindowLong(windowHandle, User32.GWL_EXSTYLE);
        return extendedStyle != 0 && (extendedStyle & User32.WS_EX_Above) != 0;
    }

    /// <summary>窗口是否由本服务标记为置顶（窗口属性，重启后仍可识别）。</summary>
    public bool IsPinned(nint windowHandle)
        => windowHandle != 0 && User32.GetProp(windowHandle, PinnedPropertyName) != 0;

    /// <summary>置顶指定窗口并记录其原 Z-Order。</summary>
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

    /// <summary>取消所有置顶并还原各窗口的原 Z-Order（退出清理用）。</summary>
    public void UnpinAll()
    {
        List<nint> windows = [.. _pinnedWindows.Keys];
        foreach (nint window in windows)
        {
            Unpin(window);
        }
    }

    /// <summary>取消置顶并尝试还原到原 Z-Order 位置。</summary>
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
