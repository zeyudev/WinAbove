using System;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public sealed class TrayIconService : IDisposable
{
    private const uint TrayCallbackMessage = 0x0400 + 1; // WM_USER + 1
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONUP = 0x0205;
    private const int MenuItemOpenSettings = 1;
    private const int MenuItemToggleAbove = 2;
    private const int MenuItemUnpinAll = 3;
    private const int MenuItemExit = 4;

    private readonly WindowMessageSource _messageSource;
    private nint _hostWindow;
    private nint _icon;
    private bool _disposed;

    public event EventHandler? Clicked;

    public event EventHandler? OpenSettingsRequested;

    public event EventHandler? PickWindowRequested;

    public event EventHandler? UnpinAllRequested;

    public event EventHandler? ExitRequested;

    public TrayIconService(WindowMessageSource messageSource)
    {
        _messageSource = messageSource;
        _messageSource.AddHandler(OnWindowMessage);
    }

    public bool Attach(nint hostWindow, string tooltip, string iconPath)
    {
        if (_disposed || hostWindow == 0)
        {
            return false;
        }

        _hostWindow = hostWindow;
        _icon = TrayIconFactory.CreateIcon(iconPath);
        if (_icon == 0)
        {
            return false;
        }

        Shell32.NOTIFYICONDATA iconData = CreateIconData(tooltip);
        iconData.uFlags = Shell32.NIF_MESSAGE | Shell32.NIF_ICON | Shell32.NIF_TIP | Shell32.NIF_SHOWTIP;
        iconData.uCallbackMessage = TrayCallbackMessage;
        iconData.hIcon = _icon;

        return Shell32.Shell_NotifyIcon(Shell32.NIM_ADD, ref iconData);
    }

    public void ShowBalloon(string title, string text)
    {
        if (_disposed || _hostWindow == 0)
        {
            return;
        }

        Shell32.NOTIFYICONDATA iconData = CreateIconData(string.Empty);
        iconData.uFlags = Shell32.NIF_INFO;
        iconData.SetInfo(title, text);
        iconData.dwInfoFlags = 0x00000003; // NIIF_WARNING
        Shell32.Shell_NotifyIcon(Shell32.NIM_MODIFY, ref iconData);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hostWindow != 0)
        {
            Shell32.NOTIFYICONDATA iconData = CreateIconData(string.Empty);
            Shell32.Shell_NotifyIcon(Shell32.NIM_DELETE, ref iconData);
        }

        if (_icon != 0)
        {
            User32.DestroyIcon(_icon);
            _icon = 0;
        }

        _messageSource.RemoveHandler(OnWindowMessage);
    }

    private Shell32.NOTIFYICONDATA CreateIconData(string tooltip)
    {
        Shell32.NOTIFYICONDATA iconData = new()
        {
            cbSize = (uint)Marshal.SizeOf<Shell32.NOTIFYICONDATA>(),
            hWnd = _hostWindow,
            uID = Shell32.IconId,
        };
        iconData.SetTip(tooltip);
        return iconData;
    }

    private void ShowContextMenu()
    {
        User32.GetCursorPos(out POINT cursor);
        nint menu = User32.CreatePopupMenu();
        LocalizationService loc = LocalizationService.Current;
        User32.AppendMenu(menu, User32.MF_STRING, MenuItemToggleAbove, loc.GetString("TrayPinWindow"));
        User32.AppendMenu(menu, User32.MF_STRING, MenuItemUnpinAll, loc.GetString("TrayUnpinAll"));
        User32.AppendMenu(menu, User32.MF_SEPARATOR, 0, string.Empty);
        User32.AppendMenu(menu, User32.MF_STRING, MenuItemOpenSettings, loc.GetString("TraySettings"));
        User32.AppendMenu(menu, User32.MF_SEPARATOR, 0, string.Empty);
        User32.AppendMenu(menu, User32.MF_STRING, MenuItemExit, loc.GetString("TrayExit"));

        User32.SetForegroundWindow(_hostWindow);
        int command = User32.TrackPopupMenu(
            menu,
            User32.TPM_LEFTALIGN | User32.TPM_RIGHTBUTTON | User32.TPM_NONOTIFY | User32.TPM_RETURNCMD,
            cursor.X,
            cursor.Y,
            0,
            _hostWindow,
            0);
        User32.DestroyMenu(menu);

        switch (command)
        {
            case MenuItemOpenSettings:
                OpenSettingsRequested?.Invoke(this, EventArgs.Empty);
                break;
            case MenuItemToggleAbove:
                PickWindowRequested?.Invoke(this, EventArgs.Empty);
                break;
            case MenuItemUnpinAll:
                UnpinAllRequested?.Invoke(this, EventArgs.Empty);
                break;
            case MenuItemExit:
                ExitRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    private bool OnWindowMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg != TrayCallbackMessage)
        {
            return false;
        }

        switch ((int)lParam)
        {
            case WM_LBUTTONUP:
                Clicked?.Invoke(this, EventArgs.Empty);
                return true;
            case WM_RBUTTONUP:
                ShowContextMenu();
                return true;
            default:
                return false;
        }
    }
}
