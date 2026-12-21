using System;
using System.IO;
using System.Runtime.InteropServices;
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

public partial class App : Application
{
    private readonly TrayIconService _trayIcon;
    private readonly WindowPickerService _windowPicker;
    private readonly SystemMenuService _systemMenu;
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly CustomDragMover _dragMover = new();
    private Window? _window;
    private bool _shuttingDown;
    private bool _dragging;
    private int _dragOffsetX;
    private int _dragOffsetY;

    public AboveService Above { get; } = new();

    public PinnedWindowTracker Tracker { get; } = new();

    public ForegroundWatcher ForegroundWatcher { get; } = new();

    public WindowMessageSource MessageSource { get; } = new();

    public WindowPickerService WindowPicker => _windowPicker;

    public HotKeyService HotKey { get; }

    public OverlayManager Overlays { get; }

    public SettingsService SettingsStore { get; } = new();

    public StartupService Startup { get; } = new();

    public AppSettings Settings { get; }

    public nint HostWindow { get; private set; }

    public static string IconPath => Path.Combine(AppContext.BaseDirectory, "Assets", "Logo.ico");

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
        // 在任何 UI 与窗口菜单操作之前应用语言：既决定界面文本，也把 UI 线程语言
        // 设为对应值，使 GetSystemMenu 的标准项与之一致（不会插入项后由中文变英文）。
        LocalizationService.Current.Apply(Settings.Language);
        RefreshSystemAccentColor();
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        HotKey = new HotKeyService(MessageSource);
        HotKey.Activated += OnHotKeyActivated;
        Above.WindowPinned += OnAbovePinnedSound;
        Above.WindowUnpinned += OnAboveUnpinnedSound;
        Overlays = new OverlayManager(Above, Tracker, Settings, _dispatcherQueue);
        Overlays.Initialize();
        _systemMenu = new SystemMenuService(Above, action => _dispatcherQueue.TryEnqueue(() => action()));
        _systemMenu.ToggleRequested += OnSystemMenuToggleRequested;
        _trayIcon = new TrayIconService(MessageSource);
        _windowPicker = new WindowPickerService(action => _dispatcherQueue.TryEnqueue(() => action()));
        _windowPicker.CandidateChanged += OnPickerCandidateChanged;
        _windowPicker.Picked += OnWindowPicked;
        _dragMover.Released += () => _dispatcherQueue.TryEnqueue(EndCustomDrag);

        ForegroundWatcher.Start();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.AppWindow.Closing += OnAppWindowClosing;
        _window.Activate();

        HostWindow = WindowNative.GetWindowHandle(_window);
        int disableTransitions = 1;
        DwmApi.DwmSetWindowAttribute(
            HostWindow,
            DwmApi.DWMWA_TRANSITIONS_FORCEDISABLED,
            ref disableTransitions,
            sizeof(int));
        MessageSource.Attach(HostWindow);
        MessageSource.AddHandler(OnHostWindowMessage);

        _trayIcon.Clicked += (_, _) => ShowHostWindow();
        _trayIcon.OpenSettingsRequested += (_, _) => ShowHostWindow();
        _trayIcon.PickWindowRequested += (_, _) => StartWindowPicking();
        _trayIcon.UnpinAllRequested += (_, _) => Above.UnpinAll();
        _trayIcon.ExitRequested += (_, _) => Shutdown();

        _trayIcon.Attach(HostWindow, "WinAbove", IconPath);

        if (!ApplyHotKeyRegistration())
        {
            LocalizationService loc = LocalizationService.Current;
            _trayIcon.ShowBalloon(loc.GetString("HotKeyConflictTitle"), loc.GetString("HotKeyConflictBody"));
        }

        ApplySystemMenuRegistration();
    }

    /// <summary>
    /// 标题栏拖动不走系统模态移动循环，也不在 UI 线程里移动窗口：
    /// 位置更新交给 <see cref="CustomDragMover"/> 的专用线程，UI 线程只负责开始 / 结束与消息过滤。
    /// WinUI 分发指针输入或渲染一旦变慢，UI 线程上的任何一次 SetWindowPos 都会被推迟，
    /// 这正是拖动"跟手"与"不跟手"的分界线。
    /// </summary>
    private bool OnHostWindowMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == User32.WM_ENTERSIZEMOVE)
        {
            Overlays.SetSuspended(true);
            return false;
        }

        if (msg == User32.WM_EXITSIZEMOVE)
        {
            Overlays.SetSuspended(false);
            return false;
        }

        if ((msg == User32.WM_NCLBUTTONDOWN && wParam == User32.HTCAPTION) || msg == User32.WM_NCPOINTERDOWN)
        {
            // 新的按下意味着上一次拖动必然已结束；UI 线程若被占住过，结束通知可能还没排到，先兜底收尾。
            EndCustomDrag();
            return BeginCustomDrag(hwnd, pointer: msg == User32.WM_NCPOINTERDOWN);
        }

        if (!_dragging)
        {
            return false;
        }

        if (msg == User32.WM_WINDOWPOSCHANGING && lParam != 0)
        {
            // WinUI 会在位置变更里写回自己的坐标，这里统一按当前指针位置覆盖。
            if (User32.GetCursorPos(out POINT cursor))
            {
                WINDOWPOS position = Marshal.PtrToStructure<WINDOWPOS>(lParam);
                position.x = cursor.X - _dragOffsetX;
                position.y = cursor.Y - _dragOffsetY;
                Marshal.StructureToPtr(position, lParam, false);
            }

            return false;
        }

        if (msg is User32.WM_MOUSEMOVE or User32.WM_NCPOINTERUPDATE)
        {
            // 位置由拖动线程负责，这里吞掉消息，避免 WinUI 再按旧的指针路径处理一遍。
            return true;
        }

        if (msg is User32.WM_LBUTTONUP or User32.WM_NCPOINTERUP or User32.WM_CAPTURECHANGED)
        {
            EndCustomDrag();
            return msg != User32.WM_CAPTURECHANGED;
        }

        return false;
    }

    private bool BeginCustomDrag(nint hwnd, bool pointer)
    {
        if (User32.IsZoomed(hwnd)
            || !User32.GetCursorPos(out POINT cursor)
            || !User32.GetWindowRect(hwnd, out RECT window))
        {
            return false;
        }

        if (pointer
            && (cursor.Y - window.Top > User32.GetSystemMetrics(User32.SM_CYCAPTION) + 8
                || cursor.X > window.Right - 130))
        {
            return false;
        }

        _dragOffsetX = cursor.X - window.Left;
        _dragOffsetY = cursor.Y - window.Top;
        _dragging = true;
        Overlays.SetSuspended(true);
        User32.SetCapture(hwnd);
        _dragMover.Begin(hwnd, _dragOffsetX, _dragOffsetY, watchButton: !pointer);
        return true;
    }

    private void EndCustomDrag()
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        _dragMover.End();
        User32.ReleaseCapture();
        Overlays.SetSuspended(false);
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_shuttingDown)
        {
            return;
        }

        args.Cancel = true;
        sender.Hide();
    }

    public void Shutdown()
    {
        if (_shuttingDown)
        {
            return;
        }

        _shuttingDown = true;
        _windowPicker.Dispose();
        _dragMover.End();
        Overlays.HidePreview();
        Above.UnpinAll();
        _systemMenu.Dispose();
        ForegroundWatcher.Stop();
        _trayIcon.Dispose();
        MessageSource.Dispose();
        Exit();
    }

    public bool ApplyHotKeyRegistration()
        => HotKey.Register(HostWindow, (uint)(Settings.HotKeyModifiers | User32.MOD_NOREPEAT), Settings.HotKeyVirtualKey);

    public void ApplySystemMenuRegistration()
    {
        _systemMenu.SetEnabled(Settings.ShowInSystemMenu);
    }

    public event Action? LanguageApplied;

    /// <summary>应用语言设置：切换字符串、UI 线程语言，并通知界面刷新文本。</summary>
    public void ApplyLanguage()
    {
        LocalizationService.Current.Apply(Settings.Language);
        LanguageApplied?.Invoke();
    }

    private void OnSystemMenuToggleRequested(nint window)
    {
        if (IsActivationBlockedByGameMode() || !WindowFilter.IsPinnable(window))
        {
            return;
        }

        Above.Toggle(window);
    }

    public async Task<bool> RefreshStartupSettingAsync()
    {
        bool enabled = await Startup.GetEnabledAsync();
        Settings.StartOnStartup = enabled;
        SettingsStore.Save(Settings);
        return enabled;
    }

    public async Task<bool> SetStartupEnabledAsync(bool enable)
    {
        bool applied = await Startup.SetEnabledAsync(enable);
        Settings.StartOnStartup = applied;
        SettingsStore.Save(Settings);
        return applied;
    }

    private bool IsActivationBlockedByGameMode()
        => Settings.BlockInGameMode && GameModeService.IsActive();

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

        // AppWindow.Hide() 后仅 Show() 只恢复原生容器，XAML 内容不会重新挂载，
        // 表现为任务栏闪一下却打不开窗口。必须再调用 Window.Activate() 走 XAML 激活流程。
        if (!_window.AppWindow.IsVisible)
        {
            _window.AppWindow.Show();
        }

        _window.Activate();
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
