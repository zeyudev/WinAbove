using System.Threading.Tasks;
using Windows.ApplicationModel;

namespace WinAbove.Core.Services;

/// <summary>
/// 开机自启动（MSIX startupTask）：读取/请求启用/禁用系统的登录启动任务。
/// </summary>
public sealed class StartupService
{
    private const string TaskId = "WinAboveStartup";

    /// <summary>当前是否已启用开机自启动。</summary>
    public async Task<bool> GetEnabledAsync()
    {
        try
        {
            StartupTask task = await StartupTask.GetAsync(TaskId);
            return task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>启用或禁用开机自启动，返回最终的启用状态。</summary>
    public async Task<bool> SetEnabledAsync(bool enable)
    {
        try
        {
            StartupTask task = await StartupTask.GetAsync(TaskId);
            StartupTaskState state = task.State;
            if (enable)
            {
                if (state == StartupTaskState.Disabled)
                {
                    state = await task.RequestEnableAsync();
                }

                return state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
            }

            if (state == StartupTaskState.Enabled)
            {
                task.Disable();
            }

            // Disable() 是同步操作；返回的是最终是否仍启用，而不是操作是否成功。
            return state == StartupTaskState.EnabledByPolicy;
        }
        catch
        {
            return !enable;
        }
    }
}
