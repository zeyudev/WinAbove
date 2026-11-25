using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.UI.Dispatching;
using WinAbove.Core.Models;
using WinAbove.Core.Services;

namespace WinAbove;

/// <summary>
/// 把置顶状态映射为「每窗口一个」的 Win32 边框覆盖层，并跟随窗口移动/销毁；
/// 同时负责选取阶段的预览边框。WinEvent 回调先合并到 UI 线程再更新覆盖层。
/// </summary>
public sealed class OverlayManager
{
    private readonly AboveService _Above;
    private readonly PinnedWindowTracker _tracker;
    private readonly AppSettings _settings;
    private readonly DispatcherQueue _dispatcher;
    private readonly HashSet<nint> _pendingRefresh = [];
    private readonly Dictionary<nint, BorderOverlayService> _overlays = [];
    private BorderOverlayService? _preview;

    public OverlayManager(AboveService Above, PinnedWindowTracker tracker, AppSettings settings, DispatcherQueue dispatcher)
    {
        _Above = Above;
        _tracker = tracker;
        _settings = settings;
        _dispatcher = dispatcher;
    }

    /// <summary>订阅事件；须在 UI 线程调用（WinEvent 钩子要求宿主线程有消息循环）。</summary>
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
    }

    public void HidePreview()
    {
        if (_preview is null)
        {
            return;
        }

        _preview.Close();
        _preview = null;
    }

    private void OnWindowPinned(nint window)
    {
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinAbove", "border-debug.log");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + $" OnWindowPinned=0x{window:X} borderEnabled={_settings.BorderEnabled}{Environment.NewLine}");
        }
        catch
        {
        }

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
        }
    }

    private void OnWindowChangedFromHook(nint window)
    {
        if (_dispatcher.HasThreadAccess)
        {
            RefreshOverlay(window);
            return;
        }

        lock (_pendingRefresh)
        {
            if (!_pendingRefresh.Add(window))
            {
                return; // 已有待处理刷新，丢弃高频重复事件
            }
        }

        _dispatcher.TryEnqueue(() =>
        {
            lock (_pendingRefresh)
            {
                _pendingRefresh.Remove(window);
            }

            RefreshOverlay(window);
        });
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
