using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 录制快捷键：用低级键盘钩子捕获组合键，避免 Win 键弹出开始菜单或焦点丢失导致录制失败。
/// </summary>
public sealed class KeyboardCaptureService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const uint VK_ESCAPE = 0x1B;
    private const uint VK_SHIFT = 0x10;
    private const uint VK_CONTROL = 0x11;
    private const uint VK_MENU = 0x12;
    private const uint VK_LSHIFT = 0xA0;
    private const uint VK_RSHIFT = 0xA1;
    private const uint VK_LCONTROL = 0xA2;
    private const uint VK_RCONTROL = 0xA3;
    private const uint VK_LMENU = 0xA4;
    private const uint VK_RMENU = 0xA5;
    private const uint VK_LWIN = 0x5B;
    private const uint VK_RWIN = 0x5C;

#pragma warning disable SYSLIB1054 // 钩子回调需要委托封送
    private delegate nint LowLevelKeyboardProc(int nCode, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint GetModuleHandle(nint lpModuleName);
#pragma warning restore SYSLIB1054

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookStruct
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public nint dwExtraInfo;
    }

    private static readonly LowLevelKeyboardProc HookCallback = OnLowLevelKeyboard;
    private static KeyboardCaptureService? _active;

    private nint _hook;
    private bool _disposed;
    private bool _ctrl;
    private bool _alt;
    private bool _shift;
    private bool _win;
    private readonly HashSet<uint> _downKeys = [];

    public event Action<uint, uint>? Captured;
    public event Action? Cancelled;
    public event Action<string>? StatusChanged;

    public bool IsCapturing => _hook != 0;

    /// <summary>开始录制；录制期间会吞掉按键，避免触发开始菜单或其它程序。</summary>
    public void Start()
    {
        if (_disposed || _hook != 0)
        {
            return;
        }

        _ctrl = _alt = _shift = _win = false;
        _downKeys.Clear();
        _active = this;
        nint module = GetModuleHandle(0);
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, HookCallback, module, 0);
        if (_hook == 0)
        {
            nint fallback = Marshal.GetHINSTANCE(typeof(KeyboardCaptureService).Module);
            if (fallback != 0 && fallback != module)
            {
                _hook = SetWindowsHookEx(WH_KEYBOARD_LL, HookCallback, fallback, 0);
            }
        }

        if (_hook == 0)
        {
            _active = null;
            StatusChanged?.Invoke("录制快捷键失败，请重试");
        }
    }

    /// <summary>取消录制。</summary>
    public void Cancel() => Finish(Cancelled);

    private static nint OnLowLevelKeyboard(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && _active is { } service)
        {
            int message = (int)wParam;
            if (message is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                KeyboardHookStruct data = Marshal.PtrToStructure<KeyboardHookStruct>(lParam);
                uint vk = data.vkCode;
                if (!service._downKeys.Add(vk))
                {
                    return 1; // 长按产生的重复事件，不重复录制
                }

                if (vk == VK_ESCAPE)
                {
                    service.Finish(service.Cancelled);
                    return 1;
                }

                if (service.TrackModifier(vk, down: true))
                {
                    return 1;
                }

                uint modifiers = service.GetModifiers();
                if (modifiers == 0)
                {
                    service.StatusChanged?.Invoke("快捷键应以 Win / Ctrl / Alt / Shift 开头");
                }
                else
                {
                    service.Captured?.Invoke(modifiers | (uint)User32.MOD_NOREPEAT, vk);
                }

                return 1;
            }

            if (message is WM_KEYUP or WM_SYSKEYUP)
            {
                KeyboardHookStruct data = Marshal.PtrToStructure<KeyboardHookStruct>(lParam);
                service._downKeys.Remove(data.vkCode);
                service.TrackModifier(data.vkCode, down: false);
                return 1;
            }
        }

        return CallNextHookEx(_active?._hook ?? 0, nCode, wParam, lParam);
    }

    private bool TrackModifier(uint vk, bool down)
    {
        switch (vk)
        {
            case VK_LCONTROL:
            case VK_RCONTROL:
            case VK_CONTROL:
                _ctrl = down;
                return true;
            case VK_LMENU:
            case VK_RMENU:
            case VK_MENU:
                _alt = down;
                return true;
            case VK_LSHIFT:
            case VK_RSHIFT:
            case VK_SHIFT:
                _shift = down;
                return true;
            case VK_LWIN:
            case VK_RWIN:
                _win = down;
                return true;
            default:
                return false;
        }
    }

    private uint GetModifiers()
    {
        uint modifiers = 0;
        if (_ctrl)
        {
            modifiers |= (uint)User32.MOD_CONTROL;
        }

        if (_alt)
        {
            modifiers |= (uint)User32.MOD_ALT;
        }

        if (_shift)
        {
            modifiers |= (uint)User32.MOD_SHIFT;
        }

        if (_win)
        {
            modifiers |= (uint)User32.MOD_WIN;
        }

        return modifiers;
    }

    private void Finish(Action? callback)
    {
        if (_hook != 0)
        {
            UnhookWindowsHookEx(_hook);
            _hook = 0;
        }

        _ctrl = _alt = _shift = _win = false;
        _downKeys.Clear();
        if (ReferenceEquals(_active, this))
        {
            _active = null;
        }

        callback?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Finish(null);
    }
}
