using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Graphics;
using Windows.System;
using WinAbove.Core.Interop;
using WinAbove.Core.Models;
using WinAbove.Core.Services;

using UiDispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace WinAbove;

public sealed partial class MainWindow : Window
{
    private bool _allowHotKeyFlyoutClose;
    private bool _capturingHotKey;
    private bool _initialFocusSet;
    private bool _loadingUi;
    private bool _pendingHotKey;
    private bool _syncingStartupSwitch;
    private bool _syncingLanguage;
    private int _startupRequestVersion;
    private uint _pendingModifiers;
    private uint _pendingVirtualKey;
    private UiDispatcherQueueTimer? _borderSettingsTimer;
    private UiDispatcherQueueTimer? _hotKeyFlyoutTimer;
    private readonly KeyboardCaptureService _hotKeyCapture;

    private App CurrentApp => (App)Application.Current;

    private string HotKeyText
    {
        get => HotKeyButton.Content as string ?? string.Empty;
        set => HotKeyButton.Content = value;
    }

    public string AboutVersionText => $"{T("Version")} {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";

    private LocalizationService Loc => LocalizationService.Current;

    private string T(string key) => Loc.GetString(key);

    private string _currentSection = "General";

    public MainWindow()
    {
        _loadingUi = true;
        _hotKeyCapture = new(action => DispatcherQueue.TryEnqueue(() => action()));
        InitializeComponent();
        Title = T("WindowTitle");
        if (File.Exists(App.IconPath))
        {
            AppWindow.SetIcon(App.IconPath);
        }

        AppWindow.Resize(new SizeInt32(560, 520));
        LoadSettingsToUi();
        BorderColorPicker.ColorChanged += (_, _) => OnPickerColorChanged(BorderColorPicker.Color);
        ColorFlyout.Opened += (_, _) => SetColorPickerFromHex(CurrentApp.Settings.BorderColorHex);
        RootNavigation.SelectedItem = NavGeneral;
        Activated += OnWindowActivated;
        _ = RefreshStartupUiAsync();

        _borderSettingsTimer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        _borderSettingsTimer.Interval = TimeSpan.FromMilliseconds(120);
        _borderSettingsTimer.IsRepeating = false;
        _borderSettingsTimer.Tick += OnBorderSettingsTimerTick;
        _hotKeyFlyoutTimer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        _hotKeyFlyoutTimer.Interval = TimeSpan.FromMilliseconds(1500);
        _hotKeyFlyoutTimer.IsRepeating = false;
        _hotKeyFlyoutTimer.Tick += (_, _) =>
        {
            _hotKeyFlyoutTimer.Stop();
            _allowHotKeyFlyoutClose = true;
            HotKeyFlyout.Hide();
        };
        Closed += OnWindowClosed;

        _hotKeyCapture.Captured += OnHotKeyCaptured;
        _hotKeyCapture.Cancelled += OnHotKeyCaptureCancelled;
        _hotKeyCapture.StatusChanged += text => HotKeyStatusText.Text = text;
        CurrentApp.LanguageApplied += OnLanguageApplied;
    }

    private void OnLanguageApplied()
    {
        Bindings.Update();
        Title = T("WindowTitle");
        PageTitle.Text = T($"Page{_currentSection}");
        UpdateHotKeyFlyout();
        LoadSettingsToUi();
    }

    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        string section = item.Tag as string ?? "General";
        _currentSection = section;
        GeneralPanel.Visibility = section == "General" ? Visibility.Visible : Visibility.Collapsed;
        ShortcutPanel.Visibility = section == "Shortcuts" ? Visibility.Visible : Visibility.Collapsed;
        AppearancePanel.Visibility = section == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        AboutPanel.Visibility = section == "About" ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = T($"Page{section}");
    }

    private void OnWindowActivated(object sender, Microsoft.UI.Xaml.WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == Microsoft.UI.Xaml.WindowActivationState.Deactivated)
        {
            if (_capturingHotKey)
            {
                _hotKeyCapture.Cancel();
            }

            return;
        }

        if (!_initialFocusSet)
        {
            // 初始焦点避开快捷键框，避免一打开就进入捕获模式。
            _initialFocusSet = true;
            StartupSwitch.Focus(FocusState.Programmatic);
        }
    }

    private async Task RefreshStartupUiAsync()
    {
        int version = ++_startupRequestVersion;
        bool enabled = await CurrentApp.RefreshStartupSettingAsync();
        if (version != _startupRequestVersion)
        {
            return;
        }

        SetStartupSwitch(enabled);
    }

    private async void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_syncingStartupSwitch)
        {
            return;
        }

        int version = ++_startupRequestVersion;
        bool applied = await CurrentApp.SetStartupEnabledAsync(StartupSwitch.IsOn);
        if (version != _startupRequestVersion)
        {
            return;
        }

        SetStartupSwitch(applied);
    }

    private void SetStartupSwitch(bool enabled)
    {
        _syncingStartupSwitch = true;
        StartupSwitch.IsOn = enabled;
        _syncingStartupSwitch = false;
    }

    private void LoadSettingsToUi()
    {
        AppSettings settings = CurrentApp.Settings;
        _loadingUi = true;
        BorderSwitch.IsOn = settings.BorderEnabled;
        SoundSwitch.IsOn = settings.PlaySoundOnPin;
        GameModeSwitch.IsOn = settings.BlockInGameMode;
        SystemMenuSwitch.IsOn = settings.ShowInSystemMenu;
        HotKeyText = FormatHotKey(settings.HotKeyModifiers, settings.HotKeyVirtualKey);
        OpacitySlider.Value = settings.BorderOpacityPercent;
        ThicknessSlider.Value = settings.BorderThicknessPx;
        string colorMode = NormalizeColorMode(settings.BorderColorMode);
        SelectColorCombo(colorMode);
        UpdateColorRow(colorMode);
        SelectLanguageCombo(settings.Language);
        UpdateHotKeyFlyout();

        _loadingUi = false;
    }

    private void ResetPendingHotKey()
    {
        _pendingHotKey = false;
        _pendingModifiers = 0;
        _pendingVirtualKey = 0;
    }

    private void UpdateHotKeyFlyout()
    {
        PendingHotKeyText.Text = _pendingHotKey
            ? FormatHotKey(_pendingModifiers, _pendingVirtualKey)
            : T("NotRecorded");
        SaveHotKeyButton.IsEnabled = _pendingHotKey;
    }

    private void OnHotKeyButtonClicked(object sender, RoutedEventArgs e)
    {
        const double flyoutWidth = 300;
        const double flyoutHeight = 150;
        double x = Math.Max(0, (ContentScrollViewer.ActualWidth - flyoutWidth) / 2 - 20);
        double y = Math.Max(0, (ContentScrollViewer.ActualHeight - flyoutHeight) / 2 + 24);

        var options = new FlyoutShowOptions
        {
            Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
            Position = new Windows.Foundation.Point(x, y),
        };
        HotKeyFlyout.ShowAt(ContentScrollViewer, options);
    }

    private void OnHotKeyFlyoutOpening(object sender, object args)
    {
        if (_capturingHotKey)
        {
            _hotKeyCapture.Cancel();
        }

        ResetPendingHotKey();
        UpdateHotKeyFlyout();
        _allowHotKeyFlyoutClose = false;
        BeginHotKeyCapture();
    }

    private void OnHotKeyFlyoutClosing(object sender, FlyoutBaseClosingEventArgs args)
    {
        if (!_allowHotKeyFlyoutClose)
        {
            args.Cancel = true;
        }
    }

    private void OnHotKeyFlyoutClosed(object sender, object args)
    {
        if (_capturingHotKey)
        {
            _hotKeyCapture.Cancel();
        }

        _hotKeyFlyoutTimer?.Stop();
        _allowHotKeyFlyoutClose = false;
        ResetPendingHotKey();
    }

    private void BeginHotKeyCapture()
    {
        if (_capturingHotKey)
        {
            return;
        }

        _capturingHotKey = true;
        HotKeyStatusText.Text = T("CaptureHint");
        _hotKeyCapture.Start();
        if (!_hotKeyCapture.IsCapturing)
        {
            _capturingHotKey = false;
        }
    }

    private void OnHotKeyCaptured(uint modifiers, uint virtualKey)
    {
        _pendingHotKey = true;
        _pendingModifiers = modifiers;
        _pendingVirtualKey = virtualKey;
        HotKeyStatusText.Text = T("Recorded");
        UpdateHotKeyFlyout();
    }

    private void OnHotKeyCaptureCancelled()
    {
        _capturingHotKey = false;
        HotKeyStatusText.Text = T("CaptureCancelled");
        UpdateHotKeyFlyout();
    }

    private bool ApplyHotKey(uint modifiers, uint virtualKey)
    {
        AppSettings current = CurrentApp.Settings;
        uint oldModifiers = current.HotKeyModifiers;
        uint oldVirtualKey = current.HotKeyVirtualKey;
        current.HotKeyModifiers = modifiers;
        current.HotKeyVirtualKey = virtualKey;

        if (CurrentApp.ApplyHotKeyRegistration())
        {
            HotKeyText = FormatHotKey(current.HotKeyModifiers, current.HotKeyVirtualKey);
            SaveSettings();
            return true;
        }

        current.HotKeyModifiers = oldModifiers;
        current.HotKeyVirtualKey = oldVirtualKey;
        CurrentApp.ApplyHotKeyRegistration();
        return false;
    }

    private void ShowHotKeyError(string message)
    {
        HotKeyStatusText.Text = message;
        UpdateHotKeyFlyout();
        _hotKeyFlyoutTimer?.Stop();
        _hotKeyFlyoutTimer?.Start();
    }

    private void OnResetHotKeyClicked(object sender, RoutedEventArgs e)
    {
        AppSettings defaults = new();
        _pendingHotKey = true;
        _pendingModifiers = defaults.HotKeyModifiers;
        _pendingVirtualKey = defaults.HotKeyVirtualKey;
        HotKeyStatusText.Text = T("DefaultFilled");
        UpdateHotKeyFlyout();
    }

    private void OnSaveHotKeyClicked(object sender, RoutedEventArgs e)
    {
        if (!_pendingHotKey)
        {
            return;
        }

        bool applied = ApplyHotKey(_pendingModifiers, _pendingVirtualKey);
        ResetPendingHotKey();
        if (applied)
        {
            _allowHotKeyFlyoutClose = true;
            HotKeyFlyout.Hide();
            return;
        }

        ShowHotKeyError(T("RegisterFailed"));
    }

    private void OnCancelHotKeyClicked(object sender, RoutedEventArgs e)
    {
        if (_capturingHotKey)
        {
            _hotKeyCapture.Cancel();
        }

        _hotKeyFlyoutTimer?.Stop();
        _allowHotKeyFlyoutClose = true;
        ResetPendingHotKey();
        HotKeyFlyout.Hide();
    }

    private void OnBorderSwitchToggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi)
        {
            return;
        }

        CurrentApp.Settings.BorderEnabled = BorderSwitch.IsOn;
        CurrentApp.Overlays.ApplySettings();
        SaveSettings();
    }

    private void OnSoundToggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi)
        {
            return;
        }

        CurrentApp.Settings.PlaySoundOnPin = SoundSwitch.IsOn;
        SaveSettings();
    }

    private void OnGameModeToggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi)
        {
            return;
        }

        CurrentApp.Settings.BlockInGameMode = GameModeSwitch.IsOn;
        SaveSettings();
    }

    private void OnSystemMenuToggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi)
        {
            return;
        }

        CurrentApp.Settings.ShowInSystemMenu = SystemMenuSwitch.IsOn;
        CurrentApp.ApplySystemMenuRegistration();
        SaveSettings();
    }

    private void OnColorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi)
        {
            return;
        }

        if (ColorCombo.SelectedItem is ComboBoxItem item && item.Tag is string mode)
        {
            CurrentApp.Settings.BorderColorMode = NormalizeColorMode(mode);
            if (CurrentApp.Settings.BorderColorMode == AppSettings.BorderColorModeSystem)
            {
                CurrentApp.RefreshSystemAccentColor();
            }

            UpdateColorRow(CurrentApp.Settings.BorderColorMode);
            QueueBorderSettingsApply();
        }
    }

    private void OnOpacityChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loadingUi)
        {
            return;
        }

        CurrentApp.Settings.BorderOpacityPercent = (int)e.NewValue;
        QueueBorderSettingsApply();
    }

    private void OnThicknessChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loadingUi)
        {
            return;
        }

        CurrentApp.Settings.BorderThicknessPx = (int)e.NewValue;
        QueueBorderSettingsApply();
    }

    private void QueueBorderSettingsApply()
    {
        if (_borderSettingsTimer is null)
        {
            return;
        }

        _borderSettingsTimer.Stop();
        _borderSettingsTimer.Start();
    }

    private void OnBorderSettingsTimerTick(UiDispatcherQueueTimer timer, object args)
    {
        timer.Stop();
        CurrentApp.Overlays.ApplySettings();
        SaveSettings();
    }

    private void OnWindowClosed(object sender, Microsoft.UI.Xaml.WindowEventArgs args)
    {
        CurrentApp.LanguageApplied -= OnLanguageApplied;
        _hotKeyFlyoutTimer?.Stop();
        _hotKeyCapture.Dispose();
        if (_borderSettingsTimer?.IsRunning == true)
        {
            OnBorderSettingsTimerTick(_borderSettingsTimer, EventArgs.Empty);
        }
    }

    private void OnPickerColorChanged(Windows.UI.Color color)
    {
        if (_loadingUi)
        {
            return;
        }

        CurrentApp.Settings.BorderColorMode = AppSettings.BorderColorModeCustom;
        CurrentApp.Settings.BorderColorHex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        SelectColorCombo(AppSettings.BorderColorModeCustom);
        UpdateColorRow(AppSettings.BorderColorModeCustom);
        QueueBorderSettingsApply();
    }

    private static string NormalizeColorMode(string? mode)
        => mode is AppSettings.BorderColorModeSystem or AppSettings.BorderColorModeCustom
            ? mode
            : AppSettings.BorderColorModeCustom;

    private void SelectColorCombo(string mode)
    {
        bool wasLoading = _loadingUi;
        _loadingUi = true;
        for (int i = 0; i < ColorCombo.Items.Count; i++)
        {
            if (ColorCombo.Items[i] is ComboBoxItem item
                && string.Equals(item.Tag as string, mode, StringComparison.OrdinalIgnoreCase))
            {
                ColorCombo.SelectedIndex = i;
                break;
            }
        }

        _loadingUi = wasLoading;
    }

    private void SelectLanguageCombo(string language)
    {
        _syncingLanguage = true;
        for (int i = 0; i < LanguageCombo.Items.Count; i++)
        {
            if (LanguageCombo.Items[i] is ComboBoxItem item
                && string.Equals(item.Tag as string, language, StringComparison.Ordinal))
            {
                LanguageCombo.SelectedIndex = i;
                break;
            }
        }

        _syncingLanguage = false;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi || _syncingLanguage || LanguageCombo.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        string language = item.Tag as string ?? LocalizationService.LanguageSystem;
        if (string.Equals(CurrentApp.Settings.Language, language, StringComparison.Ordinal))
        {
            return;
        }

        CurrentApp.Settings.Language = language;
        CurrentApp.ApplyLanguage();
        SaveSettings();
    }

    private void UpdateColorRow(string mode)
    {
        Visibility visibility = mode == AppSettings.BorderColorModeSystem
            ? Visibility.Collapsed
            : Visibility.Visible;
        ColorRowSeparator.Visibility = visibility;
        ColorRow.Visibility = visibility;
        if (visibility == Visibility.Visible)
        {
            SetColorSwatch(CurrentApp.Settings.BorderColorHex);
            SetColorPickerFromHex(CurrentApp.Settings.BorderColorHex);
        }
    }

    private void SetColorSwatch(string hex)
    {
        if (AppSettings.TryParseHex(hex, out byte red, out byte green, out byte blue))
        {
            ColorSwatch.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Windows.UI.Color.FromArgb(255, red, green, blue));
        }
    }

    private void SetColorPickerFromHex(string hex)
    {
        if (!AppSettings.TryParseHex(hex, out byte red, out byte green, out byte blue))
        {
            return;
        }

        bool wasLoading = _loadingUi;
        _loadingUi = true;
        BorderColorPicker.Color = Windows.UI.Color.FromArgb(255, red, green, blue);
        _loadingUi = wasLoading;
    }

    private void SaveSettings() => CurrentApp.SettingsStore.Save(CurrentApp.Settings);

    private static string FormatHotKey(uint modifiers, uint virtualKey)
    {
        var parts = new System.Collections.Generic.List<string>();
        if ((modifiers & User32.MOD_WIN) != 0)
        {
            parts.Add("Win");
        }

        if ((modifiers & User32.MOD_CONTROL) != 0)
        {
            parts.Add("Ctrl");
        }

        if ((modifiers & User32.MOD_ALT) != 0)
        {
            parts.Add("Alt");
        }

        if ((modifiers & User32.MOD_SHIFT) != 0)
        {
            parts.Add("Shift");
        }

        parts.Add(((VirtualKey)virtualKey).ToString());
        return string.Join(" + ", parts);
    }
}
