using System;
using System.IO;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 从 Assets\Logo.ico 加载系统托盘小图标（HICON）。
/// </summary>
public static class TrayIconFactory
{
    /// <summary>按系统小图标尺寸从 ICO 文件加载 HICON，失败返回 0。</summary>
    public static nint CreateIcon(string iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath) || !File.Exists(iconPath))
        {
            return 0;
        }

        int width = User32.GetSystemMetrics(User32.SM_CXSMICON);
        int height = User32.GetSystemMetrics(User32.SM_CYSMICON);
        if (width <= 0 || height <= 0)
        {
            width = 16;
            height = 16;
        }

        return User32.LoadImage(0, iconPath, User32.IMAGE_ICON, width, height, User32.LR_LOADFROMFILE);
    }
}
