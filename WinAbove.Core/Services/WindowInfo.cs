using System.Runtime.InteropServices;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>窗口几何信息查询。</summary>
public static class WindowInfo
{
    /// <summary>取窗口可见边界（DWM 扩展边框，屏幕物理像素；失败时回退 GetWindowRect）。</summary>
    public static bool TryGetBounds(nint windowHandle, out RECT bounds)
    {
        bounds = default;
        if (windowHandle == 0 || !User32.IsWindow(windowHandle))
        {
            return false;
        }

        if (DwmApi.DwmGetWindowAttribute(windowHandle, DwmApi.DWMWA_EXTENDED_FRAME_BOUNDS, out bounds, (uint)Marshal.SizeOf<RECT>()) == 0)
        {
            return bounds.Right > bounds.Left && bounds.Bottom > bounds.Top;
        }

        return User32.GetWindowRect(windowHandle, out bounds);
    }
}
