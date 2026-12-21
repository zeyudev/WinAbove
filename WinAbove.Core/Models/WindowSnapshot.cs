namespace WinAbove.Core.Models;

public sealed record WindowSnapshot(nint WindowHandle, nint PreviousWindow);
