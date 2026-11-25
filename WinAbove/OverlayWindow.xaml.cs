using Microsoft.UI.Xaml;
using WinRT.Interop;
using WinAbove.Core.Interop;

namespace WinAbove;

/// <summary>
/// 透明全屏 Overlay 壳：叠加 WS_EX_LAYERED / WS_EX_TRANSPARENT 实现点击穿透，
/// 后续在此绘制彩色边框。当前阶段不实例化，故不可见。
/// </summary>
public sealed partial class OverlayWindow : Window
{
    public OverlayWindow()
    {
        InitializeComponent();
        AppWindow.IsShownInSwitchers = false;
        ApplyClickThrough();
        AppWindow.SetPresenter(Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen);
    }

    private void ApplyClickThrough()
    {
        nint handle = WindowNative.GetWindowHandle(this);
        nint extendedStyle = User32.GetWindowLong(handle, User32.GWL_EXSTYLE);
        User32.SetWindowLong(handle, User32.GWL_EXSTYLE, extendedStyle | User32.WS_EX_LAYERED | User32.WS_EX_TRANSPARENT);
    }
}
