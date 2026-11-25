using System;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>全局热键（挂在宿主窗口上，WM_HOTKEY 经 WindowMessageSource 分发）。</summary>
public sealed class HotKeyService
{
    private const int HotKeyId = 1;

    private readonly WindowMessageSource _messageSource;
    private nint _hostWindow;
    private bool _registered;

    /// <summary>热键触发（在宿主窗口消息线程上回调）。</summary>
    public event Action? Activated;

    public HotKeyService(WindowMessageSource messageSource)
    {
        _messageSource = messageSource;
        _messageSource.AddHandler(OnWindowMessage);
    }

    /// <summary>注册（覆盖旧的）全局热键；返回 false 表示被其他程序占用。</summary>
    public bool Register(nint hostWindow, uint modifiers, uint virtualKey)
    {
        Unregister();
        _hostWindow = hostWindow;
        _registered = hostWindow != 0 && User32.RegisterHotKey(hostWindow, HotKeyId, modifiers, virtualKey);
        return _registered;
    }

    public void Unregister()
    {
        if (_registered)
        {
            User32.UnregisterHotKey(_hostWindow, HotKeyId);
            _registered = false;
        }
    }

    private bool OnWindowMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == User32.WM_HOTKEY && wParam == HotKeyId)
        {
            Activated?.Invoke();
            return true;
        }

        return false;
    }
}
