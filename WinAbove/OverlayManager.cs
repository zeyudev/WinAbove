using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.UI.Dispatching;
using WinAbove.Core.Models;
using WinAbove.Core.Services;

namespace WinAbove;

public sealed class OverlayManager
{
    private readonly AboveService _Above;
    private readonly PinnedWindowTracker _tracker;
    private readonly AppSettings _settings;
    private readonly DispatcherQueue _dispatcher;
    private readonly HashSet<nint> _pendingRefresh = [];
    private readonly Lock _pendingRefreshLock = new();
    private readonly Dictionary<nint, BorderOverlayService> _overlays = [];
    private readonly DispatcherQueueTimer _refreshTimer;
    private readonly DispatcherQueueTimer _followTimer;
    private readonly DispatcherQueueTimer _reconcileTimer;
    private BorderOverlayService? _preview;
    private bool _suspended;

    public OverlayManager(AboveService Above, PinnedWindowTracker tracker, AppSettings settings, DispatcherQueue dispatcher)
    {
        _Above = Above;
        _tracker = tracker;
        _settings = settings;
        _dispatcher = dispatcher;
        _refreshTimer = dispatcher.CreateTimer();
        _refreshTimer.Interval = TimeSpan.FromMilliseconds(16);
        _refreshTimer.IsRepeating = false;
        _refreshTimer.Tick += OnRefreshTimerTick;
        _followTimer = dispatcher.CreateTimer();
        _followTimer.Interval = TimeSpan.FromMilliseconds(100);
        _followTimer.IsRepeating = true;
        _followTimer.Tick += OnFollowTimerTick;
        _reconcileTimer = dispatcher.CreateTimer();
        _reconcileTimer.Interval = TimeSpan.FromMilliseconds(500);
        _reconcileTimer.IsRepeating = true;
        _reconcileTimer.Tick += OnReconcileTimerTick;
    }

    /// <summary>
    /// 预览边框需要按光标跟随（100ms），已置顶窗口由 WinEvent 驱动、这里只做低频兜底（500ms），
    /// 避免稳态下每 100ms 就让 UI 线程做一次跨窗口查询。
    /// </summary>
    private void UpdateTrackTimers()
    {
        SetTimerRunning(_followTimer, !_suspended && _preview is not null);
        SetTimerRunning(_reconcileTimer, !_suspended && _overlays.Count > 0);
    }

    /// <summary>
    /// 宿主窗口进入 / 退出拖动（缩放）会话。会话期间 UI 线程每收到一次鼠标移动就要重定位窗口，
    /// 任何跨窗口查询或分层窗口重定位都会推迟这次重定位；因此整段挂起跟随与兜底刷新，
    /// 结束后再全量校正一次位置。
    /// </summary>
    public void SetSuspended(bool suspended)
    {
        if (_suspended == suspended)
        {
            return;
        }

        _suspended = suspended;
        if (suspended)
        {
            _followTimer.Stop();
            _reconcileTimer.Stop();
            _refreshTimer.Stop();
            return;
        }

        UpdateTrackTimers();
        RefreshTrackedOverlays();
        _preview?.Refresh();
    }

    private static void SetTimerRunning(DispatcherQueueTimer timer, bool running)
    {
        if (running == timer.IsRunning)
        {
            return;
        }

        if (running)
        {
            timer.Start();
        }
        else
        {
            timer.Stop();
        }
    }

    public void Initialize()
    {
        _Above.WindowPinned += OnWindowPinned;
        _Above.WindowUnpinned += OnWindowUnpinned;
        _tracker.WindowChanged += OnWindowChangedFromHook;
        _tracker.WindowClosed += OnWindowClosedFromHook;
    }

    public void ApplySettings()
    {
        ResolveBorderColor();
        foreach (BorderOverlayService overlay in _overlays.Values)
        {
            overlay.ApplyStyle(_settings);
            if (_settings.BorderEnabled)
            {
                overlay.Refresh();
            }
            else
            {
                overlay.Hide();
            }
        }

        if (_preview is not null)
        {
            _preview.ApplyPreviewStyle(_settings);
            _preview.Refresh();
        }
    }

    public void ShowPreview(nint candidate)
    {
        if (candidate == 0 || !_settings.BorderEnabled)
        {
            HidePreview();
            return;
        }

        if (_overlays.ContainsKey(candidate))
        {
            HidePreview();
            return;
        }

        ResolveBorderColor();
        _preview ??= new BorderOverlayService();
        _preview.ApplyPreviewStyle(_settings);
        _preview.Attach(candidate);
        UpdateTrackTimers();
    }

    public void HidePreview()
    {
        if (_preview is null)
        {
            return;
        }

        _preview.Close();
        _preview = null;
        UpdateTrackTimers();
    }

    private void OnWindowPinned(nint window)
    {
        ResolveBorderColor();
        _tracker.Track(window);
        BorderOverlayService overlay = new();
        overlay.ApplyStyle(_settings);
        overlay.Attach(window);
        if (!_settings.BorderEnabled)
        {
            overlay.Hide();
        }

        _overlays[window] = overlay;
        UpdateTrackTimers();
    }

    private void ResolveBorderColor()
    {
        if (_settings.BorderColorMode == AppSettings.BorderColorModeSystem)
        {
            _settings.BorderColorHex = App.GetSystemAccentHex();
        }
    }

    private void OnWindowUnpinned(nint window)
    {
        _tracker.Untrack(window);
        if (_overlays.Remove(window, out BorderOverlayService? overlay))
        {
            overlay.Close();
            UpdateTrackTimers();
        }
    }

    private void OnWindowChangedFromHook(nint window)
    {
        if (_suspended)
        {
            // 会话结束后 SetSuspended(false) 会对所有已置顶窗口做一次全量校正，这里不必排队。
            return;
        }

        lock (_pendingRefreshLock)
        {
            _pendingRefresh.Add(window);
        }

        // DispatcherQueueTimer 是 WinRT 对象，有线程亲和性：从 WinEvent 钩子线程
        // 调用 IsRunning/Start 会抛 RPC_E_WRONG_THREAD 并被回调边界吞掉，导致刷新从不启动，
        // 边框只能靠 500ms 兜底 timer 更新，甩动时严重滞后。必须封送回 UI 线程再操作 timer。
        if (_dispatcher.HasThreadAccess)
        {
            StartRefreshTimer();
        }
        else
        {
            _dispatcher.TryEnqueue(StartRefreshTimer);
        }
    }

    private void StartRefreshTimer()
    {
        if (!_refreshTimer.IsRunning)
        {
            _refreshTimer.Start();
        }
    }

    private void OnRefreshTimerTick(DispatcherQueueTimer timer, object args)
    {
        timer.Stop();
        nint[] windows;
        lock (_pendingRefreshLock)
        {
            windows = [.. _pendingRefresh];
            _pendingRefresh.Clear();
        }

        foreach (nint window in windows)
        {
            RefreshOverlay(window);
        }
    }

    private void OnFollowTimerTick(DispatcherQueueTimer timer, object args)
    {
        _preview?.Refresh();
    }

    private void OnReconcileTimerTick(DispatcherQueueTimer timer, object args) => RefreshTrackedOverlays();

    private void RefreshTrackedOverlays()
    {
        foreach (nint window in _overlays.Keys)
        {
            RefreshOverlay(window);
        }
    }

    private void OnWindowClosedFromHook(nint window)
    {
        if (_dispatcher.HasThreadAccess)
        {
            OnWindowClosed(window);
            return;
        }

        _dispatcher.TryEnqueue(() => OnWindowClosed(window));
    }

    private void RefreshOverlay(nint window)
    {
        if (_settings.BorderEnabled && _overlays.TryGetValue(window, out BorderOverlayService? overlay))
        {
            overlay.Refresh();
        }
    }

    private void OnWindowClosed(nint window)
    {
        // 目标窗口被外部关闭：清理置顶状态，联动关闭覆盖层。
        _Above.Unpin(window);
    }
}
