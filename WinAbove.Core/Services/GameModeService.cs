using WinAbove.Core.Interop;

namespace WinAbove.Core.Services;

public static class GameModeService
{
    public static bool IsActive()
    {
        int hr = Shell32.SHQueryUserNotificationState(out int state);
        return hr == 0 && state == Shell32.QUNS_RUNNING_D3D_FULL_SCREEN;
    }
}
