using System;
using System.IO;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public static class TrayIconFactory
{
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
