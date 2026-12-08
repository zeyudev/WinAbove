using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.UI.Dispatching;
using WinAbove.Core.Models;
using WinAbove.Core.Services;

namespace WinAbove;

/// <summary>
/// 把置顶状态映射为「每窗口一个」的 Win32 边框覆盖层，并跟随窗口移动/销毁；
/// 同时负责选取阶段的预览边框。窗口跟踪事件合并到 UI 线程后再刷新覆盖层。
/// </summary>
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
    private readonly DispatcherQueueTimer _pollTimer;
    private BorderOverlayService? _preview;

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
        _pollTimer = dispatcher.CreateTimer();
        _pollTimer.Interval = TimeSpan.FromMilliseconds(100);
        _pollTimer.IsRepeating = true;
        _pollTimer.Tick += OnPollTimerTick;
    }

    private void UpdatePollTimer()
    {
        if (_overlays.Count > 0 || _preview is not null)
        {
            if (!_pollTimer.IsRunning)
            {
                _pollTimer.Start();
            }
        }
        else if (_pollTimer.IsRunning)
        {
            _pollTimer.Stop();
        }
    }

    /// <summary>订阅置顶状态事件；须在 UI 线程调用。</summary>
    public void Initialize()
    {
        _Above.WindowPinned += OnWindowPinned;
        _Above.WindowUnpinned += OnWindowUnpinned;
        _tracker.WindowChanged += OnWindowChangedFromHook;
        _tracker.WindowClosed += OnWindowClosedFromHook;
    }

    /// <summary>设置变化后刷新所有边框与预览。</summary>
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

    /// <summary>把预览边框移到候选窗口；0 表示清除预览。</summary>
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
        UpdatePollTimer();
    }

    public void HidePreview()
    {
        if (_preview is null)
        {
            return;
        }

        _preview.Close();
        _preview = null;
        UpdatePollTimer();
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
        UpdatePollTimer();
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
            UpdatePollTimer();
        }
    }

    private void OnWindowChangedFromHook(nint window)
    {
        if (_dispatcher.HasThreadAccess)
        {
            RefreshOverlay(window);
            return;
        }

        lock (_pendingRefreshLock)
        {
            _pendingRefresh.Add(window);
        }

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

    private void OnPollTimerTick(DispatcherQueueTimer timer, object args)
    {
        foreach (nint window in _overlays.Keys)
        {
            RefreshOverlay(window);
        }

        if (_preview is not null)
        {
            _preview.Refresh();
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
