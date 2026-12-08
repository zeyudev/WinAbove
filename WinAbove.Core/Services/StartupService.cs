using System;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace WinAbove.Core.Services;

/// <summary>
/// 开机自启动：打包版使用 MSIX startupTask，免安装版使用当前用户的 Run 注册表项。
/// </summary>
public sealed class StartupService
{
    private const string TaskId = "WinAboveStartup";
    private const string RunValueName = "WinAbove";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static readonly bool IsPackaged = DetectPackaged();

    private static string ExePath => Environment.ProcessPath ?? string.Empty;

    private static bool DetectPackaged()
    {
        try
        {
            return Package.Current.Id.Name.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>当前是否已启用开机自启动。</summary>
    public async Task<bool> GetEnabledAsync()
    {
        if (!IsPackaged)
        {
            return GetRunKeyEnabled();
        }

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
        if (!IsPackaged)
        {
            return SetRunKeyEnabled(enable);
        }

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

    private static bool GetRunKeyEnabled()
    {
        if (string.IsNullOrWhiteSpace(ExePath))
        {
            return false;
        }

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
        return key?.GetValue(RunValueName) is string value
            && string.Equals(value.Trim('"'), ExePath, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SetRunKeyEnabled(bool enable)
    {
        if (string.IsNullOrWhiteSpace(ExePath))
        {
            return false;
        }

        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath)!;
            if (enable)
            {
                key.SetValue(RunValueName, $"\"{ExePath}\"", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(RunValueName, false);
            }

            return GetRunKeyEnabled();
        }
        catch
        {
            return !enable;
        }
    }
}
