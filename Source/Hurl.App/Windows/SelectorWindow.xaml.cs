using Hurl.App.Controls;
using Hurl.App.Helpers;
using Hurl.App.Services.Interfaces;
using Hurl.App.ViewModels;
using Hurl.Library;
using Hurl.Library.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;
using WinRT;
using WinUIEx;
using WinUIEx.Messaging;

namespace Hurl.App.Windows;

[GeneratedBindableCustomProperty]
public sealed partial class SelectorWindow : Window
{
    public SelectorPageViewModel ViewModel { get; }
    private readonly IQuickViewService quickViewService;
    private readonly ISettingsService settingsService;

    private WindowManager? windowManager;
    private readonly WindowMessageMonitor windowMessageMonitor;
    private readonly DispatcherQueueTimer transientDefaultTimer;

    private bool isHiddenToTray;
    private bool isClosing;
    private bool isSavingWindowSize;

    internal bool IsHiddenToTray => isHiddenToTray;
    private bool RunInBackground => settingsService.LoadSettings().AppSettings.RunInBackground;

    #region Window Lifecycle
    public SelectorWindow()
    {
        IServiceProvider services = App.Services ?? throw new InvalidOperationException("Application services are not configured.");
        ViewModel = services.GetRequiredService<SelectorPageViewModel>();
        quickViewService = services.GetRequiredService<IQuickViewService>();
        settingsService = services.GetRequiredService<ISettingsService>();
        ViewModel.BrowserLaunched += ViewModel_BrowserLaunched;
        ExtendsContentIntoTitleBar = true;
        this.AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;

        windowManager = WindowManager.Get(this);
        windowManager.IsMaximizable = false;
        windowManager.IsMinimizable = false;
        windowManager.IsAlwaysOnTop = true;
        windowManager.MinWidth = 500;
        windowManager.MinHeight = 260;

        //this.AppWindow.IsShownInSwitchers = false;
        ApplyConfiguredWindowSize();
        Activated += Window_Activated;
        Closed += SelectorWindow_Closed;

        InitializeComponent();
        transientDefaultTimer = DispatcherQueue.CreateTimer();
        transientDefaultTimer.Interval = TimeSpan.FromSeconds(1);
        transientDefaultTimer.Tick += TransientDefaultTimer_Tick;
        ApplyConfiguredBackground();
        QuickViewButton.IsEnabled = quickViewService.IsQuickViewEnabled;
        settingsService.SettingsChanged += SettingsChanged;
        windowMessageMonitor = new WindowMessageMonitor(this);
        windowMessageMonitor.WindowMessageReceived += WindowMessageReceived;
    }

    public void Init(CliArgs args, IReadOnlyList<string> files)
    {
        ViewModel.SetTargets(args.Url, files);

        if (args.IsRunAsMin)
        {
            if (RunInBackground)
            {
                Activate();
                MinimizeWindow();
            }
            else
            {
                DismissWindow();
            }
            return;
        }

        ShowWindow();
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        if (isHiddenToTray || isClosing)
        {
            return;
        }

#if DEBUG
        // No minimize on debug when not in focus
#else
        if (ViewModel.AppSettings.MinimizeOnFocusLoss)
        {
            DismissWindow();
        }
#endif
    }

    private void Window_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            Window_Deactivated(sender, EventArgs.Empty);
        }
    }

    private void SelectorWindow_Closed(object sender, WindowEventArgs args)
    {
        if (!App.IsExiting && RunInBackground)
        {
            args.Handled = true;
            MinimizeWindow();
            return;
        }

        isClosing = true;
        ViewModel.ClearFiles();
        transientDefaultTimer.Stop();
        transientDefaultTimer.Tick -= TransientDefaultTimer_Tick;
        settingsService.SettingsChanged -= SettingsChanged;
        ViewModel.BrowserLaunched -= ViewModel_BrowserLaunched;
        Activated -= Window_Activated;
        windowMessageMonitor.WindowMessageReceived -= WindowMessageReceived;
        windowMessageMonitor.Dispose();
    }

    private void ApplyConfiguredLaunchPosition()
    {
        try
        {
            var launchPosition = ViewModel.AppSettings.SelectorLaunchPosition;
            if (launchPosition is not (SelectorLaunchPosition.CenterScreen or SelectorLaunchPosition.UnderMouse)
                || !CursorPosition.TryGetPosition(out var cursor))
            {
                return;
            }

            var workArea = CursorPosition.GetMonitorWorkArea(cursor);
            if (launchPosition == SelectorLaunchPosition.UnderMouse)
            {
                WindowPlacement.CenterOnPoint(AppWindow, cursor, workArea);
            }
            else if (workArea is { } bounds)
            {
                WindowPlacement.CenterInWorkArea(AppWindow, bounds);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }
    #endregion

    #region Window Lifecycle Helper methods
    internal void DismissWindow()
    {
        if (RunInBackground)
        {
            MinimizeWindow();
        }
        else if (!isClosing)
        {
            isClosing = true;
            Close();
        }
    }

    internal void MinimizeWindow()
    {
        isHiddenToTray = true;
        ViewModel.ClearFiles();
        transientDefaultTimer.Stop();
        this.Minimize();
        this.Hide();
    }

    public void ShowWindow()
    {
        isHiddenToTray = false;
        RefreshTransientDefault();
        this.Show();
        this.Restore();
        ApplyConfiguredLaunchPosition();
        Activate();
        this.SetForegroundWindow();
    }

    private void RefreshTransientDefault()
    {
        ViewModel.RefreshTransientDefault();
        if (!isHiddenToTray && ViewModel.HasTransientDefault)
        {
            transientDefaultTimer.Start();
        }
        else
        {
            transientDefaultTimer.Stop();
        }
    }

    private void TransientDefaultTimer_Tick(DispatcherQueueTimer sender, object args)
    {
        ViewModel.RefreshTransientDefault();
        if (!ViewModel.HasTransientDefault)
        {
            sender.Stop();
        }
    }

    private void BrowserDurationFlyout_Opening(object sender, object e)
    {
        RefreshTransientDefault();
    }

    private void DismissDurationFlyout_Click(object sender, RoutedEventArgs e) => BrowserDurationFlyout.Hide();

    private void ApplyConfiguredBackground()
    {
        string? backgroundType = ViewModel.AppSettings.BackgroundType?.ToLowerInvariant();
        if (backgroundType == "acrylic")
        {
            if (SystemBackdrop is not DesktopAcrylicBackdrop)
            {
                SystemBackdrop = new DesktopAcrylicBackdrop();
            }
        }
        else if (SystemBackdrop is not MicaBackdrop)
        {
            SystemBackdrop = new MicaBackdrop();
        }
    }

    private void ApplyConfiguredWindowSize()
    {
        var (width, height) = GetConfiguredWindowSize();
        this.SetWindowSize(width, height);
    }

    private (double Width, double Height) GetConfiguredWindowSize()
    {
        var windowSize = ViewModel.AppSettings.WindowSize;
        double width = windowSize is { Length: >= 1 } ? windowSize[0] : 500;
        double height = windowSize is { Length: >= 2 } ? windowSize[1] : 260;

        width = Math.Max(width, windowManager?.MinWidth ?? 500);
        height = Math.Max(height, windowManager?.MinHeight ?? 260);
        return (width, height);
    }

    #endregion

    #region Selector UI Event Handlers
    private void WindowMessageReceived(object? sender, WindowMessageEventArgs e)
    {
        const uint WM_EXITSIZEMOVE = 0x0232;
        // Save once the user finishes resizing
        if (e.Message.MessageId != WM_EXITSIZEMOVE
            || isHiddenToTray || windowManager is null)
        {
            return;
        }

        int width = (int)Math.Round(Math.Max(windowManager.Width, windowManager.MinWidth));
        int height = (int)Math.Round(Math.Max(windowManager.Height, windowManager.MinHeight));
        var appSettings = settingsService.LoadSettings().AppSettings;
        if (appSettings.WindowSize is { Length: 2 } size && size[0] == width && size[1] == height)
        {
            return;
        }

        try
        {
            isSavingWindowSize = true;
            appSettings.WindowSize = [width, height];
            settingsService.UpdateAppSettings(appSettings);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
        finally
        {
            isSavingWindowSize = false;
        }
    }

    private void ViewModel_BrowserLaunched(object? sender, EventArgs e) => DismissWindow();

    private void LinkCopyBtnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            CopyCurrentUrlToClipboard();
        }
        catch (Exception err)
        {
            Debug.WriteLine(err);
        }
    }

    private void SettingsChanged(object? sender, EventArgs e)
    {
        if (isSavingWindowSize || isClosing)
        {
            return;
        }

        ViewModel.RefreshSettings();
        ApplyConfiguredBackground();
        QuickViewButton.IsEnabled = quickViewService.IsQuickViewEnabled;
        ApplyConfiguredWindowSize();
    }

    private void SettingsBtnClick(object sender, RoutedEventArgs e) => App.ShowSettings("settings");

    private void CloseBtnClick(object sender, RoutedEventArgs e) => DismissWindow();

    private void Button_Click_1(object sender, RoutedEventArgs e)
    {
        App.ShowSettings("rulesets");
    }

    private void BrowserBarButton_AlternateLaunchRequested(object? sender, AlternateLaunchRequestedEventArgs e)
    {
        ViewModel.LaunchBrowser(e.Browser, e.AlternateLaunch.Id);
    }

    private void QuickViewBtnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.CanEditTarget && quickViewService.TryOpen(ViewModel.Url))
        {
            DismissWindow();
        }
    }
    #endregion

    #region Keyboard Accelerators
    private void EscapeAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (BrowserDurationFlyout.IsOpen)
        {
            BrowserDurationFlyout.Hide();
        }
        else
        {
            DismissWindow();
        }
        args.Handled = true;
    }

    private void CopyAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsFileBatch || IsTextBoxKeyAccelerator())
        {
            return;
        }

        CopyCurrentUrlToClipboard();
        args.Handled = true;
    }

    private void EditUrlAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsFileBatch || IsTextBoxKeyAccelerator())
        {
            return;
        }

        UrlTextBox.Focus(FocusState.Keyboard);
        args.Handled = true;
    }

    private void RulesAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (IsTextBoxKeyAccelerator())
        {
            return;
        }

        App.ShowSettings("rulesets");
        args.Handled = true;
    }

    private bool IsTextBoxKeyAccelerator()
    {
        var xamlRoot = (Content as FrameworkElement)?.XamlRoot;
        return xamlRoot is not null && FocusManager.GetFocusedElement(xamlRoot) is TextBox;
    }
    #endregion

    #region Helper methods
    private void CopyCurrentUrlToClipboard()
    {
        DataPackage package = new();
        package.SetText(ViewModel.Url ?? string.Empty);
        Clipboard.SetContent(package);
        Clipboard.Flush();
    }

    #endregion
}
