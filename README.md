# WinAbove

一个轻量、独立的 Windows 窗口置顶工具。不依赖 PowerToys 或其他第三方框架。

English: [README.en.md](README.en.md)

## 功能

- 全局快捷键 `Win + Shift + A` 置顶/取消置顶当前窗口
- 托盘右键进入拾取模式，点击目标窗口即可置顶
- 已置顶窗口显示彩色边框，可自定义颜色、透明度和粗细
- 可选标题栏右键菜单、游戏模式、提示音和开机自启动
- 关闭设置窗口后隐藏到托盘，托盘菜单可退出

## 使用

下载 `WinAbove-1.1.2-win-x64.exe`，双击运行。首次运行会自动解压到 `%LOCALAPPDATA%\WinAbove\app`，无需手动安装运行时。

- 单击托盘图标：打开设置
- 右键托盘图标：置顶窗口、取消全部置顶、设置、退出
- 全屏游戏、UAC 窗口和任务栏不在置顶范围内

## 技术栈

C# 14 / .NET 10 / WinUI 3 / Windows App SDK 2.6.4。源码支持 x86、x64、ARM64；当前发布包为 x64。

## 构建

```powershell
dotnet build WinAbove.slnx -p:Platform=x64
dotnet publish WinAbove/WinAbove.csproj -c Release -p:PublishProfile=win-x64-portable
```

将 `WinAbove/AppPackages/portable-x64/` 的内容压缩为 `WinAbove.Launcher/payload.zip`，再生成单文件 exe：

```powershell
cd WinAbove.Launcher
go build -ldflags "-H=windowsgui -s -w" -o WinAbove.exe .
```

引导程序用 Go 编写，仅为解压与启动，体积约 32 MB。

## 版本与许可

当前版本：`1.1.2`。发布记录见 [CHANGELOG.md](CHANGELOG.md)。

本项目采用 MIT 许可证，详见 [LICENSE.txt](LICENSE.txt)。
