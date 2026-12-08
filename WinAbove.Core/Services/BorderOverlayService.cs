using System;
using System.Runtime.InteropServices;
using WinAbove.Core.Interop;
using WinAbove.Core.Models;

namespace WinAbove.Core.Services;

/// <summary>
/// 单个被置顶窗口的彩色边框覆盖层：纯 Win32 分层窗口，
/// 用 UpdateLayeredWindow 逐像素 alpha 绘制边框环，点击穿透、不抢焦点、不进 Alt-Tab。
/// 位置/尺寸使用屏幕物理像素。
/// </summary>
public sealed class BorderOverlayService
{
    private const string ClassName = "WinAbove_BorderOverlay";
    private const uint DIB_RGB_COLORS = 0;
    private const byte AC_SRC_OVER = 0;
    private const byte AC_SRC_ALPHA = 1;
    private const uint PositionFlags = (uint)(User32.SWP_NOREDRAW | User32.SWP_NOACTIVATE);
    private const long ContinuousRefreshMs = 50;

    private static readonly User32.WndProc OverlayWindowProcedure = DefWindowProcShim;
    private static readonly nint ModuleHandle = User32.GetModuleHandle(0);

    static BorderOverlayService() => RegisterWindowClass();

    private nint _hwnd;
    private nint _memoryDc;
    private nint _dib;
    private unsafe uint* _bits;
    private int _width;
    private int _height;
    private bool _visible;
    private bool _styleDirty;
    private byte _red = 0x00;
    private byte _green = 0x78;
    private byte _blue = 0xD4;
    private int _thicknessPx = 8;
    private int _alphaPercent = 100;
    private nint _target;
    private long _lastRefreshTick;
    private int _insetLeft;
    private int _insetTop;
    private int _insetRight;
    private int _insetBottom;
    private int _frameWidth;
    private int _frameHeight;
    private int _lastX;
    private int _lastY;
    private int _lastWidth;
    private int _lastHeight;

    /// <summary>绑定目标窗口并显示边框。</summary>
    public void Attach(nint target)
    {
        _target = target;
        EnsureWindow();
        Refresh();
    }

    /// <summary>应用当前设置（颜色 / 粗细 / 不透明度）。</summary>
    public void ApplyStyle(AppSettings settings)
    {
        if (settings.TryGetBorderColor(out byte red, out byte green, out byte blue))
        {
            _red = red;
            _green = green;
            _blue = blue;
        }

        _thicknessPx = Math.Clamp(settings.BorderThicknessPx, 1, 10);
        _alphaPercent = Math.Clamp(settings.BorderOpacityPercent, 0, 100);
        _styleDirty = true;
        Repaint();
    }

    /// <summary>选取阶段的预览样式（与已置顶边框区分：更细、更透明）。</summary>
    public void ApplyPreviewStyle(AppSettings settings)
    {
        if (settings.TryGetBorderColor(out byte red, out byte green, out byte blue))
        {
            _red = red;
            _green = green;
            _blue = blue;
        }

        _thicknessPx = 3;
        _alphaPercent = 70;
        _styleDirty = true;
        Repaint();
    }

    /// <summary>跟随目标窗口位置/大小；目标最小化或已销毁时隐藏。</summary>
    public void Refresh()
    {
        if (_hwnd == 0 || _target == 0)
        {
            return;
        }

        if (User32.IsIconic(_target) || !TryGetFrameBounds(out RECT bounds))
        {
            Hide();
            return;
        }

        int thickness = _thicknessPx;
        // 与 PowerToys 一致：外扩 thickness 后整体内收 1px，让边框贴住窗口、不留缝隙。
        int width = bounds.Width + (thickness * 2) - 2;
        int height = bounds.Height + (thickness * 2) - 2;
        bool surfaceChanged = _dib == 0 || _width != width || _height != height || _styleDirty;
        if (surfaceChanged)
        {
            EnsureSurface(width, height);
            _styleDirty = false;
        }

        POINT destination = new(bounds.Left - thickness + 1, bounds.Top - thickness + 1);
        POINT source = default;
        SIZE size = new(width, height);
        var blend = new BLENDFUNCTION(AC_SRC_OVER, 0, 255, AC_SRC_ALPHA);

        // 只有尺寸或样式变化才重传整张位图；拖动时只移动窗口，避免逐帧全量重绘。
        if (surfaceChanged)
        {
            nint screenDc = User32.GetDC(0);
            User32.UpdateLayeredWindow(_hwnd, screenDc, ref destination, ref size, _memoryDc, ref source, 0, ref blend, User32.ULW_ALPHA);
            User32.ReleaseDC(0, screenDc);
        }

        // 与 PowerToys 一致：把覆盖层放在目标窗口紧后面（边框仍在四周可见），
        // 避免每次移动都修改 Z-Order，减少快速拖动时的拖影和闪烁。
        bool positionChanged = _lastX != destination.X || _lastY != destination.Y || _lastWidth != width || _lastHeight != height;
        if (surfaceChanged || positionChanged || !_visible)
        {
            User32.SetWindowPos(_hwnd, _target, destination.X, destination.Y, width, height, PositionFlags);
            _lastX = destination.X;
            _lastY = destination.Y;
            _lastWidth = width;
            _lastHeight = height;
        }

        if (!_visible)
        {
            User32.ShowWindow(_hwnd, User32.SW_SHOWNOACTIVATE);
            _visible = true;
        }
    }

    /// <summary>
    /// 取目标可见边界。连续刷新（拖动中）时 DWM 的扩展边框可能滞后于窗口真实位置，
    /// 因此改用 GetWindowRect 加缓存的边框内缩量；静止或尺寸变化后重新向 DWM 取值。
    /// </summary>
    private bool TryGetFrameBounds(out RECT bounds)
    {
        bounds = default;
        if (!User32.GetWindowRect(_target, out RECT window))
        {
            return false;
        }

        long now = Environment.TickCount64;
        bool continuous = now - _lastRefreshTick < ContinuousRefreshMs;
        _lastRefreshTick = now;
        if (continuous && _frameWidth == window.Width && _frameHeight == window.Height)
        {
            bounds = new RECT { Left = window.Left + _insetLeft, Top = window.Top + _insetTop, Right = window.Right - _insetRight, Bottom = window.Bottom - _insetBottom };
            return bounds.Right > bounds.Left && bounds.Bottom > bounds.Top;
        }

        _insetLeft = _insetTop = _insetRight = _insetBottom = 0;
        if (DwmApi.DwmGetWindowAttribute(_target, DwmApi.DWMWA_EXTENDED_FRAME_BOUNDS, out bounds, (uint)Marshal.SizeOf<RECT>()) == 0
            && bounds.Right > bounds.Left && bounds.Bottom > bounds.Top)
        {
            _insetLeft = bounds.Left - window.Left;
            _insetTop = bounds.Top - window.Top;
            _insetRight = window.Right - bounds.Right;
            _insetBottom = window.Bottom - bounds.Bottom;
        }
        else
        {
            bounds = window;
        }

        _frameWidth = window.Width;
        _frameHeight = window.Height;
        return true;
    }

    public void Hide()
    {
        if (_hwnd != 0)
        {
            User32.ShowWindow(_hwnd, User32.SW_HIDE);
        }

        _visible = false;
    }

    /// <summary>销毁覆盖层窗口与 GDI 资源。</summary>
    public void Close()
    {
        ReleaseSurface();
        if (_hwnd != 0)
        {
            User32.DestroyWindow(_hwnd);
            _hwnd = 0;
        }

        _target = 0;
        _visible = false;
        _styleDirty = false;
        _lastX = _lastY = _lastWidth = _lastHeight = 0;
    }

    private static bool RegisterWindowClass()
    {
        nint className = Marshal.StringToHGlobalUni(ClassName);
        try
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(OverlayWindowProcedure),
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

        uint exStyle = (uint)(User32.WS_EX_LAYERED | User32.WS_EX_Above | User32.WS_EX_TOOLWINDOW | User32.WS_EX_NOACTIVATE);
        _hwnd = User32.CreateWindowEx(
            exStyle,
            ClassName,
            string.Empty,
            User32.WS_POPUP | User32.WS_DISABLED,
            0,
            0,
            0,
            0,
            0,
            0,
            ModuleHandle,
            0);
    }

    private unsafe void EnsureSurface(int width, int height)
    {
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
        bitmapInfo.bmiHeader.biCompression = 0; // BI_RGB

        _memoryDc = Gdi32.CreateCompatibleDC(0);
        void* bits;
        _dib = Gdi32.CreateDIBSection(_memoryDc, ref bitmapInfo, DIB_RGB_COLORS, &bits, 0, 0);
        _bits = (uint*)bits;

        Gdi32.SelectObject(_memoryDc, _dib);
        Repaint();
    }

    /// <summary>逐像素写入边框环（预乘 alpha）。</summary>
    private void Repaint()
    {
        if (_dib == 0 || _width <= 0 || _height <= 0)
        {
            return;
        }

        byte alpha = (byte)Math.Clamp(_alphaPercent * 255 / 100, 0, 255);
        uint borderPixel = (uint)((alpha << 24)
            | ((_red * alpha / 255) << 16)
            | ((_green * alpha / 255) << 8)
            | (_blue * alpha / 255));
        int thickness = _thicknessPx;
        int width = _width;
        int height = _height;

        unsafe
        {
            uint* bits = _bits;
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                int ringY = Math.Min(y, height - 1 - y);
                for (int x = 0; x < width; x++)
                {
                    int ring = Math.Min(ringY, Math.Min(x, width - 1 - x));
                    bits[rowOffset + x] = ring < thickness ? borderPixel : 0;
                }
            }
        }
    }

    private void ReleaseSurface()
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

        unsafe
        {
            _bits = null;
        }
    }
}
