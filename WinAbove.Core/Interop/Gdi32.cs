using System;
using System.Runtime.InteropServices;

namespace WinAbove.Core.Interop;

public static partial class Gdi32
{
    private const string Library = "gdi32.dll";

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [LibraryImport(Library, EntryPoint = "CreateCompatibleDC")]
    public static partial nint CreateCompatibleDC(nint hdc);

    [LibraryImport(Library, EntryPoint = "DeleteDC")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteDC(nint hdc);

    [LibraryImport(Library, EntryPoint = "SelectObject")]
    public static partial nint SelectObject(nint hdc, nint hObject);

    [LibraryImport(Library, EntryPoint = "DeleteObject")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint hObject);

    [LibraryImport(Library, EntryPoint = "CreateDIBSection")]
    public static unsafe partial nint CreateDIBSection(
        nint hdc,
        ref BITMAPINFO pbmi,
        uint iUsage,
        void** ppvBits,
        nint hSection,
        uint dwOffset);

    [LibraryImport(Library, EntryPoint = "SetTextColor")]
    public static partial uint SetTextColor(nint hdc, uint color);

    [LibraryImport(Library, EntryPoint = "SetBkMode")]
    public static partial int SetBkMode(nint hdc, int mode);

    [LibraryImport(Library, EntryPoint = "DrawTextW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int DrawText(nint hdc, string text, int count, ref RECT rect, uint format);
}
