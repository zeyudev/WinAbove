# WinAbove 架构规范
## 目标
轻量独立版 PowerToys AlwaysOnTop：仅实现窗口置顶、彩色边框、全局热键(Win+Shift+A)、托盘管理。
## 分层
- WinAbove (App): WinUI 3 宿主、托盘、UI边框(Overlay)。
- WinAbove.Core: 纯 C# 逻辑、Win32 P/Invoke (User32/Kernel32)。
## 技术栈
C# 14 / .NET 10 / WinUI 3 / Windows App SDK (10.0.26100.0)
## 核心禁区
- Win32 互操作必须使用 `LibraryImport` (System.Runtime.InteropServices)，禁止旧版 `DllImport`。
- 禁止引入 WPF、WinForms；禁止引入 PowerToys 其他模块。
- 置顶逻辑：HWND_Above (SetWindowPos)，需处理 WS_EX_LAYERED 透明边框与点击穿透。
- 排除全屏游戏、UAC、任务栏。