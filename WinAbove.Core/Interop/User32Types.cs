using System.Runtime.InteropServices;

namespace WinAbove.Core.Interop;

// 注意：这些结构体必须是命名空间顶级类型（不能嵌套在其他类里），
// LibraryImport 源生成器会按无限定名引用它们。

/// <summary>Win32 RECT。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

/// <summary>Win32 POINT。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct POINT
{
    public int X;
    public int Y;

    public POINT(int x, int y)
    {
        X = x;
        Y = y;
    }
}

/// <summary>Win32 SIZE。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SIZE
{
    public int CX;
    public int CY;

    public SIZE(int cx, int cy)
    {
        CX = cx;
        CY = cy;
    }
}

/// <summary>Win32 BLENDFUNCTION。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct BLENDFUNCTION
{
    public byte BlendOp;
    public byte BlendFlags;
    public byte SourceConstantAlpha;
    public byte AlphaFormat;

    public BLENDFUNCTION(byte blendOp, byte blendFlags, byte sourceConstantAlpha, byte alphaFormat)
    {
        BlendOp = blendOp;
        BlendFlags = blendFlags;
        SourceConstantAlpha = sourceConstantAlpha;
        AlphaFormat = alphaFormat;
    }
}

/// <summary>Win32 ICONINFO（fIcon 用 int 保持结构体 blittable）。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ICONINFO
{
    public int fIcon;
    public int xHotspot;
    public int yHotspot;
    public nint hbmMask;
    public nint hbmColor;
}

/// <summary>Win32 WNDCLASSEXW。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct WNDCLASSEXW
{
    public uint cbSize;
    public uint style;
    public nint lpfnWndProc;
    public int cbClsExtra;
    public int cbWndExtra;
    public nint hInstance;
    public nint hIcon;
    public nint hCursor;
    public nint hbrBackground;
    public nint lpszMenuName;
    public nint lpszClassName;
    public nint hIconSm;
}

/// <summary>Win32 CURSORINFO（GetCursorInfo）。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct CURSORINFO
{
    public uint cbSize;
    public uint flags;
    public nint hCursor;
    public POINT ptScreenPos;
}

/// <summary>Win32 GUITHREADINFO（GetGUIThreadInfo）。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GUITHREADINFO
{
    public uint cbSize;
    public uint flags;
    public nint hwndActive;
    public nint hwndFocus;
    public nint hwndCapture;
    public nint hwndMenuOwner;
    public nint hwndMoveSize;
    public nint hwndCaret;
    public RECT rcCaret;
}

/// <summary>Win32 MENUITEMINFOW（系统菜单项）。</summary>
[StructLayout(LayoutKind.Sequential)]
public struct MENUITEMINFOW
{
    public uint cbSize;
    public uint fMask;
    public uint fType;
    public uint fState;
    public uint wID;
    public nint hSubMenu;
    public nint hbmpChecked;
    public nint hbmpUnchecked;
    public nint dwItemData;
    public nint dwTypeData;
    public uint cch;
    public nint hbmpItem;
}
