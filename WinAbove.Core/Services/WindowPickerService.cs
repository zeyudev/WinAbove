using System;
using System.Runtime.InteropServices;
using System.Threading;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public sealed class WindowPickerService : IDisposable
{
    private const int PollIntervalMs = 80;

    // 拾取期间把全系统游标统一替换为十字：目标窗口会在 WM_SETCURSOR 里设置自己的
    // I-beam/手型等形状，仅在 WinAbove 线程调用 SetCursor 压不过它，必须替换系统游标。
    private static readonly uint[] ReplacedCursorIds =
    [
        User32.OCR_NORMAL,
        User32.OCR_IBEAM,
        User32.OCR_WAIT,
        User32.OCR_CROSS,
        User32.OCR_UP,
        User32.OCR_SIZENWSE,
        User32.OCR_SIZENESW,
        User32.OCR_SIZEWE,
        User32.OCR_SIZENS,
        User32.OCR_SIZEALL,
        User32.OCR_NO,
        User32.OCR_HAND,
        User32.OCR_APPSTARTING,
    ];

    private static readonly User32.LowLevelMouseProc MouseHookProc = OnLowLevelMouse;
    private static readonly nint CrossCursor = User32.LoadCursor(0, User32.IDC_CROSS);
    private static WindowPickerService? _active;
    private static nint _mouseHook;
    private static readonly List<nint> SavedSystemCursors = [];
    private static bool _systemCursorReplaced;

    private readonly Action<Action> _post;
    private readonly PickerHintWindow _hint = new();
    private Timer? _pollingTimer;
    private long _acceptMouseAfter;
    private bool _stopRequested;

    public WindowPickerService(Action<Action> post) => _post = post;

    public event Action<nint>? CandidateChanged;

    public event Action<nint>? Picked;

    public nint Candidate { get; private set; }

    public bool IsPicking { get; private set; }

    public void Start()
    {
        if (IsPicking)
        {
            return;
        }

        _active = this;
        IsPicking = true;
        _stopRequested = false;
        _acceptMouseAfter = Environment.TickCount64 + 250;
        InputHookThread.Invoke(() => _mouseHook = User32.SetWindowsHookEx(
            User32.WH_MOUSE_LL,
            Marshal.GetFunctionPointerForDelegate(MouseHookProc),
            User32.GetModuleHandle(0),
            0));

        ReplaceSystemCursors();
        _hint.Show(LocalizationService.Current.GetString("PickHint"));
        _pollingTimer = new Timer(_ => RefreshCandidate(), null, 0, PollIntervalMs);
    }

    public void Cancel() => Stop();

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
        InputHookThread.Invoke(() =>
        {
            if (_mouseHook != 0)
            {
                User32.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = 0;
            }
        });

        if (ReferenceEquals(_active, this))
        {
            _active = null;
        }

        UpdateCandidate(0);
        _hint.Hide();
        RestoreSystemCursors();
    }

    private static void ReplaceSystemCursors()
    {
        if (_systemCursorReplaced)
        {
            return;
        }

        foreach (uint id in ReplacedCursorIds)
        {
            nint original = User32.LoadCursor(0, (nint)id);
            nint saved = original == 0 ? 0 : User32.CopyCursor(original, User32.IMAGE_CURSOR, 0, 0, User32.LR_COPYRETURNORG);
            SavedSystemCursors.Add(saved);

            nint crossCopy = User32.CopyCursor(CrossCursor, User32.IMAGE_CURSOR, 0, 0, User32.LR_COPYRETURNORG);
            if (crossCopy != 0)
            {
                // 成功时 SetSystemCursor 会销毁 crossCopy，无需手动释放。
                User32.SetSystemCursor(crossCopy, id);
            }
        }

        _systemCursorReplaced = true;
    }

    private static void RestoreSystemCursors()
    {
        if (!_systemCursorReplaced)
        {
            return;
        }

        for (int i = 0; i < ReplacedCursorIds.Length; i++)
        {
            nint saved = SavedSystemCursors[i];
            if (saved == 0)
            {
                continue;
            }

            nint copy = User32.CopyCursor(saved, User32.IMAGE_CURSOR, 0, 0, User32.LR_COPYRETURNORG);
            if (copy != 0)
            {
                // 成功时 SetSystemCursor 会销毁 copy。
                User32.SetSystemCursor(copy, ReplacedCursorIds[i]);
            }

            User32.DestroyCursor(saved);
        }

        SavedSystemCursors.Clear();
        _systemCursorReplaced = false;
    }

    private void RefreshCandidate()
    {
        if (!IsPicking)
        {
            return;
        }

        if (!User32.GetCursorPos(out POINT cursor))
        {
            UpdateCandidate(0);
            return;
        }

        _hint.Move(cursor.X, cursor.Y);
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

    /// <summary>
    /// 停止拾取必须离开钩子回调再执行：在低级鼠标钩子过程内部调用 UnhookWindowsHookEx
    /// 会卸载失败，此后全系统鼠标事件都会继续绕进本进程 UI 线程，拖动窗口明显延迟。
    /// </summary>
    private void RequestStop(bool confirm)
    {
        if (_stopRequested)
        {
            return;
        }

        _stopRequested = true;
        _post(() =>
        {
            if (confirm)
            {
                Confirm();
            }
            else
            {
                Cancel();
            }
        });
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

                    picker.RequestStop(confirm: true);
                    return 1;
                case User32.WM_RBUTTONDOWN:
                    picker.RequestStop(confirm: false);
                    return 1;
            }
        }

        return User32.CallNextHookEx(0, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (IsPicking)
        {
            Stop();
        }

        _hint.Dispose();
    }
}
