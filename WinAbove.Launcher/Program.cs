using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;

const string Version = "1.0.13";
const string ResourceName = "WinAbove.Launcher.payload.zip";

string appRoot = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "WinAbove",
    "app",
    Version);
string appExe = Path.Combine(appRoot, "WinAbove.exe");
string marker = Path.Combine(appRoot, ".version");

bool ready = File.Exists(appExe)
    && File.Exists(marker)
    && string.Equals(File.ReadAllText(marker), Version, StringComparison.Ordinal);

if (!ready)
{
    string tempRoot = appRoot + ".tmp-" + Guid.NewGuid().ToString("N");
    try
    {
        Directory.CreateDirectory(tempRoot);
        using Stream? payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
        if (payload is null)
        {
            throw new InvalidOperationException("缺少内嵌应用资源。");
        }

        using var archive = new ZipArchive(payload, ZipArchiveMode.Read);
        archive.ExtractToDirectory(tempRoot, true);
        File.WriteAllText(Path.Combine(tempRoot, ".version"), Version);

        if (Directory.Exists(appRoot))
        {
            Directory.Delete(appRoot, true);
        }

        Directory.Move(tempRoot, appRoot);
    }
    catch (Exception exception)
    {
        try
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, true);
            }
        }
        catch
        {
            // 清理失败不影响错误提示。
        }

        if (!File.Exists(appExe))
        {
            ShowError($"解压应用失败：{exception.Message}");
            return;
        }
    }
}

try
{
    Process.Start(new ProcessStartInfo(appExe) { UseShellExecute = true });
}
catch (Exception exception)
{
    ShowError($"启动应用失败：{exception.Message}");
}

static void ShowError(string message)
    => MessageBoxW(0, message, "WinAbove", 0x00000010); // MB_ICONERROR

[DllImport("user32.dll", CharSet = CharSet.Unicode)]
static extern int MessageBoxW(nint hWnd, string text, string caption, uint type);
