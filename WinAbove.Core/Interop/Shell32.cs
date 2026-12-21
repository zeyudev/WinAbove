using System;
using System.Runtime.InteropServices;

namespace WinAbove.Core.Interop;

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
    public const uint NIF_INFO = 0x0000_0010;

    public const int IconId = 1;

    public const int QUNS_RUNNING_D3D_FULL_SCREEN = 0x0000_0008;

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

        public void SetTip(string tip)
        {
            int length = Math.Min(tip.Length, 127);
            for (int i = 0; i < length; i++)
            {
                szTip[i] = tip[i];
            }

            szTip[length] = '\0';
        }

        public void SetInfo(string title, string text)
        {
            for (int i = 0; i < 63 && i < title.Length; i++)
            {
                szInfoTitle[i] = title[i];
            }

            szInfoTitle[Math.Min(63, title.Length)] = '\0';

            int length = Math.Min(text.Length, 255);
            for (int i = 0; i < length; i++)
            {
                szInfo[i] = text[i];
            }

            szInfo[length] = '\0';
        }
    }

    [LibraryImport(Library, EntryPoint = "Shell_NotifyIconW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

    [LibraryImport(Library, EntryPoint = "SHQueryUserNotificationState")]
    public static partial int SHQueryUserNotificationState(out int state);
}
