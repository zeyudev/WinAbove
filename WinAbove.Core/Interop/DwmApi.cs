using System.Runtime.InteropServices;

namespace WinAbove.Core.Interop;

/// <summary>dwmapi.dll 互操作声明（精确窗口边界）。</summary>
public static partial class DwmApi
{
    private const string Library = "dwmapi.dll";

    public const uint DWMWA_EXTENDED_FRAME_BOUNDS = 9;
    public const uint DWMWA_TRANSITIONS_FORCEDISABLED = 3;

    /// <summary>读取 DWM 扩展边框（不含投影阴影的可见边界，屏幕物理坐标）。</summary>
    [LibraryImport(Library)]
    public static partial int DwmGetWindowAttribute(nint hwnd, uint dwAttribute, out RECT pvAttribute, uint cbAttribute);

    [LibraryImport(Library)]
    public static partial int DwmSetWindowAttribute(nint hwnd, uint dwAttribute, ref int pvAttribute, uint cbAttribute);

    /// <summary>等待 DWM 完成当前帧的合成，使窗口位置变更在同一显示帧落地。</summary>
    [LibraryImport(Library)]
    public static partial int DwmFlush();
}
