using System;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace WinAbove.Core.Services;

public sealed class StartupService
{
    private const string TaskId = "WinAboveStartup";
    private const string RunValueName = "WinAbove";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupArgument = "--startup";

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

    /// <summary>本次进程是否由开机自启动（注册表 Run 项带 --startup 参数）。</summary>
    public static bool IsStartupLaunch()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 1; i < args.Length; i++)
        {
            if (string.Equals(args[i], StartupArgument, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool GetRunKeyEnabled()
    {
        if (string.IsNullOrWhiteSpace(ExePath))
        {
            return false;
        }

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
        if (key?.GetValue(RunValueName) is not string value)
        {
            return false;
        }

        return string.Equals(value.Trim(), $"\"{ExePath}\" {StartupArgument}", StringComparison.OrdinalIgnoreCase);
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
                key.SetValue(RunValueName, $"\"{ExePath}\" {StartupArgument}", RegistryValueKind.String);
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
