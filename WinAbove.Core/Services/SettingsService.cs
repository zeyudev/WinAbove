using System;
using System.IO;
using System.Text.Json;
using WinAbove.Core.Interop;
using WinAbove.Core.Models;

namespace WinAbove.Core.Services;

public sealed class SettingsService
{
    private static string DefaultFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinAbove", "settings.json");

    private readonly string _filePath;

    public SettingsService(string? filePath = null)
    {
        _filePath = filePath ?? DefaultFilePath;
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new();
            }

            AppSettings settings = JsonSerializer.Deserialize(File.ReadAllText(_filePath), AppSettingsJsonContext.Default.AppSettings) ?? new();
            if (settings.SettingsVersion < AppSettings.CurrentSettingsVersion)
            {
                Migrate(settings);
                Save(settings);
            }

            settings.BorderOpacityPercent = Math.Clamp(settings.BorderOpacityPercent, 20, 100);
            settings.BorderThicknessPx = Math.Clamp(settings.BorderThicknessPx, 1, 10);
            return settings;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    private static void Migrate(AppSettings settings)
    {
        if (settings.SettingsVersion < 2)
        {
            uint oldHotKeyModifiers = (uint)(User32.MOD_CONTROL | User32.MOD_WIN | User32.MOD_NOREPEAT);
            if (settings.HotKeyModifiers == oldHotKeyModifiers && settings.HotKeyVirtualKey == (uint)User32.VK_T)
            {
                settings.HotKeyModifiers = (uint)(User32.MOD_SHIFT | User32.MOD_ALT | User32.MOD_NOREPEAT);
                settings.HotKeyVirtualKey = (uint)User32.VK_W;
            }

            if (settings.BorderOpacityPercent == 100)
            {
                settings.BorderOpacityPercent = 90;
            }

            if (settings.BorderThicknessPx == 8)
            {
                settings.BorderThicknessPx = 4;
            }
        }

        if (settings.SettingsVersion < 3)
        {
            uint shiftWinModifiers = (uint)(User32.MOD_SHIFT | User32.MOD_WIN | User32.MOD_NOREPEAT);
            if (settings.HotKeyModifiers == shiftWinModifiers && settings.HotKeyVirtualKey == (uint)User32.VK_W)
            {
                settings.HotKeyModifiers = (uint)(User32.MOD_SHIFT | User32.MOD_ALT | User32.MOD_NOREPEAT);
            }
        }

        if (settings.SettingsVersion < 4)
        {
            settings.Language = LocalizationService.NormalizeLanguage(settings.Language);
        }

        if (settings.SettingsVersion < 5)
        {
            // 仅迁移仍在使用旧默认组合的用户；自定义快捷键保持原样。
            uint oldDefault = (uint)(User32.MOD_SHIFT | User32.MOD_ALT | User32.MOD_NOREPEAT);
            if (settings.HotKeyModifiers == oldDefault && settings.HotKeyVirtualKey == (uint)User32.VK_W)
            {
                settings.HotKeyModifiers = (uint)(User32.MOD_WIN | User32.MOD_SHIFT | User32.MOD_NOREPEAT);
                settings.HotKeyVirtualKey = (uint)User32.VK_W;
            }
        }

        if (settings.SettingsVersion < 6)
        {
            // v1.1.0 的默认 Win+Shift+W 在部分系统上与其它软件冲突，统一迁移到 Win+Shift+A。
            uint winShift = (uint)(User32.MOD_WIN | User32.MOD_SHIFT | User32.MOD_NOREPEAT);
            if (settings.HotKeyModifiers == winShift && settings.HotKeyVirtualKey == (uint)User32.VK_W)
            {
                settings.HotKeyVirtualKey = (uint)User32.VK_A;
            }
        }

        settings.SettingsVersion = AppSettings.CurrentSettingsVersion;
    }

    public void Save(AppSettings settings)
    {
        try
        {
            string json = JsonSerializer.Serialize(settings, AppSettingsJsonContext.Default.AppSettings);
            if (File.Exists(_filePath) && string.Equals(File.ReadAllText(_filePath), json, StringComparison.Ordinal))
            {
                return;
            }

            string? directory = Path.GetDirectoryName(_filePath);
            if (directory is not null)
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_filePath, json);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 持久化失败不影响运行，下次修改会再次尝试写入。
        }
    }
}
