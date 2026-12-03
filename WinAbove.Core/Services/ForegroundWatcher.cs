using System;
using System.Threading;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 跟踪前台窗口，记住最后一个「非本进程」的可置顶窗口。
/// 热键 / 按钮触发时若 WinAbove 自身正获得焦点，就用它作为目标。
/// 使用低频轮询而不是全局 WinEvent 钩子，避免高频系统事件拖慢 UI 线程。
/// </summary>
public sealed class ForegroundWatcher
{
    private const int PollIntervalMs = 200;

    private readonly object _sync = new();
    private nint _lastExternalWindow;
    private Timer? _timer;

    /// <summary>最后一个可置顶的外部窗口句柄。</summary>
    public nint LastExternalWindow
    {
        get
        {
            lock (_sync)
            {
                return _lastExternalWindow;
            }
        }
    }

    /// <summary>当前应作用的窗口：前台窗口可用则用它，否则退回最后的外部窗口。</summary>
    public nint GetTarget()
    {
        nint foreground = WindowFilter.GetRootWindow(User32.GetForegroundWindow());
        return WindowFilter.IsPinnable(foreground) ? foreground : LastExternalWindow;
    }

    /// <summary>开始跟踪。</summary>
    public void Start()
    {
        if (_timer is not null)
        {
            return;
        }

        UpdateLastExternalWindow();
        _timer = new Timer(_ => UpdateLastExternalWindow(), null, PollIntervalMs, PollIntervalMs);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void UpdateLastExternalWindow()
    {
        nint root = WindowFilter.GetRootWindow(User32.GetForegroundWindow());
        if (!WindowFilter.IsPinnable(root))
        {
            return;
        }

        lock (_sync)
        {
            _lastExternalWindow = root;
        }
    }
}
