using System.Runtime.InteropServices;

namespace WinAbove.Core.Interop;

public static partial class User32
{
    private const string Library = "user32.dll";

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", SetLastError = true)]
    public static partial nint GetModuleHandle(nint lpModuleName);

    [LibraryImport(Library, EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    public static partial nint SetWindowsHookEx(int idHook, nint lpfn, nint hMod, uint dwThreadId);

    [LibraryImport(Library, EntryPoint = "UnhookWindowsHookEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWindowsHookEx(nint hhk);

    [LibraryImport(Library, EntryPoint = "CallNextHookEx")]
    public static partial nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [LibraryImport(Library, EntryPoint = "GetMessageW", SetLastError = true)]
    public static partial int GetMessage(out MSG lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [LibraryImport(Library, EntryPoint = "TranslateMessage")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool TranslateMessage(ref MSG lpMsg);

    [LibraryImport(Library, EntryPoint = "DispatchMessageW")]
    public static partial nint DispatchMessage(ref MSG lpMsg);

    [LibraryImport(Library, EntryPoint = "PostThreadMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostThreadMessage(uint idThread, uint Msg, nint wParam, nint lParam);

    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentThreadId")]
    public static partial uint GetCurrentThreadId();

    [LibraryImport("kernel32.dll", EntryPoint = "GetUserDefaultUILanguage")]
    public static partial ushort GetUserDefaultUILanguage();

    [LibraryImport("kernel32.dll", EntryPoint = "SetThreadUILanguage")]
    public static partial ushort SetThreadUILanguage(ushort languageId);

    [LibraryImport(Library, EntryPoint = "LoadCursorW")]
    public static partial nint LoadCursor(nint hInstance, nint lpCursorName);

    // CopyCursor 是 CopyImage 的宏；LR_COPYRETURNORG 让它返回可独立销毁的副本。
    [LibraryImport(Library, EntryPoint = "CopyImage", SetLastError = true)]
    public static partial nint CopyCursor(nint hCursor, uint type, int cx, int cy, uint flags);

    [LibraryImport(Library, EntryPoint = "SetSystemCursor", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetSystemCursor(nint hCursor, uint id);

    [LibraryImport(Library, EntryPoint = "DestroyCursor", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyCursor(nint hCursor);

    [LibraryImport(Library, EntryPoint = "GetGUIThreadInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgti);

    public const int GWL_EXSTYLE = -20;
    public const int GWLP_WNDPROC = -4;

    public const int GW_HWNDPREV = 3;
    public const int GW_OWNER = 4;

    public const int WS_EX_Above = 0x0000_0008;
    public const int WS_EX_TOOLWINDOW = 0x0000_0080;
    public const int WS_EX_NOACTIVATE = 0x0800_0000;
    public const int WS_EX_LAYERED = 0x0008_0000;
    public const int WS_EX_TRANSPARENT = 0x0000_0020;

    public const uint WS_POPUP = 0x8000_0000;
    public const uint WS_DISABLED = 0x0800_0000;

    public const int SW_HIDE = 0;
    public const int SW_SHOWNOACTIVATE = 4;

    public const int SWP_NOSIZE = 0x0001;
    public const int SWP_NOMOVE = 0x0002;
    public const int SWP_NOACTIVATE = 0x0010;
    public const int SWP_NOREDRAW = 0x0008;
    public const int SWP_NOZORDER = 0x0004;
    public const int SWP_ASYNCWINDOWPOS = 0x4000;

    // 跨线程移动宿主窗口：不同输入队列时必须异步投递给窗口所属线程，
    // 否则调用线程会被 UI 线程阻塞，拖动失去跟手性。
    public const uint DragMoveFlags = SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS;

    public const uint IMAGE_ICON = 1;
    public const uint IMAGE_CURSOR = 2;
    public const uint LR_LOADFROMFILE = 0x0010;
    public const uint LR_COPYRETURNORG = 0x0004;

    public const int SM_CXSMICON = 49;
    public const int SM_CYSMICON = 50;
    public const int SM_CYCAPTION = 4;
    public const int SM_CXSCREEN = 0;
    public const int SM_CYSCREEN = 1;

    public const nint HWND_Above = -1;
    public const nint HWND_NOAbove = -2;

    public const uint ULW_ALPHA = 0x0000_0002;

    public const uint GA_ROOT = 2;

    public const uint MF_STRING = 0x0000_0000;
    public const uint MF_SEPARATOR = 0x0000_0800;
    public const uint MF_BYCOMMAND = 0x0000_0000;
    public const uint MIIM_STATE = 0x0000_0001;
    public const uint MIIM_ID = 0x0000_0002;
    public const uint MIIM_DATA = 0x0000_0020;
    public const uint MIIM_STRING = 0x0000_0040;
    public const uint MFS_UNCHECKED = 0x0000_0000;
    public const uint MFS_CHECKED = 0x0000_0008;
    public const uint SC_CLOSE = 0x0000_F060;
    public const uint TPM_LEFTALIGN = 0x0000_0000;
    public const uint TPM_RIGHTBUTTON = 0x0000_0002;
    public const uint TPM_NONOTIFY = 0x0000_0080;
    public const uint TPM_RETURNCMD = 0x0000_0100;

    public const int MOD_ALT = 0x0001;
    public const int MOD_CONTROL = 0x0002;
    public const int MOD_SHIFT = 0x0004;
    public const int MOD_WIN = 0x0008;
    public const int MOD_NOREPEAT = 0x4000;
    public const int VK_LBUTTON = 0x01;
    public const int VK_T = 0x54;
    public const int VK_W = 0x57;
    public const int VK_A = 0x41;
    public const int WM_HOTKEY = 0x0312;
    public const int WM_ENTERSIZEMOVE = 0x0231;
    public const int WM_EXITSIZEMOVE = 0x0232;
    public const int WM_WINDOWPOSCHANGING = 0x0046;
    public const int WM_NCLBUTTONDOWN = 0x00A1;
    public const int WM_CAPTURECHANGED = 0x021D;
    public const int HTCAPTION = 2;
    public const int WM_NCPOINTERDOWN = 0x0242;
    public const int WM_NCPOINTERUP = 0x0243;
    public const int WM_NCPOINTERUPDATE = 0x0241;

    public const int WH_MOUSE_LL = 14;
    public const int HC_ACTION = 0;
    public const int WM_MOUSEMOVE = 0x0200;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_RBUTTONUP = 0x0205;
    public const nint IDC_CROSS = 32515;
    public const uint OCR_NORMAL = 32512;
    public const uint OCR_IBEAM = 32513;
    public const uint OCR_WAIT = 32514;
    public const uint OCR_CROSS = 32515;
    public const uint OCR_UP = 32516;
    public const uint OCR_SIZENWSE = 32642;
    public const uint OCR_SIZENESW = 32643;
    public const uint OCR_SIZEWE = 32644;
    public const uint OCR_SIZENS = 32645;
    public const uint OCR_SIZEALL = 32646;
    public const uint OCR_NO = 32648;
    public const uint OCR_HAND = 32649;
    public const uint OCR_APPSTARTING = 32650;

    public const uint EVENT_SYSTEM_MENUPOPUPSTART = 0x0006;
    public const uint EVENT_SYSTEM_MENUPOPUPEND = 0x0007;
    public const uint EVENT_SYSTEM_MOVESIZEEND = 0x000B;
    public const uint EVENT_OBJECT_DESTROY = 0x8001;
    public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    public const int OBJID_WINDOW = 0;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000_0000;
    public const uint WINEVENT_SKIPOWNPROCESS = 0x0000_0002;

    public delegate nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam);

    public delegate void WinEventProc(nint hHook, uint evt, nint hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    public delegate nint LowLevelMouseProc(int nCode, nint wParam, nint lParam);

    [LibraryImport(Library, EntryPoint = "GetForegroundWindow")]
    public static partial nint GetForegroundWindow();

    [LibraryImport(Library, EntryPoint = "GetWindow")]
    public static partial nint GetWindow(nint hWnd, int uCmd);

    [LibraryImport(Library, EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    public static partial nint GetWindowLong(nint hWnd, int nIndex);

    [LibraryImport(Library, EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static partial nint SetWindowLong(nint hWnd, int nIndex, nint dwNewLong);

    [LibraryImport(Library, EntryPoint = "SetWindowPos", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(
        nint hWnd,
        nint hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);

    [LibraryImport(Library, EntryPoint = "RegisterHotKey", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport(Library, EntryPoint = "UnregisterHotKey")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnregisterHotKey(nint hWnd, int id);

    [LibraryImport(Library, EntryPoint = "CallWindowProcW")]
    public static partial nint CallWindowProc(nint lpPrevWndFunc, nint hWnd, uint msg, nint wParam, nint lParam);

    [LibraryImport(Library, EntryPoint = "LoadImageW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    public static partial nint LoadImage(nint hInstance, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

    [LibraryImport(Library, EntryPoint = "GetSystemMetrics")]
    public static partial int GetSystemMetrics(int nIndex);

    [LibraryImport(Library, EntryPoint = "IsWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(nint hWnd);

    [LibraryImport(Library, EntryPoint = "IsWindowVisible")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(nint hWnd);

    [LibraryImport(Library, EntryPoint = "GetWindowThreadProcessId")]
    public static partial uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [LibraryImport(Library, EntryPoint = "GetClassNameW", SetLastError = true)]
    public static unsafe partial int GetClassName(nint hWnd, char* lpClassName, int nMaxCount);

    [LibraryImport(Library, EntryPoint = "GetAncestor")]
    public static partial nint GetAncestor(nint hWnd, uint gaFlags);

    [LibraryImport(Library, EntryPoint = "WindowFromPoint")]
    public static partial nint WindowFromPoint(POINT point);

    [LibraryImport(Library, EntryPoint = "GetCursorPos")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out POINT lpPoint);

    [LibraryImport(Library, EntryPoint = "SetCapture")]
    public static partial nint SetCapture(nint hWnd);

    [LibraryImport(Library, EntryPoint = "GetAsyncKeyState")]
    public static partial short GetAsyncKeyState(int vKey);

    [LibraryImport(Library, EntryPoint = "ReleaseCapture")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ReleaseCapture();

    [LibraryImport(Library, EntryPoint = "SetForegroundWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint hWnd);

    [LibraryImport(Library, EntryPoint = "CreatePopupMenu")]
    public static partial nint CreatePopupMenu();

    [LibraryImport(Library, EntryPoint = "DestroyMenu")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyMenu(nint hMenu);

    [LibraryImport(Library, EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AppendMenu(nint hMenu, uint uFlags, nint uIDNewItem, string lpNewItem);

    [LibraryImport(Library, EntryPoint = "TrackPopupMenu")]
    public static partial int TrackPopupMenu(nint hMenu, uint uFlags, int x, int y, int nReserved, nint hWnd, nint prcRect);

    [LibraryImport(Library, EntryPoint = "GetSystemMenu")]
    public static partial nint GetSystemMenu(nint hWnd, [MarshalAs(UnmanagedType.Bool)] bool bRevert);

    [LibraryImport(Library, EntryPoint = "GetMenuState")]
    public static partial uint GetMenuState(nint hMenu, uint uId, uint uFlags);

    [LibraryImport(Library, EntryPoint = "GetMenuItemCount")]
    public static partial int GetMenuItemCount(nint hMenu);

    [LibraryImport(Library, EntryPoint = "GetMenuItemID")]
    public static partial uint GetMenuItemID(nint hMenu, int nPos);

    [LibraryImport(Library, EntryPoint = "GetMenuItemRect")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetMenuItemRect(nint hWnd, nint hMenu, uint uItem, out RECT lprcItem);

    [LibraryImport(Library, EntryPoint = "GetMenuItemInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetMenuItemInfoW(nint hMenu, uint item, [MarshalAs(UnmanagedType.Bool)] bool fByPos, ref MENUITEMINFOW lpmii);

    [LibraryImport(Library, EntryPoint = "InsertMenuItemW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool InsertMenuItemW(nint hMenu, uint item, [MarshalAs(UnmanagedType.Bool)] bool fByPos, ref MENUITEMINFOW lpmii);

    [LibraryImport(Library, EntryPoint = "SetMenuItemInfoW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetMenuItemInfoW(nint hMenu, uint item, [MarshalAs(UnmanagedType.Bool)] bool fByPos, ref MENUITEMINFOW lpmii);

    [LibraryImport(Library, EntryPoint = "RemoveMenu", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RemoveMenu(nint hMenu, uint uPosition, uint uFlags);

    [LibraryImport(Library, EntryPoint = "DestroyIcon")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(nint hIcon);

    [LibraryImport(Library, EntryPoint = "MessageBeep")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool MessageBeep(uint uType);

    [LibraryImport(Library, EntryPoint = "IsIconic")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(nint hWnd);

    [LibraryImport(Library, EntryPoint = "IsZoomed")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsZoomed(nint hWnd);

    [LibraryImport(Library, EntryPoint = "ShowWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(nint hWnd, int nCmdShow);

    [LibraryImport(Library, EntryPoint = "DestroyWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(nint hWnd);

    [LibraryImport(Library, EntryPoint = "GetWindowRect", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetWindowRect(nint hWnd, out RECT lpRect);

    [LibraryImport(Library, EntryPoint = "GetDC")]
    public static partial nint GetDC(nint hWnd);

    [LibraryImport(Library, EntryPoint = "ReleaseDC")]
    public static partial int ReleaseDC(nint hWnd, nint hdc);

    [LibraryImport(Library, EntryPoint = "DefWindowProcW")]
    public static partial nint DefWindowProc(nint hWnd, uint msg, nint wParam, nint lParam);

    [LibraryImport(Library, EntryPoint = "RegisterClassExW")]
    public static partial ushort RegisterClassEx(ref WNDCLASSEXW lpWndClass);

    [LibraryImport(Library, EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    public static partial nint CreateWindowEx(
        uint dwExStyle,
        string lpClassName,
        string lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        nint hWndParent,
        nint hMenu,
        nint hInstance,
        nint lpParam);

    [LibraryImport(Library, EntryPoint = "UpdateLayeredWindow", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UpdateLayeredWindow(
        nint hWnd,
        nint hdcDst,
        ref POINT pptDst,
        ref SIZE psize,
        nint hdcSrc,
        ref POINT pptSrc,
        uint crKey,
        ref BLENDFUNCTION pblend,
        uint dwFlags);

    [LibraryImport(Library, EntryPoint = "SetWinEventHook")]
    public static partial nint SetWinEventHook(
        uint eventMin,
        uint eventMax,
        nint hmodWinEventProc,
        nint pfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [LibraryImport(Library, EntryPoint = "UnhookWinEvent")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWinEvent(nint hWinEventHook);

    [LibraryImport(Library, EntryPoint = "GetPropW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint GetProp(nint hWnd, string lpString);

    [LibraryImport(Library, EntryPoint = "SetPropW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetProp(nint hWnd, string lpString, nint hData);

    [LibraryImport(Library, EntryPoint = "RemovePropW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint RemoveProp(nint hWnd, string lpString);
}
