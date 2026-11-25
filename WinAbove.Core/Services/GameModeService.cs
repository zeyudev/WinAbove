using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

/// <summary>
/// 检测 Windows 是否处于全屏 D3D 游戏模式（与 PowerToys AlwaysOnTop 的检测方式一致）。
/// </summary>
public static class GameModeService
{
    /// <summary>当前是否正在运行全屏 D3D 游戏。</summary>
    public static bool IsActive()
    {
        int hr = Shell32.SHQueryUserNotificationState(out int state);
        return hr == 0 && state == Shell32.QUNS_RUNNING_D3D_FULL_SCREEN;
    }
}
