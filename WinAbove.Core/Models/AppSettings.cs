using System;
using System.Globalization;
using WinAbove.Core.Interop;

namespace WinAbove.Core.Models;

/// <summary>应用设置（持久化到 %LOCALAPPDATA%\WinAbove\settings.json）。</summary>
public sealed class AppSettings
{
    public const string BorderColorModeSystem = "System";
    public const string BorderColorModeCustom = "Custom";

    /// <summary>设置结构版本，用于迁移旧默认值。</summary>
    public const int CurrentSettingsVersion = 3;

    public int SettingsVersion { get; set; } = CurrentSettingsVersion;

    public uint HotKeyModifiers { get; set; } = (uint)(User32.MOD_SHIFT | User32.MOD_ALT | User32.MOD_NOREPEAT);

    public uint HotKeyVirtualKey { get; set; } = (uint)User32.VK_W;

    public bool BorderEnabled { get; set; } = true;

    public string BorderColorMode { get; set; } = BorderColorModeSystem;

    public string BorderColorHex { get; set; } = "#0078D4";

    public int BorderOpacityPercent { get; set; } = 90;

    public int BorderThicknessPx { get; set; } = 4;

    public bool PlaySoundOnPin { get; set; } = true;

    public bool BlockInGameMode { get; set; } = true;

    public bool ShowInSystemMenu { get; set; } = true;

    public bool StartOnStartup { get; set; }

    /// <summary>解析 #RRGGBB / #AARRGGBB 颜色值。</summary>
    public bool TryGetBorderColor(out byte red, out byte green, out byte blue)
        => TryParseHex(BorderColorHex, out red, out green, out blue);

    /// <summary>解析十六进制颜色值。</summary>
    public static bool TryParseHex(string? value, out byte red, out byte green, out byte blue)
    {
        red = 0;
        green = 0;
        blue = 0;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string hex = value.Trim().TrimStart('#');
        if (hex.Length == 8)
        {
            hex = hex[2..];
        }

        if (hex.Length != 6)
        {
            return false;
        }

        return byte.TryParse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out red)
            && byte.TryParse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out green)
            && byte.TryParse(hex[4..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out blue);
    }
}
