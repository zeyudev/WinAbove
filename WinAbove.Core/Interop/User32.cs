using System.Runtime.InteropServices;

namespace WinAbove.Core.Interop;

/// <summary>user32.dll 互操作声明（全部使用 LibraryImport 源生成封送）。</summary>
public static partial class User32
{
    private const string Library = "user32.dll";

    /// <summary>获取进程主模块句柄（kernel32，nint 参数避免字符串封送）。</summary>
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", SetLastError = true)]
    public static partial nint GetModuleHandle(nint lpModuleName);

    /// <summary>安装钩子。</summary>
    [LibraryImport(Library, EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    public static partial nint SetWindowsHookEx(int idHook, nint lpfn, nint hMod, uint dwThreadId);

    /// <summary>卸载钩子。</summary>
    [LibraryImport(Library, EntryPoint = "UnhookWindowsHookEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWindowsHookEx(nint hhk);

    /// <summary>调用钩子链下一个处理器。</summary>
    [LibraryImport(Library, EntryPoint = "CallNextHookEx")]
    public static partial nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    /// <summary>加载系统光标资源。</summary>
    [LibraryImport(Library, EntryPoint = "LoadCursorW")]
    public static partial nint LoadCursor(nint hInstance, nint lpCursorName);

    /// <summary>设置当前线程光标。</summary>
    [LibraryImport(Library, EntryPoint = "SetCursor")]
    public static partial nint SetCursor(nint hCursor);

    /// <summary>读取 GUI 线程信息（用于取得菜单所属窗口）。</summary>
    [LibraryImport(Library, EntryPoint = "GetGUIThreadInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgti);

    /// <summary>读取当前光标信息（用于拾取结束后恢复原光标）。</summary>
    [LibraryImport(Library, EntryPoint = "GetCursorInfo", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorInfo(ref CURSORINFO pci);

    // GetWindowLong / SetWindowLong 索引
    public const int GWL_EXSTYLE = -20;
    public const int GWLP_WNDPROC = -4;

    // GetWindow 命令
    public const int GW_HWNDPREV = 3;
    public const int GW_OWNER = 4;

    // 扩展窗口样式
    public const int WS_EX_Above = 0x0000_0008;
    public const int WS_EX_TRANSPARENT = 0x0000_0020;
    public const int WS_EX_TOOLWINDOW = 0x0000_0080;
    public const int WS_EX_NOACTIVATE = 0x0800_0000;
    public const int WS_EX_LAYERED = 0x0008_0000;

    public const uint WS_POPUP = 0x8000_0000;
    public const uint WS_DISABLED = 0x0800_0000;

    // ShowWindow 命令
    public const int SW_HIDE = 0;
    public const int SW_SHOWNOACTIVATE = 4;

    // SetWindowPos 标志
    public const int SWP_NOSIZE = 0x0001;
    public const int SWP_NOMOVE = 0x0002;
    public const int SWP_NOACTIVATE = 0x0010;
    public const int SWP_NOREDRAW = 0x0008;

    // LoadImage
    public const uint IMAGE_ICON = 1;
    public const uint LR_LOADFROMFILE = 0x0010;

    // GetSystemMetrics
    public const int SM_CXSMICON = 49;
    public const int SM_CYSMICON = 50;

    // SetWindowPos 的 Z-Order 插入位置
    public const nint HWND_Above = -1;
    public const nint HWND_NOAbove = -2;

    // UpdateLayeredWindow 标志
    public const uint ULW_ALPHA = 0x0000_0002;

    // GetAncestor 命令
    public const uint GA_ROOT = 2;

    // 弹出菜单标志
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

    // RegisterHotKey 修饰键
    public const int MOD_ALT = 0x0001;
    public const int MOD_CONTROL = 0x0002;
    public const int MOD_SHIFT = 0x0004;
    public const int MOD_WIN = 0x0008;
    public const int MOD_NOREPEAT = 0x4000;
    public const int VK_T = 0x54;
    public const int VK_W = 0x57;
    public const int WM_HOTKEY = 0x0312;

    // 低级鼠标钩子
    public const int WH_MOUSE_LL = 14;
    public const int HC_ACTION = 0;
    public const int WM_MOUSEMOVE = 0x0200;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_RBUTTONUP = 0x0205;
    public const nint IDC_CROSS = 32515;
    public const nint OCR_NORMAL = 32512;

    // WinEvent 钩子
    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint EVENT_SYSTEM_MENUPOPUPSTART = 0x0006;
    public const uint EVENT_SYSTEM_MENUPOPUPEND = 0x0007;
    public const uint EVENT_SYSTEM_MOVESIZEEND = 0x000B;
    public const uint EVENT_OBJECT_INVOKED = 0x800D;
    public const uint EVENT_OBJECT_DESTROY = 0x8001;
    public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    public const int OBJID_WINDOW = 0;
    public const int OBJID_SYSMENU = -1;
    public const int OBJID_MENU = -3;
    public const int OBJID_CLIENT = -4;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000_0000;
    public const uint WINEVENT_SKIPOWNPROCESS = 0x0000_0002;

    /// <summary>WNDPROC 签名。</summary>
    public delegate nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam);

    /// <summary>WinEventProc 签名（SetWinEventHook 回调）。</summary>
    public delegate void WinEventProc(nint hHook, uint evt, nint hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    /// <summary>低级鼠标钩子签名。</summary>
    public delegate nint LowLevelMouseProc(int nCode, nint wParam, nint lParam);

    /// <summary>获取当前前台窗口句柄。</summary>
    [LibraryImport(Library, EntryPoint = "GetForegroundWindow")]
    public static partial nint GetForegroundWindow();

    /// <summary>获取同一 Z-Order 队列中指定的相邻窗口，GW_HWNDPREV 为前一个窗口。</summary>
    [LibraryImport(Library, EntryPoint = "GetWindow")]
    public static partial nint GetWindow(nint hWnd, int uCmd);

    /// <summary>读取窗口附加信息（映射到 GetWindowLongPtrW，x64 下按指针宽度取值）。</summary>
    [LibraryImport(Library, EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    public static partial nint GetWindowLong(nint hWnd, int nIndex);

    /// <summary>写入窗口附加信息（映射到 SetWindowLongPtrW，x64 下按指针宽度写值）。</summary>
    [LibraryImport(Library, EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static partial nint SetWindowLong(nint hWnd, int nIndex, nint dwNewLong);

    /// <summary>改变窗口位置与 Z-Order。</summary>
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

    /// <summary>注册全局热键。</summary>
    [LibraryImport(Library, EntryPoint = "RegisterHotKey", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    /// <summary>注销全局热键。</summary>
    [LibraryImport(Library, EntryPoint = "UnregisterHotKey")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnregisterHotKey(nint hWnd, int id);

    /// <summary>调用前一个窗口过程，用于子类化时保持原有消息链。</summary>
    [LibraryImport(Library, EntryPoint = "CallWindowProcW")]
    public static partial nint CallWindowProc(nint lpPrevWndFunc, nint hWnd, uint msg, nint wParam, nint lParam);

    /// <summary>加载图标资源（hInstance 为 0 时取系统图标）。</summary>
    [LibraryImport(Library, EntryPoint = "LoadIconW")]
    public static partial nint LoadIcon(nint hInstance, nint lpIconName);

    /// <summary>从文件加载图标（需 LR_LOADFROMFILE）。</summary>
    [LibraryImport(Library, EntryPoint = "LoadImageW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    public static partial nint LoadImage(nint hInstance, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

    /// <summary>读取系统度量值（如小图标尺寸）。</summary>
    [LibraryImport(Library, EntryPoint = "GetSystemMetrics")]
    public static partial int GetSystemMetrics(int nIndex);

    /// <summary>判断句柄是否为有效窗口。</summary>
    [LibraryImport(Library, EntryPoint = "IsWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(nint hWnd);

    /// <summary>判断窗口是否可见。</summary>
    [LibraryImport(Library, EntryPoint = "IsWindowVisible")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(nint hWnd);

    /// <summary>获取窗口所属线程与进程 ID。</summary>
    [LibraryImport(Library, EntryPoint = "GetWindowThreadProcessId")]
    public static partial uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    /// <summary>获取窗口类名。</summary>
    [LibraryImport(Library, EntryPoint = "GetClassNameW", SetLastError = true)]
    public static unsafe partial int GetClassName(nint hWnd, char* lpClassName, int nMaxCount);

    /// <summary>沿父/所有者链向上取顶层窗口（GA_ROOT）。</summary>
    [LibraryImport(Library, EntryPoint = "GetAncestor")]
    public static partial nint GetAncestor(nint hWnd, uint gaFlags);

    /// <summary>获取鼠标光标所在的窗口。</summary>
    [LibraryImport(Library, EntryPoint = "WindowFromPoint")]
    public static partial nint WindowFromPoint(POINT point);

    /// <summary>获取鼠标光标屏幕坐标。</summary>
    [LibraryImport(Library, EntryPoint = "GetCursorPos")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out POINT lpPoint);

    /// <summary>把窗口提到前台。</summary>
    [LibraryImport(Library, EntryPoint = "SetForegroundWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint hWnd);

    /// <summary>创建弹出式菜单。</summary>
    [LibraryImport(Library, EntryPoint = "CreatePopupMenu")]
    public static partial nint CreatePopupMenu();

    /// <summary>销毁菜单。</summary>
    [LibraryImport(Library, EntryPoint = "DestroyMenu")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyMenu(nint hMenu);

    /// <summary>向菜单追加项。</summary>
    [LibraryImport(Library, EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AppendMenu(nint hMenu, uint uFlags, nint uIDNewItem, string lpNewItem);

    /// <summary>在指定位置显示菜单并返回选中项（TPM_RETURNCMD）。</summary>
    [LibraryImport(Library, EntryPoint = "TrackPopupMenu")]
    public static partial int TrackPopupMenu(nint hMenu, uint uFlags, int x, int y, int nReserved, nint hWnd, nint prcRect);

    /// <summary>获取窗口系统菜单。</summary>
    [LibraryImport(Library, EntryPoint = "GetSystemMenu")]
    public static partial nint GetSystemMenu(nint hWnd, [MarshalAs(UnmanagedType.Bool)] bool bRevert);

    /// <summary>查询菜单项状态。</summary>
    [LibraryImport(Library, EntryPoint = "GetMenuState")]
    public static partial uint GetMenuState(nint hMenu, uint uId, uint uFlags);

    /// <summary>获取菜单项数量。</summary>
    [LibraryImport(Library, EntryPoint = "GetMenuItemCount")]
    public static partial int GetMenuItemCount(nint hMenu);

    /// <summary>获取菜单项命令 ID。</summary>
    [LibraryImport(Library, EntryPoint = "GetMenuItemID")]
    public static partial uint GetMenuItemID(nint hMenu, int nPos);

    /// <summary>获取菜单项屏幕矩形。</summary>
    [LibraryImport(Library, EntryPoint = "GetMenuItemRect")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetMenuItemRect(nint hWnd, nint hMenu, uint uItem, out RECT lprcItem);

    /// <summary>读取菜单项信息。</summary>
    [LibraryImport(Library, EntryPoint = "GetMenuItemInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetMenuItemInfoW(nint hMenu, uint item, [MarshalAs(UnmanagedType.Bool)] bool fByPos, ref MENUITEMINFOW lpmii);

    /// <summary>插入菜单项。</summary>
    [LibraryImport(Library, EntryPoint = "InsertMenuItemW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool InsertMenuItemW(nint hMenu, uint item, [MarshalAs(UnmanagedType.Bool)] bool fByPos, ref MENUITEMINFOW lpmii);

    /// <summary>更新菜单项。</summary>
    [LibraryImport(Library, EntryPoint = "SetMenuItemInfoW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetMenuItemInfoW(nint hMenu, uint item, [MarshalAs(UnmanagedType.Bool)] bool fByPos, ref MENUITEMINFOW lpmii);

    /// <summary>删除菜单项。</summary>
    [LibraryImport(Library, EntryPoint = "RemoveMenu", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RemoveMenu(nint hMenu, uint uPosition, uint uFlags);

    /// <summary>由位图创建图标。</summary>
    [LibraryImport(Library, EntryPoint = "CreateIconIndirect")]
    public static partial nint CreateIconIndirect(ref ICONINFO piconinfo);

    /// <summary>销毁图标。</summary>
    [LibraryImport(Library, EntryPoint = "DestroyIcon")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(nint hIcon);

    /// <summary>播放系统提示音。</summary>
    [LibraryImport(Library, EntryPoint = "MessageBeep")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool MessageBeep(uint uType);

    /// <summary>判断窗口是否最小化。</summary>
    [LibraryImport(Library, EntryPoint = "IsIconic")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(nint hWnd);

    /// <summary>显示 / 隐藏窗口。</summary>
    [LibraryImport(Library, EntryPoint = "ShowWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(nint hWnd, int nCmdShow);

    /// <summary>销毁窗口。</summary>
    [LibraryImport(Library, EntryPoint = "DestroyWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(nint hWnd);

    /// <summary>获取窗口矩形（屏幕物理坐标）。</summary>
    [LibraryImport(Library, EntryPoint = "GetWindowRect", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetWindowRect(nint hWnd, out RECT lpRect);

    /// <summary>获取设备上下文。</summary>
    [LibraryImport(Library, EntryPoint = "GetDC")]
    public static partial nint GetDC(nint hWnd);

    /// <summary>释放设备上下文。</summary>
    [LibraryImport(Library, EntryPoint = "ReleaseDC")]
    public static partial int ReleaseDC(nint hWnd, nint hdc);

    /// <summary>默认窗口过程。</summary>
    [LibraryImport(Library, EntryPoint = "DefWindowProcW")]
    public static partial nint DefWindowProc(nint hWnd, uint msg, nint wParam, nint lParam);

    /// <summary>注册窗口类。</summary>
    [LibraryImport(Library, EntryPoint = "RegisterClassExW")]
    public static partial ushort RegisterClassEx(ref WNDCLASSEXW lpWndClass);

    /// <summary>创建窗口。</summary>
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

    /// <summary>更新分层窗口内容（逐像素 alpha）。</summary>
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

    /// <summary>安装 WinEvent 钩子（须在带消息循环的线程上调用）。</summary>
    [LibraryImport(Library, EntryPoint = "SetWinEventHook")]
    public static partial nint SetWinEventHook(
        uint eventMin,
        uint eventMax,
        nint hmodWinEventProc,
        nint pfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    /// <summary>卸载 WinEvent 钩子。</summary>
    [LibraryImport(Library, EntryPoint = "UnhookWinEvent")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWinEvent(nint hWinEventHook);

    /// <summary>读取窗口属性（标记“由本程序置顶”的窗口）。</summary>
    [LibraryImport(Library, EntryPoint = "GetPropW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint GetProp(nint hWnd, string lpString);

    /// <summary>写入窗口属性。</summary>
    [LibraryImport(Library, EntryPoint = "SetPropW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetProp(nint hWnd, string lpString, nint hData);

    /// <summary>删除窗口属性。</summary>
    [LibraryImport(Library, EntryPoint = "RemovePropW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint RemoveProp(nint hWnd, string lpString);
}
