using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using WinAbove.Core.Interop;
using WinAbove.Core.Models;
using WinAbove.Core.Services;
using Windows.UI.ViewManagement;

namespace WinAbove;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private readonly TrayIconService _trayIcon;
    private readonly WindowPickerService _windowPicker;
    private readonly SystemMenuService _systemMenu;
    private readonly DispatcherQueue _dispatcherQueue;
    private Window? _window;
    private bool _shuttingDown;

    /// <summary>置顶服务（维护置顶状态与 Z-Order 快照）。</summary>
    public AboveService Above { get; } = new();

    /// <summary>被置顶窗口的 WinEvent 跟踪器。</summary>
    public PinnedWindowTracker Tracker { get; } = new();

    /// <summary>外接窗口焦点观察者：决定热键作用于哪个窗口。</summary>
    public ForegroundWatcher ForegroundWatcher { get; } = new();

    /// <summary>宿主窗口消息分发器（托盘与热键共用）。</summary>
    public WindowMessageSource MessageSource { get; } = new();

    /// <summary>两阶段窗口选取（托盘左键）。</summary>
    public WindowPickerService WindowPicker => _windowPicker;

    /// <summary>全局热键服务。</summary>
    public HotKeyService HotKey { get; }

    /// <summary>边框覆盖层管理。</summary>
    public OverlayManager Overlays { get; }

    public SettingsService SettingsStore { get; } = new();

    /// <summary>开机自启动服务。</summary>
    public StartupService Startup { get; } = new();

    public AppSettings Settings { get; }

    /// <summary>宿主主窗口句柄（托盘图标与全局热键挂载点），启动后可用。</summary>
    public nint HostWindow { get; private set; }

    /// <summary>应用图标文件路径（窗口图标与托盘图标共用）。</summary>
    public static string IconPath => Path.Combine(AppContext.BaseDirectory, "Assets", "Logo.ico");

    /// <summary>读取当前用户主题强调色（#RRGGBB）。</summary>
    private static readonly UISettings AccentSettings = new();
    private static string _accentHex = ReadAccentColor();

    static App()
        => AccentSettings.ColorValuesChanged += (_, _) => _accentHex = ReadAccentColor();

    public static string GetSystemAccentHex() => _accentHex;

    private static string ReadAccentColor()
    {
        try
        {
            var color = AccentSettings.GetColorValue(UIColorType.Accent);
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }
        catch
        {
            return "#0078D4";
        }
    }

    /// <summary>颜色模式为系统默认时，同步实际边框颜色。</summary>
    public void RefreshSystemAccentColor()
    {
        if (Settings.BorderColorMode == AppSettings.BorderColorModeSystem)
        {
            Settings.BorderColorHex = GetSystemAccentHex();
        }
    }

    public App()
    {
        InitializeComponent();

        // 服务必须先于任何 UI 创建：控件初始化事件可能被延后触发并回调到设置处理器。
        Settings = SettingsStore.Load();
        RefreshSystemAccentColor();
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        HotKey = new HotKeyService(MessageSource);
        HotKey.Activated += OnHotKeyActivated;
        Above.WindowPinned += OnAbovePinnedSound;
        Above.WindowUnpinned += OnAboveUnpinnedSound;
        Overlays = new OverlayManager(Above, Tracker, Settings, _dispatcherQueue);
        Overlays.Initialize();
        _systemMenu = new SystemMenuService(Above);
        _systemMenu.ToggleRequested += OnSystemMenuToggleRequested;
        _trayIcon = new TrayIconService(MessageSource);
        _windowPicker = new WindowPickerService();
        _windowPicker.CandidateChanged += OnPickerCandidateChanged;
        _windowPicker.Picked += OnWindowPicked;

        ForegroundWatcher.Start();
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.AppWindow.Closing += OnAppWindowClosing;
        _window.Activate();

        HostWindow = WindowNative.GetWindowHandle(_window);
        MessageSource.Attach(HostWindow);

        _trayIcon.Clicked += (_, _) => ShowHostWindow();
        _trayIcon.OpenSettingsRequested += (_, _) => ShowHostWindow();
        _trayIcon.PickWindowRequested += (_, _) => StartWindowPicking();
        _trayIcon.UnpinAllRequested += (_, _) => Above.UnpinAll();
        _trayIcon.ExitRequested += (_, _) => Shutdown();

        _trayIcon.Attach(HostWindow, "WinAbove", IconPath);

        ApplyHotKeyRegistration();
        ApplySystemMenuRegistration();
    }

    /// <summary>标题栏关闭按钮：隐藏到托盘，真正退出只由托盘菜单触发。</summary>
    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_shuttingDown)
        {
            return;
        }

        args.Cancel = true;
        sender.Hide();
    }

    /// <summary>退出前解除所有置顶并释放托盘、钩子与消息子类化。</summary>
    public void Shutdown()
    {
        if (_shuttingDown)
        {
            return;
        }

        _shuttingDown = true;
        if (_windowPicker.IsPicking)
        {
            _windowPicker.Cancel();
        }

        Overlays.HidePreview();
        Above.UnpinAll();
        _systemMenu.Dispose();
        ForegroundWatcher.Stop();
        _trayIcon.Dispose();
        MessageSource.Dispose();
        Exit();
    }

    /// <summary>按设置注册 / 注销全局热键，返回是否注册成功（false 多为被占用）。</summary>
    public bool ApplyHotKeyRegistration()
        => HotKey.Register(HostWindow, (uint)(Settings.HotKeyModifiers | User32.MOD_NOREPEAT), Settings.HotKeyVirtualKey);

    /// <summary>按设置启用 / 禁用标题栏右键菜单中的“置顶”。</summary>
    public void ApplySystemMenuRegistration()
    {
        _systemMenu.SetEnabled(Settings.ShowInSystemMenu);
    }

    /// <summary>系统菜单点击：切换对应窗口的置顶状态。</summary>
    private void OnSystemMenuToggleRequested(nint window)
    {
        if (IsActivationBlockedByGameMode() || !WindowFilter.IsPinnable(window))
        {
            return;
        }

        Above.Toggle(window);
    }

    /// <summary>从系统读取开机自启动真实状态并同步设置。</summary>
    public async Task<bool> RefreshStartupSettingAsync()
    {
        bool enabled = await Startup.GetEnabledAsync();
        Settings.StartOnStartup = enabled;
        SettingsStore.Save(Settings);
        return enabled;
    }

    /// <summary>设置开机自启动，返回系统最终状态。</summary>
    public async Task<bool> SetStartupEnabledAsync(bool enable)
    {
        bool applied = await Startup.SetEnabledAsync(enable);
        Settings.StartOnStartup = applied;
        SettingsStore.Save(Settings);
        return applied;
    }

    /// <summary>游戏模式下是否禁止激活置顶操作。</summary>
    private bool IsActivationBlockedByGameMode()
        => Settings.BlockInGameMode && GameModeService.IsActive();

    /// <summary>置顶「上一个活动窗口」（不是 WinAbove 自身）。</summary>
    public void ToggleLastActiveWindow()
    {
        if (IsActivationBlockedByGameMode())
        {
            return;
        }

        nint target = ForegroundWatcher.GetTarget();
        if (target != 0)
        {
            Above.Toggle(target);
        }
    }

    /// <summary>托盘菜单：进入屏幕拾取模式，由用户点击目标窗口。</summary>
    private void StartWindowPicking()
    {
        if (IsActivationBlockedByGameMode())
        {
            return;
        }

        if (!_windowPicker.IsPicking)
        {
            _windowPicker.Start();
        }
    }

    private void ShowHostWindow()
    {
        if (_window is null)
        {
            return;
        }

        if (!_window.AppWindow.IsVisible)
        {
            _window.AppWindow.Show();
        }

        User32.SetForegroundWindow(HostWindow);
    }

    private void OnHotKeyActivated() => ToggleLastActiveWindow();

    private void OnAbovePinnedSound(nint window)
    {
        if (Settings.PlaySoundOnPin)
        {
            User32.MessageBeep(0x40);
        }
    }

    private void OnAboveUnpinnedSound(nint window)
    {
        if (Settings.PlaySoundOnPin)
        {
            User32.MessageBeep(0x30);
        }
    }

    private void OnWindowPicked(nint window)
    {
        if (!IsActivationBlockedByGameMode())
        {
            Above.Pin(window);
        }
    }

    private void OnPickerCandidateChanged(nint candidate)
        => _dispatcherQueue.TryEnqueue(() => Overlays.ShowPreview(candidate));
}
