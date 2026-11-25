namespace WinAbove.Core.Models;

/// <summary>被置顶窗口的快照，保存原始 Z-Order 信息以便取消置顶时还原。</summary>
/// <param name="WindowHandle">目标窗口句柄。</param>
/// <param name="PreviousWindow">置顶前的前序兄弟窗口句柄（GW_HWNDPREV），0 表示当时位于最顶层。</param>
public sealed record WindowSnapshot(nint WindowHandle, nint PreviousWindow);
