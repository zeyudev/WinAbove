using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 在宿主窗口 HWND 上做一次 GWLP_WNDPROC 子类化，把消息分发给多个处理器
/// （托盘、热键共用同一入口，避免多层子类化互相覆盖）。
/// </summary>
public sealed class WindowMessageSource : IDisposable
{
    public delegate bool MessageHandler(nint hwnd, uint msg, nint wParam, nint lParam);

    private readonly List<MessageHandler> _handlers = [];
    private readonly User32.WndProc _windowProcedure;
    private nint _hostWindow;
    private nint _previousWindowProcedure;
    private bool _disposed;

    public WindowMessageSource()
    {
        _windowProcedure = Dispatch;
    }

    /// <summary>子类化宿主窗口。</summary>
    public void Attach(nint hostWindow)
    {
        if (_disposed || _hostWindow != 0 || hostWindow == 0)
        {
            return;
        }

        _hostWindow = hostWindow;
        _previousWindowProcedure = User32.SetWindowLong(
            hostWindow,
            User32.GWLP_WNDPROC,
            Marshal.GetFunctionPointerForDelegate(_windowProcedure));
    }

    public void AddHandler(MessageHandler handler) => _handlers.Add(handler);

    public void RemoveHandler(MessageHandler handler) => _handlers.Remove(handler);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hostWindow != 0 && _previousWindowProcedure != 0)
        {
            User32.SetWindowLong(_hostWindow, User32.GWLP_WNDPROC, _previousWindowProcedure);
        }
    }

    private nint Dispatch(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        MessageHandler[] handlers = [.. _handlers];
        foreach (MessageHandler handler in handlers)
        {
            if (handler(hwnd, msg, wParam, lParam))
            {
                return 0;
            }
        }

        return User32.CallWindowProc(_previousWindowProcedure, hwnd, msg, wParam, lParam);
    }
}
