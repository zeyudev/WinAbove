using System;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 拾取窗口时跟随光标显示的操作提示条。
/// 分层窗口：鼠标穿透、不抢焦点、始终置顶，不干扰拾取的命中测试。
/// </summary>
public sealed class PickerHintWindow : IDisposable
{
    private const string ClassName = "WinAbove_PickerHint";
    private const uint DIB_RGB_COLORS = 0;
    private const byte AC_SRC_OVER = 0;
    private const byte AC_SRC_ALPHA = 1;
    private const int DT_CALCRECT = 0x00000400;
    private const int DT_SINGLELINE = 0x00000020;
    private const int DT_CENTER = 0x00000001;
    private const int DT_VCENTER = 0x00000004;
    private const int TRANSPARENT = 1;
    private const int OffsetX = 18;
    private const int OffsetY = 22;
    private const int PadX = 14;
    private const int PadY = 8;
    private const int Radius = 8;
    private const uint BackgroundColor = 0xF2_242424; // BGRA，约 95% 不透明的深灰
    private const uint TextColor = 0x00FFFFFF;        // 白色，DrawText 忽略 alpha 通道

    private static readonly User32.WndProc WindowProcedure = DefWindowProcShim;
    private static readonly nint ModuleHandle = User32.GetModuleHandle(0);

    static PickerHintWindow() => RegisterWindowClass();

    private nint _hwnd;
    private nint _memoryDc;
    private nint _dib;
    private unsafe uint* _bits;
    private int _width;
    private int _height;
    private bool _visible;

    public void Show(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        EnsureWindow();
        EnsureSurface(text);
        Paint(text);

        var blend = new BLENDFUNCTION(AC_SRC_OVER, 0, 255, AC_SRC_ALPHA);
        nint screenDc = User32.GetDC(0);
        try
        {
            POINT point = default;
            SIZE size = new(_width, _height);
            User32.UpdateLayeredWindow(_hwnd, screenDc, ref point, ref size, _memoryDc, ref point, 0, ref blend, User32.ULW_ALPHA);
        }
        finally
        {
            User32.ReleaseDC(0, screenDc);
        }

        if (!_visible)
        {
            User32.ShowWindow(_hwnd, User32.SW_SHOWNOACTIVATE);
            _visible = true;
        }
    }

    public void Move(int cursorX, int cursorY)
    {
        if (_hwnd == 0)
        {
            return;
        }

        int x = cursorX + OffsetX;
        int y = cursorY + OffsetY;
        int screenWidth = User32.GetSystemMetrics(User32.SM_CXSCREEN);
        int screenHeight = User32.GetSystemMetrics(User32.SM_CYSCREEN);
        if (x + _width > screenWidth)
        {
            x = cursorX - OffsetX - _width;
        }

        if (y + _height > screenHeight)
        {
            y = cursorY - OffsetY - _height;
        }

        User32.SetWindowPos(_hwnd, 0, x, y, 0, 0, User32.SWP_NOSIZE | User32.SWP_NOZORDER | User32.SWP_NOACTIVATE);
    }

    public void Hide()
    {
        if (_hwnd != 0 && _visible)
        {
            User32.ShowWindow(_hwnd, User32.SW_HIDE);
            _visible = false;
        }
    }

    public void Dispose()
    {
        ReleaseSurface();
        if (_hwnd != 0)
        {
            User32.DestroyWindow(_hwnd);
            _hwnd = 0;
        }

        _visible = false;
    }

    private static bool RegisterWindowClass()
    {
        nint className = Marshal.StringToHGlobalUni(ClassName);
        try
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WindowProcedure),
                hInstance = ModuleHandle,
                lpszClassName = className,
            };
            return User32.RegisterClassEx(ref windowClass) != 0;
        }
        finally
        {
            Marshal.FreeHGlobal(className);
        }
    }

    private static nint DefWindowProcShim(nint hwnd, uint msg, nint wParam, nint lParam)
        => User32.DefWindowProc(hwnd, msg, wParam, lParam);

    private void EnsureWindow()
    {
        if (_hwnd != 0)
        {
            return;
        }

        uint exStyle = (uint)(User32.WS_EX_LAYERED | User32.WS_EX_Above | User32.WS_EX_TOOLWINDOW
            | User32.WS_EX_NOACTIVATE | User32.WS_EX_TRANSPARENT);
        _hwnd = User32.CreateWindowEx(
            exStyle,
            ClassName,
            string.Empty,
            User32.WS_POPUP | User32.WS_DISABLED,
            0, 0, 0, 0, 0, 0, ModuleHandle, 0);
    }

    private unsafe void EnsureSurface(string text)
    {
        nint measureDc = User32.GetDC(0);
        RECT measure = new() { Right = 0, Bottom = 0 };
        Gdi32.DrawText(measureDc, text, text.Length, ref measure, DT_CALCRECT | DT_SINGLELINE);
        User32.ReleaseDC(0, measureDc);

        int width = measure.Right + PadX * 2;
        int height = measure.Bottom + PadY * 2;
        if (_dib != 0 && _width == width && _height == height)
        {
            return;
        }

        ReleaseSurface();
        _width = width;
        _height = height;

        var bitmapInfo = new Gdi32.BITMAPINFO();
        bitmapInfo.bmiHeader.biSize = (uint)Marshal.SizeOf<Gdi32.BITMAPINFOHEADER>();
        bitmapInfo.bmiHeader.biWidth = width;
        bitmapInfo.bmiHeader.biHeight = -height; // top-down
        bitmapInfo.bmiHeader.biPlanes = 1;
        bitmapInfo.bmiHeader.biBitCount = 32;
        bitmapInfo.bmiHeader.biCompression = 0;

        _memoryDc = Gdi32.CreateCompatibleDC(0);
        void* bits;
        _dib = Gdi32.CreateDIBSection(_memoryDc, ref bitmapInfo, DIB_RGB_COLORS, &bits, 0, 0);
        _bits = (uint*)bits;
        Gdi32.SelectObject(_memoryDc, _dib);
    }

    private unsafe void Paint(string text)
    {
        uint* bits = _bits;
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                bool corner = (x < Radius && y < Radius && (x - Radius) * (x - Radius) + (y - Radius) * (y - Radius) > Radius * Radius)
                    || (x >= _width - Radius && y < Radius && (x - (_width - Radius - 1)) * (x - (_width - Radius - 1)) + (y - Radius) * (y - Radius) > Radius * Radius)
                    || (x < Radius && y >= _height - Radius && (x - Radius) * (x - Radius) + (y - (_height - Radius - 1)) * (y - (_height - Radius - 1)) > Radius * Radius)
                    || (x >= _width - Radius && y >= _height - Radius && (x - (_width - Radius - 1)) * (x - (_width - Radius - 1)) + (y - (_height - Radius - 1)) * (y - (_height - Radius - 1)) > Radius * Radius);
                bits[y * _width + x] = corner ? 0 : BackgroundColor;
            }
        }

        Gdi32.SetTextColor(_memoryDc, TextColor);
        Gdi32.SetBkMode(_memoryDc, TRANSPARENT);
        RECT textRect = new() { Left = PadX, Top = PadY, Right = _width - PadX, Bottom = _height - PadY };
        Gdi32.DrawText(_memoryDc, text, text.Length, ref textRect, DT_SINGLELINE | DT_CENTER | DT_VCENTER);
    }

    private unsafe void ReleaseSurface()
    {
        if (_dib != 0)
        {
            Gdi32.DeleteObject(_dib);
            _dib = 0;
        }

        if (_memoryDc != 0)
        {
            Gdi32.DeleteDC(_memoryDc);
            _memoryDc = 0;
        }

        _bits = null;
    }
}
