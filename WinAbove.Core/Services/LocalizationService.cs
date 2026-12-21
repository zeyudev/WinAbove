using System.Runtime.InteropServices;

namespace WinAbove.Core.Services;

/// <summary>
/// 应用内中英文字符串与 UI 语言的唯一真源。
/// 使用字典而非 resw：packaged / unpackaged 行为一致，运行时切换即时生效，
/// 且 Core 层的原生托盘菜单、系统菜单也能共用同一份文本。
/// </summary>
public sealed class LocalizationService
{
    public const string LanguageSystem = "System";
    public const string LanguageChinese = "zh-CN";
    public const string LanguageEnglish = "en-US";

    [DllImport("kernel32.dll", EntryPoint = "GetUserDefaultUILanguage")]
    private static extern ushort GetUserDefaultUILanguage();

    [DllImport("kernel32.dll", EntryPoint = "SetThreadUILanguage")]
    private static extern ushort SetThreadUILanguage(ushort languageId);

    private static readonly Dictionary<string, string> Chinese = new(StringComparer.Ordinal)
    {
        ["TrayPinWindow"] = "置顶窗口",
        ["TrayUnpinAll"] = "取消所有置顶",
        ["TraySettings"] = "设置",
        ["TrayExit"] = "退出",
        ["SystemMenuToggle"] = "置顶",
        ["CaptureFailed"] = "录制快捷键失败，请重试",
        ["HotKeyNeedsModifier"] = "快捷键应以 Win / Ctrl / Alt / Shift 开头",
        ["Version"] = "版本",
        ["NavGeneral"] = "常规",
        ["NavShortcuts"] = "快捷键",
        ["NavAppearance"] = "外观",
        ["NavAbout"] = "关于",
        ["PageGeneral"] = "常规",
        ["PageShortcuts"] = "快捷键",
        ["PageAppearance"] = "外观",
        ["PageAbout"] = "关于",
        ["On"] = "开",
        ["Off"] = "关",
        ["Startup"] = "开机自启动",
        ["StartupDesc"] = "登录 Windows 后自动运行 WinAbove",
        ["GameMode"] = "游戏模式下不激活",
        ["GameModeDesc"] = "全屏游戏运行时，忽略置顶快捷键和拾取操作",
        ["SystemMenuOption"] = "在标题栏菜单上显示置顶",
        ["SystemMenuDesc"] = "右键窗口标题栏即可（取消）置顶",
        ["Language"] = "界面语言",
        ["LanguageSystem"] = "跟随系统",
        ["LanguageChinese"] = "中文",
        ["LanguageEnglish"] = "English",
        ["SetHotKey"] = "设置快捷键",
        ["NewHotKey"] = "新快捷键：",
        ["ResetTooltip"] = "恢复默认快捷键",
        ["Reset"] = "重置",
        ["CaptureHint"] = "请按下以 Win / Ctrl / Alt / Shift 开头的组合键（Esc 取消）",
        ["Save"] = "保存",
        ["Cancel"] = "取消",
        ["ActiveHotKey"] = "激活快捷键",
        ["ActivateTooltip"] = "点击设置激活快捷键",
        ["ShowBorder"] = "在已置顶的窗口周围显示边框",
        ["ColorMode"] = "颜色模式",
        ["SystemDefault"] = "系统默认",
        ["CustomColor"] = "自定义颜色",
        ["Color"] = "颜色",
        ["PickColor"] = "选择自定义颜色",
        ["Opacity"] = "不透明度(%)",
        ["Thickness"] = "粗细(px)",
        ["PlaySound"] = "置顶窗口时播放声音",
        ["AboutDesc"] = "一个轻量、独立的窗口置顶工具：全局快捷键、屏幕拾取、标题栏菜单、彩色边框、托盘管理。",
        ["NotRecorded"] = "尚未录制",
        ["Recorded"] = "已录制；可继续按新组合覆盖，点击“保存”生效。",
        ["CaptureCancelled"] = "已取消录制。",
        ["DefaultFilled"] = "已填入默认快捷键；可继续按键覆盖，点击“保存”生效。",
        ["RegisterFailed"] = "注册失败：该组合可能被其他程序占用，已保留原快捷键。",
        ["PickHint"] = "左键选中置顶 · 右键取消拾取",
        ["HotKeyConflictTitle"] = "快捷键被占用",
        ["HotKeyConflictBody"] = "快捷键已被其他程序占用，请在设置中更换。",
    };

    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        ["TrayPinWindow"] = "Pin a window",
        ["TrayUnpinAll"] = "Unpin all windows",
        ["TraySettings"] = "Settings",
        ["TrayExit"] = "Exit",
        ["SystemMenuToggle"] = "Always on top",
        ["CaptureFailed"] = "Failed to capture the hotkey. Please try again.",
        ["HotKeyNeedsModifier"] = "The hotkey must start with Win / Ctrl / Alt / Shift",
        ["Version"] = "Version",
        ["NavGeneral"] = "General",
        ["NavShortcuts"] = "Shortcuts",
        ["NavAppearance"] = "Appearance",
        ["NavAbout"] = "About",
        ["PageGeneral"] = "General",
        ["PageShortcuts"] = "Shortcuts",
        ["PageAppearance"] = "Appearance",
        ["PageAbout"] = "About",
        ["On"] = "On",
        ["Off"] = "Off",
        ["Startup"] = "Start on login",
        ["StartupDesc"] = "Run WinAbove automatically after signing in to Windows",
        ["GameMode"] = "Inactive in game mode",
        ["GameModeDesc"] = "Ignore the pin hotkey and window picking while a full-screen game is running",
        ["SystemMenuOption"] = "Show pin option in the title bar menu",
        ["SystemMenuDesc"] = "Right-click a window title bar to pin or unpin it",
        ["Language"] = "Language",
        ["LanguageSystem"] = "Follow system",
        ["LanguageChinese"] = "中文 (Chinese)",
        ["LanguageEnglish"] = "English",
        ["SetHotKey"] = "Set hotkey",
        ["NewHotKey"] = "New hotkey:",
        ["ResetTooltip"] = "Restore the default hotkey",
        ["Reset"] = "Reset",
        ["CaptureHint"] = "Press a combination starting with Win / Ctrl / Alt / Shift (Esc to cancel)",
        ["Save"] = "Save",
        ["Cancel"] = "Cancel",
        ["ActiveHotKey"] = "Activation hotkey",
        ["ActivateTooltip"] = "Click to set the activation hotkey",
        ["ShowBorder"] = "Show a border around pinned windows",
        ["ColorMode"] = "Color mode",
        ["SystemDefault"] = "System default",
        ["CustomColor"] = "Custom color",
        ["Color"] = "Color",
        ["PickColor"] = "Pick a custom color",
        ["Opacity"] = "Opacity (%)",
        ["Thickness"] = "Thickness (px)",
        ["PlaySound"] = "Play a sound when pinning a window",
        ["AboutDesc"] = "A lightweight, standalone window pinning tool: global hotkey, screen picking, title bar menu, colored borders and tray management.",
        ["NotRecorded"] = "Not recorded",
        ["Recorded"] = "Recorded. Press a new combination to overwrite it, then click “Save” to apply.",
        ["CaptureCancelled"] = "Recording cancelled.",
        ["DefaultFilled"] = "Default hotkey filled in. Press a new combination to overwrite it, then click “Save” to apply.",
        ["RegisterFailed"] = "Registration failed: the combination may be in use by another program. The previous hotkey was kept.",
        ["PickHint"] = "Left-click to pin · Right-click to cancel",
        ["HotKeyConflictTitle"] = "Shortcut in use",
        ["HotKeyConflictBody"] = "The shortcut is used by another program. Change it in Settings.",
    };

    private static readonly Lazy<LocalizationService> Instance = new(() => new LocalizationService());

    private Dictionary<string, string> _strings = Chinese;
    private string _resolvedLanguage = LanguageChinese;

    public static LocalizationService Current => Instance.Value;

    /// <summary>实际生效的语言（System 已解析为 zh-CN 或 en-US）。</summary>
    public string ResolvedLanguage => _resolvedLanguage;

    public event Action? LanguageChanged;

    /// <summary>
    /// 应用语言设置。除切换字符串外，还把当前线程 UI 语言设为对应语言：
    /// GetSystemMenu 创建菜单副本时，标准项文本取自调用线程 UI 语言资源，
    /// 因此这一步同时修复了“插入置顶项后系统菜单由中文变英文”的问题。
    /// </summary>
    public void Apply(string language)
    {
        string resolved = language switch
        {
            LanguageChinese => LanguageChinese,
            LanguageEnglish => LanguageEnglish,
            _ => (GetUserDefaultUILanguage() & 0x7F) == 0x04 ? LanguageChinese : LanguageEnglish,
        };

        _strings = resolved == LanguageEnglish ? English : Chinese;
        _resolvedLanguage = resolved;
        SetThreadUILanguage(resolved == LanguageEnglish ? (ushort)0x0409 : (ushort)0x0804);

        LanguageChanged?.Invoke();
    }

    public string GetString(string key)
        => _strings.TryGetValue(key, out string? value) ? value : key;

    public static bool IsKnownLanguage(string? value)
        => value is LanguageSystem or LanguageChinese or LanguageEnglish;

    public static string NormalizeLanguage(string? value)
        => IsKnownLanguage(value) ? value! : LanguageSystem;
}
