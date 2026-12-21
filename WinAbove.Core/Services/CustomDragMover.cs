using System;
using System.Threading;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public sealed class CustomDragMover
{
    private const int PollIntervalMs = 4;

    private const int ButtonProbeLimit = 16;

    private readonly ManualResetEventSlim _stopSignal = new(false);
    private nint _hwnd;
    private int _offsetX;
    private int _offsetY;
    private bool _watchButton;
    private int _runId;
    private int _lastX = int.MinValue;
    private int _lastY = int.MinValue;

    public event Action? Released;

    public void Begin(nint hwnd, int offsetX, int offsetY, bool watchButton)
    {
        End();

        _hwnd = hwnd;
        _offsetX = offsetX;
        _offsetY = offsetY;
        _watchButton = watchButton;
        _lastX = int.MinValue;
        _lastY = int.MinValue;
        _stopSignal.Reset();
        int runId = ++_runId;
        new Thread(() => Run(runId)) { IsBackground = true, Name = "WinAbove.DragMover" }.Start();
    }

    public void End()
    {
        _runId++;
        _stopSignal.Set();
    }

    private void Run(int runId)
    {
        bool watchButton = _watchButton;
        bool buttonSeenDown = false;
        int probeMisses = 0;

        while (Volatile.Read(ref _runId) == runId)
        {
            if (_stopSignal.Wait(PollIntervalMs))
            {
                return;
            }

            if (watchButton)
            {
                if ((User32.GetAsyncKeyState(User32.VK_LBUTTON) & 0x8000) != 0)
                {
                    buttonSeenDown = true;
                }
                else if (buttonSeenDown)
                {
                    Released?.Invoke();
                    return;
                }
                else if (++probeMisses >= ButtonProbeLimit)
                {
                    watchButton = false;
                }
            }

            if (!User32.GetCursorPos(out POINT cursor))
            {
                continue;
            }

            int x = cursor.X - _offsetX;
            int y = cursor.Y - _offsetY;
            if (x == _lastX && y == _lastY)
            {
                continue;
            }

            _lastX = x;
            _lastY = y;
            User32.SetWindowPos(_hwnd, 0, x, y, 0, 0, User32.DragMoveFlags);

            // 与合成器同步：位置变更在下一个显示帧落地，线程也因此自然按刷新率节流，
            // 不会以数百 Hz 向 UI 线程反复投递位置变更、和 XAML 渲染抢同一根线程。
            DwmApi.DwmFlush();
        }
    }
}