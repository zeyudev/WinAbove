# WinAbove

一个轻量、独立的 Windows 窗口置顶工具。只包含真正需要的能力：全局快捷键置顶、屏幕拾取、彩色边框、托盘管理和登录自启动，不依赖 PowerToys 或其他第三方框架。

## 功能

- **全局快捷键置顶**：默认 `Shift + Alt + W`，可在“快捷键”页重新录制并保存。
- **屏幕拾取**：点击托盘图标进入拾取模式，再点击目标窗口即可切换置顶状态。
- **彩色边框**：在已置顶窗口周围绘制半透明边框，支持系统强调色或自定义颜色、不透明度（20%–100%）和粗细（1–10 px）。
- **标题栏菜单**：启用后，右键任意窗口标题栏可通过“置顶/取消置顶”操作。
- **游戏模式**：全屏游戏运行时忽略置顶快捷键和拾取操作，避免误触。
- **托盘管理**：打开设置、拾取窗口、取消全部置顶、退出。
- **开机自启动**：通过 MSIX `startupTask` 实现，界面状态始终与系统实际状态同步。
- **提示音**：置顶/取消置顶时播放系统提示音，可关闭。

## 技术栈

- C# 14 / .NET 10
- WinUI 3 + Windows App SDK 2.6.4
- Windows 10 SDK `10.0.26100.0`
- 支持平台：`x86`、`x64`、`ARM64`

## 项目结构

```text
WinAbove/
├── WinAbove/         # WinUI 3 应用宿主、托盘、设置界面与覆盖层
│   ├── MainWindow.xaml(.cs)
│   ├── OverlayManager.cs
│   └── Package.appxmanifest
└── WinAbove.Core/    # 纯 C# 逻辑与 Win32 P/Invoke
    ├── Interop/      # LibraryImport 封装
    ├── Models/
    └── Services/     # 置顶、热键、托盘、设置、自启动等服务
```

Win32 互操作统一使用 `LibraryImport`，不引入 WPF、Windows Forms 或 PowerToys 模块。

## 环境要求

- Windows 10 1809（build 17763）及以上，或 Windows 11
- .NET 10 SDK
- Visual Studio 2026，安装“Windows 应用 SDK 开发”工作负载
- Windows 10 SDK `10.0.26100.0`

## 构建与运行

1. 用 Visual Studio 打开 `WinAbove.slnx`。
2. 将 `WinAbove` 项目设为启动项目（不要启动 `WinAbove.Core`，它是类库）。
3. 选择 `x64` 配置，按 `F5` 调试运行。

命令行构建：

```powershell
dotnet build WinAbove.slnx -p:Platform=x64
```

生成免安装便携包（自包含，解压后双击 `WinAbove.exe` 即可运行，无需安装 Windows App Runtime）：

```powershell
dotnet publish WinAbove/WinAbove.csproj -c Release -p:PublishProfile=win-x64-portable
```

## 使用说明

- 按 `Shift + Alt + W` 置顶/取消置顶当前窗口。
- 单击托盘图标打开设置窗口。
- 右键托盘图标选择“置顶窗口”进入拾取模式，再单击目标窗口；右键可取消拾取。
- 右键托盘图标还可打开设置、取消全部置顶或退出。
- 在“常规”页可开启开机自启动、游戏模式和标题栏菜单；在“外观”页可调整边框颜色与样式。
- 全屏游戏、UAC 窗口和任务栏不在置顶范围内。

## 版本与发布

当前版本为 `1.0.12`，发布记录见 [CHANGELOG.md](CHANGELOG.md)。

## 许可证

本项目采用 MIT 许可证，详见 [LICENSE.txt](LICENSE.txt)。
