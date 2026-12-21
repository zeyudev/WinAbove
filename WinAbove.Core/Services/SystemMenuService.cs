using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public sealed class SystemMenuService : IDisposable
{
    private const uint ToggleCommand = 0x0000_EFE0;
    private const nint OwnerTag = 0x0000_0000_414F_5450; // "AOTP"，用于识别本程序插入的菜单项

    private readonly AboveService _Above;
    private readonly Action<Action> _post;
    private readonly User32.WinEventProc _winEventCallback;
    private readonly User32.LowLevelMouseProc _mouseCallback;
    private readonly List<nint> _hooks = [];

    private nint _lastSystemMenuWindow;
    private nint _mouseHook;
    private bool _menuOpen;
    private bool _menuClickHandled;
    private bool _enabled;
    private bool _disposed;

    public event Action<nint>? ToggleRequested;

    public SystemMenuService(AboveService Above, Action<Action> post)
    {
        _Above = Above;
        _post = post;
        _winEventCallback = OnWinEvent;
        _mouseCallback = OnLowLevelMouse;
        _Above.WindowPinned += OnAboveChanged;
        _Above.WindowUnpinned += OnAboveChanged;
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

    public void SetEnabled(bool enable)
    {
        if (_disposed || _enabled == enable)
        {
            return;
        }

        _enabled = enable;
        if (enable)
        {
            EnsureHooks();
            UpdateSystemMenuItem(User32.GetForegroundWindow());
        }
        else
        {
            RemoveMenuMouseHook();
            RemoveHooks();
            RemoveSystemMenuItem(_lastSystemMenuWindow);
            RemoveSystemMenuItem(User32.GetForegroundWindow());
            _lastSystemMenuWindow = 0;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        SetEnabled(false);
        _disposed = true;
        _Above.WindowPinned -= OnAboveChanged;
        _Above.WindowUnpinned -= OnAboveChanged;
    }

    private void OnAboveChanged(nint window) => UpdateSystemMenuItem(window);

    private void EnsureHooks()
    {
        if (_hooks.Count != 0)
        {
            return;
        }

        uint[] events =
        [
            User32.EVENT_SYSTEM_MENUPOPUPSTART,
            User32.EVENT_SYSTEM_MENUPOPUPEND,
        ];

        foreach (uint evt in events)
        {
            nint hook = 0;
            OnHookThread(() => hook = User32.SetWinEventHook(
                evt,
                evt,
                0,
                Marshal.GetFunctionPointerForDelegate(_winEventCallback),
                0,
                0,
                User32.WINEVENT_OUTOFCONTEXT | User32.WINEVENT_SKIPOWNPROCESS));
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
            nint current = hook;
            OnHookThread(() => User32.UnhookWinEvent(current));
        }

        _hooks.Clear();
    }

    /// <summary>
    /// 菜单显示期间才挂低级鼠标钩子：点击判定依赖菜单项矩形，
    /// 系统菜单关闭后立即摘除，稳态下不拖慢系统输入。
    /// </summary>
    private void InstallMenuMouseHook()
    {
        if (_mouseHook != 0)
        {
            return;
        }

        nint hook = 0;
        OnHookThread(() => hook = User32.SetWindowsHookEx(
            User32.WH_MOUSE_LL,
            Marshal.GetFunctionPointerForDelegate(_mouseCallback),
            User32.GetModuleHandle(0),
            0));
        _mouseHook = hook;
    }

    private void RemoveMenuMouseHook()
    {
        if (_mouseHook != 0)
        {
            nint hook = _mouseHook;
            _mouseHook = 0;
            OnHookThread(() => User32.UnhookWindowsHookEx(hook));
        }

        _menuOpen = false;
        _menuClickHandled = false;
    }

    private void OnWinEvent(nint hook, uint evt, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (_disposed || !_enabled)
        {
            return;
        }

        try
        {
            switch (evt)
            {
                case User32.EVENT_SYSTEM_MENUPOPUPSTART:
                    nint menuOwner = GetMenuOwnerWindow(hwnd, thread);
                    nint popupTarget = 0;
                    TryFindTargetWindow(menuOwner, ref popupTarget);
                    TryFindTargetWindow(WindowFilter.GetRootWindow(User32.GetForegroundWindow()), ref popupTarget);
                    if (popupTarget != 0)
                    {
                        _lastSystemMenuWindow = popupTarget;
                        _menuClickHandled = false;
                        _menuOpen = true;
                        InstallMenuMouseHook();
                        _post(() => UpdateSystemMenuItem(popupTarget));
                    }

                    break;

                case User32.EVENT_SYSTEM_MENUPOPUPEND:
                    RemoveMenuMouseHook();
                    break;
            }
        }
        catch
        {
            // WinEvent 回调中不允许异常跨越本机边界。
        }
    }

    private static nint GetMenuOwnerWindow(nint hwnd, uint thread)
    {
        GUITHREADINFO info = new()
        {
            cbSize = (uint)Marshal.SizeOf<GUITHREADINFO>(),
        };

        if (thread != 0 && User32.GetGUIThreadInfo(thread, ref info) && info.hwndMenuOwner != 0)
        {
            return WindowFilter.GetRootWindow(info.hwndMenuOwner);
        }

        nint owner = User32.GetWindow(hwnd, User32.GW_OWNER);
        return owner == 0 ? 0 : WindowFilter.GetRootWindow(owner);
    }

    private static void TryFindTargetWindow(nint candidate, ref nint target)
    {
        if (target == 0 && candidate != 0 && WindowFilter.IsPinnable(candidate))
        {
            target = candidate;
        }
    }

    private nint OnLowLevelMouse(int nCode, nint wParam, nint lParam)
    {
        try
        {
            if (nCode >= User32.HC_ACTION
                && (int)wParam == User32.WM_LBUTTONUP
                && _menuOpen
                && !_menuClickHandled
                && IsCursorOnToggleItem())
            {
                _menuClickHandled = true;
                nint target = _lastSystemMenuWindow;
                _post(() => ToggleRequested?.Invoke(target));
            }
        }
        catch
        {
            // 钩子过程里不能抛异常。
        }

        return User32.CallNextHookEx(0, nCode, wParam, lParam);
    }

    private bool IsCursorOnToggleItem()
    {
        nint window = _lastSystemMenuWindow;
        if (window == 0 || !User32.GetCursorPos(out POINT cursor))
        {
            return false;
        }

        nint menu = User32.GetSystemMenu(window, false);
        if (menu == 0)
        {
            return false;
        }

        int count = User32.GetMenuItemCount(menu);
        for (int index = 0; index < count; index++)
        {
            if (User32.GetMenuItemID(menu, index) != ToggleCommand)
            {
                continue;
            }

            return User32.GetMenuItemRect(window, menu, (uint)index, out RECT rect)
                && cursor.X >= rect.Left && cursor.X <= rect.Right
                && cursor.Y >= rect.Top && cursor.Y <= rect.Bottom;
        }

        return false;
    }

    private void UpdateSystemMenuItem(nint window)
    {
        if (!_enabled || !WindowFilter.IsPinnable(window))
        {
            return;
        }

        nint menu = User32.GetSystemMenu(window, false);
        if (menu == 0)
        {
            return;
        }

        bool exists = User32.GetMenuState(menu, ToggleCommand, User32.MF_BYCOMMAND) != uint.MaxValue;
        if (exists && !HasOurCommand(menu))
        {
            return; // 命令 ID 被其它菜单项占用，不覆盖。
        }

        bool isPinned = _Above.IsPinned(window) || _Above.IsAbove(window);
        string menuText = LocalizationService.Current.GetString("SystemMenuToggle");
        nint textPointer = Marshal.StringToHGlobalUni(menuText);
        try
        {
            MENUITEMINFOW info = new()
            {
                cbSize = (uint)Marshal.SizeOf<MENUITEMINFOW>(),
                fMask = exists
                    ? User32.MIIM_STATE | User32.MIIM_STRING
                    : User32.MIIM_ID | User32.MIIM_STATE | User32.MIIM_STRING | User32.MIIM_DATA,
                fState = isPinned ? User32.MFS_CHECKED : User32.MFS_UNCHECKED,
                wID = ToggleCommand,
                dwItemData = OwnerTag,
                dwTypeData = textPointer,
                cch = (uint)menuText.Length,
            };

            _ = !exists
                ? User32.InsertMenuItemW(menu, User32.SC_CLOSE, false, ref info)
                : User32.SetMenuItemInfoW(menu, ToggleCommand, false, ref info);
        }
        finally
        {
            Marshal.FreeHGlobal(textPointer);
        }
    }

    private void RemoveSystemMenuItem(nint window)
    {
        if (window == 0 || !WindowFilter.IsPinnable(window))
        {
            return;
        }

        nint menu = User32.GetSystemMenu(window, false);
        if (menu == 0 || !HasOurCommand(menu))
        {
            return;
        }

        User32.RemoveMenu(menu, ToggleCommand, User32.MF_BYCOMMAND);
    }

    private static bool HasOurCommand(nint menu)
    {
        MENUITEMINFOW info = new()
        {
            cbSize = (uint)Marshal.SizeOf<MENUITEMINFOW>(),
            fMask = User32.MIIM_DATA,
        };

        return User32.GetMenuItemInfoW(menu, ToggleCommand, false, ref info)
            && info.dwItemData == OwnerTag;
    }
}