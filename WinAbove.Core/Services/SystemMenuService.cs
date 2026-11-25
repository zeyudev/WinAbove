using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 在外部窗口的标题栏右键系统菜单中加入“置顶”项（与 PowerToys AlwaysOnTop 相同机制）：
/// 系统菜单弹出时插入/刷新菜单项，点击后回传目标窗口句柄。
/// </summary>
public sealed class SystemMenuService : IDisposable
{
    private const uint ToggleCommand = 0x0000_EFE0;
    private const nint OwnerTag = 0x0000_0000_414F_5450; // "AOTP"，用于识别本程序插入的菜单项
    private const string MenuText = "置顶";

    private static string DebugLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinAbove",
        "system-menu-debug.log");

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DebugLogPath)!);
            File.AppendAllText(DebugLogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
        }
        catch
        {
        }
    }

    private readonly AboveService _Above;
    private readonly User32.WinEventProc _winEventCallback;
    private readonly User32.LowLevelMouseProc _mouseCallback;
    private readonly List<nint> _hooks = [];

    private nint _lastSystemMenuWindow;
    private nint _systemMenu;
    private nint _mouseHook;
    private int _toggleItemIndex = -1;
    private bool _menuOpen;
    private bool _menuClickHandled;
    private bool _enabled;
    private bool _disposed;

    /// <summary>系统菜单中的“置顶”被点击（参数为对应窗口句柄）。</summary>
    public event Action<nint>? ToggleRequested;

    public SystemMenuService(AboveService Above)
    {
        _Above = Above;
        _winEventCallback = OnWinEvent;
        _mouseCallback = OnLowLevelMouse;
        _Above.WindowPinned += OnAboveChanged;
        _Above.WindowUnpinned += OnAboveChanged;
    }

    /// <summary>启用或禁用系统菜单集成。</summary>
    public void SetEnabled(bool enable)
    {
        if (_disposed || _enabled == enable)
        {
            return;
        }

        _enabled = enable;
        Log($"SetEnabled={enable}");
        if (enable)
        {
            EnsureHooks();
            Log($"hooks={_hooks.Count}");
            UpdateSystemMenuItem(User32.GetForegroundWindow());
        }
        else
        {
            RemoveMenuMouseHook();
            RemoveHooks();
            RemoveSystemMenuItem(_lastSystemMenuWindow);
            RemoveSystemMenuItem(User32.GetForegroundWindow());
            _lastSystemMenuWindow = 0;
            _systemMenu = 0;
            _menuOpen = false;
        }
    }

    /// <summary>刷新指定窗口系统菜单项的勾选状态。</summary>
    public void UpdateMenuItem(nint window) => UpdateSystemMenuItem(window);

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
            User32.EVENT_OBJECT_INVOKED,
        ];

        foreach (uint evt in events)
        {
            nint hook = User32.SetWinEventHook(
                evt,
                evt,
                0,
                Marshal.GetFunctionPointerForDelegate(_winEventCallback),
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
        if (_disposed || !_enabled)
        {
            return;
        }

        try
        {
            switch (evt)
            {
                case User32.EVENT_SYSTEM_MENUPOPUPSTART:
                    Log($"POPUPSTART hwnd=0x{hwnd:X} idObject={idObject} thread={thread}");
                    nint menuOwner = GetMenuOwnerWindow(hwnd, thread);
                    Log($"POPUPSTART menuOwner=0x{menuOwner:X}");
                    nint popupTarget = 0;
                    TryFindTargetWindow(menuOwner, ref popupTarget);
                    TryFindTargetWindow(WindowFilter.GetRootWindow(User32.GetForegroundWindow()), ref popupTarget);
                    if (popupTarget != 0)
                    {
                        _lastSystemMenuWindow = popupTarget;
                        UpdateSystemMenuItem(popupTarget);
                        _systemMenu = User32.GetSystemMenu(popupTarget, false);
                        _toggleItemIndex = FindToggleItemIndex(_systemMenu);
                        _menuClickHandled = false;
                        _menuOpen = true;
                        InstallMenuMouseHook();
                        Log($"MENUOPEN owner=0x{popupTarget:X} menu=0x{_systemMenu:X} index={_toggleItemIndex}");
                    }

                    break;

                case User32.EVENT_SYSTEM_MENUPOPUPEND:
                    Log($"POPUPEND hwnd=0x{hwnd:X} idObject={idObject}");
                    _menuOpen = false;
                    _systemMenu = 0;
                    _toggleItemIndex = -1;
                    RemoveMenuMouseHook();
                    _lastSystemMenuWindow = 0;
                    break;

                case User32.EVENT_OBJECT_INVOKED:
                    Log($"INVOKED hwnd=0x{hwnd:X} idObject={idObject} idChild={idChild} handled={_menuClickHandled}");
                    if (_menuClickHandled)
                    {
                        break;
                    }
                    if (idChild != ToggleCommand)
                    {
                        break;
                    }

                    bool menuObject = idObject is User32.OBJID_SYSMENU or User32.OBJID_MENU or User32.OBJID_CLIENT;
                    nint target = 0;
                    TryFindCommandWindow(_lastSystemMenuWindow, ref target);
                    TryFindCommandWindow(GetMenuOwnerWindow(hwnd, thread), ref target);
                    TryFindCommandWindow(WindowFilter.GetRootWindow(User32.GetForegroundWindow()), ref target);

                    Log($"INVOKED target=0x{target:X} menuObject={menuObject} last=0x{_lastSystemMenuWindow:X}");
                    if (target != 0 && (menuObject || _lastSystemMenuWindow != 0))
                    {
                        ToggleRequested?.Invoke(target);
                    }

                    break;
            }
        }
        catch
        {
            // WinEvent 回调中不允许异常跨越本机边界。
        }
    }

    private void InstallMenuMouseHook()
    {
        if (_mouseHook != 0)
        {
            return;
        }

        _mouseHook = User32.SetWindowsHookEx(
            User32.WH_MOUSE_LL,
            Marshal.GetFunctionPointerForDelegate(_mouseCallback),
            User32.GetModuleHandle(0),
            0);
        Log($"mouseHook=0x{_mouseHook:X}");
    }

    private void RemoveMenuMouseHook()
    {
        if (_mouseHook == 0)
        {
            return;
        }

        User32.UnhookWindowsHookEx(_mouseHook);
        _mouseHook = 0;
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
                Log($"MENUCLICK owner=0x{_lastSystemMenuWindow:X}");
                ToggleRequested?.Invoke(_lastSystemMenuWindow);
            }
        }
        catch
        {
        }

        return User32.CallNextHookEx(0, nCode, wParam, lParam);
    }

    private bool IsCursorOnToggleItem()
    {
        if (_lastSystemMenuWindow == 0 || _systemMenu == 0 || _toggleItemIndex < 0)
        {
            return false;
        }

        if (!User32.GetCursorPos(out POINT cursor)
            || !User32.GetMenuItemRect(_lastSystemMenuWindow, _systemMenu, (uint)_toggleItemIndex, out RECT rect))
        {
            return false;
        }

        return cursor.X >= rect.Left && cursor.X <= rect.Right
            && cursor.Y >= rect.Top && cursor.Y <= rect.Bottom;
    }

    private static int FindToggleItemIndex(nint menu)
    {
        if (menu == 0)
        {
            return -1;
        }

        int count = User32.GetMenuItemCount(menu);
        for (int i = 0; i < count; i++)
        {
            if (User32.GetMenuItemID(menu, i) == ToggleCommand)
            {
                return i;
            }
        }

        return -1;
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

    private void TryFindCommandWindow(nint candidate, ref nint target)
    {
        if (target != 0 || candidate == 0 || !WindowFilter.IsPinnable(candidate))
        {
            return;
        }

        nint menu = User32.GetSystemMenu(candidate, false);
        if (menu != 0 && HasOurCommand(menu))
        {
            target = candidate;
        }
    }

    private void UpdateSystemMenuItem(nint window)
    {
        Log($"Update window=0x{window:X} enabled={_enabled} pinnable={WindowFilter.IsPinnable(window)}");
        if (!_enabled || !WindowFilter.IsPinnable(window))
        {
            return;
        }

        nint menu = User32.GetSystemMenu(window, false);
        Log($"Update menu=0x{menu:X}");
        if (menu == 0)
        {
            return;
        }

        bool exists = User32.GetMenuState(menu, ToggleCommand, User32.MF_BYCOMMAND) != uint.MaxValue;
        if (exists && !HasOurCommand(menu))
        {
            Log("Update skipped: command id owned by another item");
            return; // 命令 ID 被其它菜单项占用，不覆盖。
        }

        bool isPinned = _Above.IsPinned(window) || _Above.IsAbove(window);
        nint textPointer = Marshal.StringToHGlobalUni(MenuText);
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
                cch = (uint)MenuText.Length,
            };

            bool ok = !exists
                ? User32.InsertMenuItemW(menu, User32.SC_CLOSE, false, ref info)
                : User32.SetMenuItemInfoW(menu, ToggleCommand, false, ref info);
            Log($"Update exists={exists} pinned={isPinned} result={ok} error={Marshal.GetLastWin32Error()}");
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
