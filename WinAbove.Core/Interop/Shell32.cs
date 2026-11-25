using System;
using System.Runtime.InteropServices;

namespace WinAbove.Core.Interop;

/// <summary>shell32.dll 互操作声明（托盘图标）。</summary>
public static partial class Shell32
{
    private const string Library = "shell32.dll";

    public const uint NIM_ADD = 0x0000_0000;
    public const uint NIM_MODIFY = 0x0000_0001;
    public const uint NIM_DELETE = 0x0000_0002;

    public const uint NIF_MESSAGE = 0x0000_0001;
    public const uint NIF_ICON = 0x0000_0002;
    public const uint NIF_TIP = 0x0000_0004;
    public const uint NIF_SHOWTIP = 0x0000_0080;

    public const int IconId = 1;

    // SHQueryUserNotificationState / QUNS_RUNNING_D3D_FULL_SCREEN
    public const int QUNS_RUNNING_D3D_FULL_SCREEN = 0x0000_0008;

    /// <summary>
    /// NOTIFYICONDATAW（Vista+ 完整布局）。
    /// 全 blittable（fixed 缓冲区代替字符串字段），LibraryImport 源生成器可直接封送。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct NOTIFYICONDATA
    {
        public uint cbSize;
        public nint hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public nint hIcon;
        public fixed ushort szTip[128];
        public uint dwState;
        public uint dwStateMask;
        public fixed ushort szInfo[256];
        public uint uTimeoutOrVersion;
        public fixed ushort szInfoTitle[64];
        public uint dwInfoFlags;
        public Guid guidItem;
        public nint hBalloonIcon;

        /// <summary>写入悬浮提示文本（UTF-16，超出截断到 127 字符）。</summary>
        public void SetTip(string tip)
        {
            int length = Math.Min(tip.Length, 127);
            for (int i = 0; i < length; i++)
            {
                szTip[i] = tip[i];
            }

            szTip[length] = '\0';
        }
    }

    /// <summary>添加 / 修改 / 删除任务栏通知区域的图标。</summary>
    [LibraryImport(Library, EntryPoint = "Shell_NotifyIconW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

    /// <summary>查询用户通知状态（用于检测全屏 D3D 游戏）。</summary>
    [LibraryImport(Library, EntryPoint = "SHQueryUserNotificationState")]
    public static partial int SHQueryUserNotificationState(out int state);
}
