using System;
using System.Threading;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public sealed class ForegroundWatcher
{
    private const int PollIntervalMs = 200;

    private readonly Lock _sync = new();
    private nint _lastExternalWindow;
    private Timer? _timer;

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

    public nint GetTarget()
    {
        nint foreground = WindowFilter.GetRootWindow(User32.GetForegroundWindow());
        return WindowFilter.IsPinnable(foreground) ? foreground : LastExternalWindow;
    }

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
