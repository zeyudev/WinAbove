using System;
using System.Runtime.InteropServices;
using System.Threading;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 屏幕窗口拾取：进入拾取态后鼠标变十字，移动时通过预览高亮候选窗口，
/// 在任意窗口上左键确认、右键取消。必须在带消息循环的线程上 Start/Cancel/Confirm。
/// </summary>
public sealed class WindowPickerService
{
    private const int PollIntervalMs = 80;

    private static readonly User32.LowLevelMouseProc MouseHookProc = OnLowLevelMouse;
    private static readonly nint CrossCursor = User32.LoadCursor(0, User32.IDC_CROSS);
    private static WindowPickerService? _active;
    private static nint _mouseHook;
    private static nint _savedCursor;

    private Timer? _pollingTimer;
    private long _acceptMouseAfter;

    /// <summary>候选窗口变化（0 表示无候选，应清除预览）。</summary>
    public event Action<nint>? CandidateChanged;

    /// <summary>确认选中的窗口。</summary>
    public event Action<nint>? Picked;

    /// <summary>当前候选窗口句柄。</summary>
    public nint Candidate { get; private set; }

    /// <summary>是否处于拾取态。</summary>
    public bool IsPicking { get; private set; }

    /// <summary>进入拾取态，开始跟随鼠标候选。</summary>
    public void Start()
    {
        if (IsPicking)
        {
            return;
        }

        _active = this;
        IsPicking = true;
        _acceptMouseAfter = Environment.TickCount64 + 250;
        _mouseHook = User32.SetWindowsHookEx(
            User32.WH_MOUSE_LL,
            Marshal.GetFunctionPointerForDelegate(MouseHookProc),
            User32.GetModuleHandle(0),
            0);

        // 只改当前线程的十字光标，不替换系统光标资源，避免结束后光标变模糊。
        CURSORINFO cursorInfo = new() { cbSize = (uint)Marshal.SizeOf<CURSORINFO>() };
        if (User32.GetCursorInfo(ref cursorInfo))
        {
            _savedCursor = cursorInfo.hCursor;
        }

        User32.SetCursor(CrossCursor);
        _pollingTimer = new Timer(_ => RefreshCandidate(), null, 0, PollIntervalMs);
    }

    /// <summary>放弃拾取。</summary>
    public void Cancel() => Stop();

    /// <summary>确认当前候选窗口；无候选时等同于放弃。</summary>
    public void Confirm()
    {
        RefreshCandidate();
        nint picked = Candidate;
        Stop();

        if (picked != 0)
        {
            Picked?.Invoke(picked);
        }
    }

    private void Stop()
    {
        IsPicking = false;
        DisposeTimer();
        if (_mouseHook != 0)
        {
            User32.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = 0;
        }

        if (ReferenceEquals(_active, this))
        {
            _active = null;
        }

        UpdateCandidate(0);
        User32.SetCursor(_savedCursor != 0 ? _savedCursor : User32.LoadCursor(0, User32.OCR_NORMAL));
        _savedCursor = 0;
    }

    private void RefreshCandidate()
    {
        if (!IsPicking)
        {
            return;
        }

        // 光标只在轮询里重新断言；不要在每个低级鼠标消息里 SetCursor，
        // 否则拖动窗口时全局钩子会把所有鼠标事件拖到 UI 线程并造成明显延迟。
        User32.SetCursor(CrossCursor);
        if (!User32.GetCursorPos(out POINT cursor))
        {
            UpdateCandidate(0);
            return;
        }

        nint root = WindowFilter.GetRootWindow(User32.WindowFromPoint(cursor));
        UpdateCandidate(WindowFilter.IsPinnable(root) ? root : 0);
    }

    private void UpdateCandidate(nint candidate)
    {
        if (candidate == Candidate)
        {
            return;
        }

        Candidate = candidate;
        CandidateChanged?.Invoke(candidate);
    }

    private void DisposeTimer()
    {
        _pollingTimer?.Dispose();
        _pollingTimer = null;
    }

    private static nint OnLowLevelMouse(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= User32.HC_ACTION && _active is { IsPicking: true } picker)
        {
            switch ((int)wParam)
            {
                case User32.WM_LBUTTONDOWN:
                    if (Environment.TickCount64 < picker._acceptMouseAfter)
                    {
                        break; // 菜单项点击的尾随消息，不能当作拾取确认
                    }

                    picker.Confirm();
                    return 1;
                case User32.WM_RBUTTONDOWN:
                    picker.Cancel();
                    return 1;
            }
        }

        return User32.CallNextHookEx(0, nCode, wParam, lParam);
    }
}
