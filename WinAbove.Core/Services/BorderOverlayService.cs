using System;
using System.IO;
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

    private static readonly User32.WndProc OverlayWindowProcedure = DefWindowProcShim;
    private static readonly nint ModuleHandle = User32.GetModuleHandle(0);
    private static readonly bool ClassRegistered = RegisterWindowClass();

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
    private bool _logged;

    private static string DebugLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinAbove",
        "border-debug.log");

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DebugLogPath)!);
            File.AppendAllText(DebugLogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
        }
        catch
        {
            // 诊断日志失败不影响功能。
        }
    }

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
            Log("Refresh skipped: hwnd or target is zero");
            return;
        }

        if (User32.IsIconic(_target) || !WindowInfo.TryGetBounds(_target, out RECT bounds))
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
        bool updated = true;
        int updateError = 0;

        // 只有尺寸或样式变化才重传整张位图；拖动时只移动窗口，避免逐帧全量重绘。
        if (surfaceChanged)
        {
            nint screenDc = User32.GetDC(0);
            updated = User32.UpdateLayeredWindow(_hwnd, screenDc, ref destination, ref size, _memoryDc, ref source, 0, ref blend, User32.ULW_ALPHA);
            updateError = Marshal.GetLastWin32Error();
            User32.ReleaseDC(0, screenDc);
        }

        // 与 PowerToys 一致：把覆盖层放在目标窗口紧后面（边框仍在四周可见），
        // 避免每次移动都修改 Z-Order，减少快速拖动时的拖影和闪烁。
        bool positioned = User32.SetWindowPos(_hwnd, _target, destination.X, destination.Y, width, height, PositionFlags);
        int positionError = Marshal.GetLastWin32Error();

        bool shown = true;
        if (!_visible)
        {
            shown = User32.ShowWindow(_hwnd, User32.SW_SHOWNOACTIVATE);
            _visible = true;
        }

        if (!_logged)
        {
            _logged = true;
            uint firstPixel = 0;
            nint bitsPointer = 0;
            unsafe
            {
                bitsPointer = (nint)_bits;
                if (_bits is not null)
                {
                    firstPixel = _bits[0];
                }
            }

            Log($"target=0x{_target:X} hwnd=0x{_hwnd:X} bounds=({bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom}) size={width}x{height} "
                + $"dib=0x{_dib:X} bits=0x{bitsPointer:X} firstPixel=0x{firstPixel:X8} "
                + $"ULW={updated}/{updateError} SetPos={positioned}/{positionError} Show={shown}");
        }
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
        Log($"CreateWindowEx=0x{_hwnd:X} error={Marshal.GetLastWin32Error()} classRegistered={ClassRegistered} module=0x{ModuleHandle:X}");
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
