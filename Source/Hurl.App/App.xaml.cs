using Hurl.App.Helpers;
using Hurl.App.Services;
using Hurl.App.Services.Interfaces;
using Hurl.App.ViewModels;
using Hurl.App.Windows;
using Hurl.Library;
using Hurl.Library.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppLifecycle;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using WinUIEx;

namespace Hurl.App;

public partial class App : Microsoft.UI.Xaml.Application
{
    public static IServiceProvider? Services { get; private set; }

    private static SelectorWindow? _selectorWindow;
    private static SettingsWindow? _settingsWindow;
    private readonly DispatcherQueue dispatcherQueue;
    private readonly ConcurrentQueue<AppActivationArguments> pendingActivations = new();
    private bool isLaunched;
    private bool? lastRunInBackground;
    private TrayService? trayService;

    internal static bool IsExiting { get; private set; }

    public App()
    {
        dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        AppInstance.GetCurrent().Activated += AppInstance_Activated;
        dispatcherQueue.ShutdownStarting += DispatcherQueue_ShutdownStarting;
        Services = ConfigureServices();
        Services.GetRequiredService<ISettingsService>().SettingsChanged += SettingsChanged;
        Services.GetRequiredService<IQuickViewService>().WindowClosed += QuickView_WindowClosed;
        InitializeComponent();
        Current.UnhandledException += Dispatcher_UnhandledException;
        DispatcherShutdownMode = Microsoft.UI.Xaml.DispatcherShutdownMode.OnExplicitShutdown;
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IAppStateService, AppStateService>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ITransientDefaultBrowserService, TransientDefaultBrowserService>();
        services.AddSingleton<IIconLoader, IconLoaderService>();
        // selector
        services.AddSingleton<IWebViewEnvironmentService, WebViewEnvironmentService>();
        services.AddSingleton<IQuickViewService, QuickViewService>();
        services.AddTransient<SelectorPageViewModel>();
        // settings
        services.AddTransient<SettingsPageViewModel>();
        services.AddTransient<BrowsersPageViewModel>();
        services.AddTransient<RulesetPageViewModel>();
        services.AddTransient<QuickViewPageViewModel>();
        services.AddTransient<StoreRulesetViewModel>();

        return services.BuildServiceProvider();
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        HandleActivation(AppInstance.GetCurrent().GetActivatedEventArgs(), false);
        isLaunched = true;
        DrainActivations();
    }

    private void AppInstance_Activated(object? sender, AppActivationArguments args)
    {
        pendingActivations.Enqueue(args);
        _ = dispatcherQueue.TryEnqueue(DrainActivations);
    }

    private void DrainActivations()
    {
        if (!isLaunched)
        {
            return;
        }

        while (pendingActivations.TryDequeue(out var args))
        {
            HandleActivation(args, true);
        }

        ExitIfIdle();
    }

    private void HandleActivation(AppActivationArguments activationArgs, bool isSecondInstance)
    {
        var cliArgs = CliArgs.GatherInfo(activationArgs, isSecondInstance);
        IServiceProvider services = Services ?? throw new InvalidOperationException("Application services are not configured.");
        var quickViewService = services.GetRequiredService<IQuickViewService>();
        var settings = services.GetRequiredService<ISettingsService>().LoadSettings();
        bool runInBackground = settings.AppSettings.RunInBackground;
        lastRunInBackground ??= runInBackground;

        // Settings Window
        if (cliArgs.SettingsPage is string page)
        {
            ShowSettings(page);
            return;
        }

        List<string> unresolved = [];
        if (cliArgs.Files.Count > 0)
        {
            foreach (string file in cliArgs.Files)
            {
                if (!TryResolve(file, services, quickViewService, settings))
                {
                    unresolved.Add(file);
                }
            }

            if (unresolved.Count == 0)
            {
                return;
            }
        }
        else if (TryResolve(cliArgs.Url, services, quickViewService, settings))
        {
            return;
        }

        if (cliArgs.IsRunAsMin && !runInBackground)
        {
            return;
        }

        // Finally Selector
        EnsureSelectorWindow();
        if (runInBackground)
        {
            SetBackgroundMode(true);
        }

        _selectorWindow!.Init(cliArgs, unresolved);
    }

    private bool TryResolve(string url, IServiceProvider services, IQuickViewService quickViewService, Settings settings)
    {
        // Quick View
        if (quickViewService.TryOpenIfModifierKeyActivated(url))
        {
            return true;
        }

        // Transient Default Browser
        try
        {
            if (!string.IsNullOrWhiteSpace(url)
                && services.GetRequiredService<ITransientDefaultBrowserService>().GetActiveBrowser() is { } transientBrowser)
            {
                if (settings.AppSettings.RunInBackground)
                {
                    SetBackgroundMode(true);
                }

                UriLauncher.Default(url, transientBrowser);
                return true;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }

        // Rule Check
        if (url is not null
            && settings.AppSettings.RuleMatching
            && RuleMatch.CheckRulesets(url, settings.Rulesets) is Ruleset matchingRuleset)
        {
            var selectedBrowser = settings.Browsers.FirstOrDefault(b => b.Id == matchingRuleset.BrowserId);
            if (selectedBrowser is not null)
            {
                try
                {
                    UriLauncher.ResolveAutomatically(url, selectedBrowser, matchingRuleset.AlternateLaunchId);
                    return true;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }
        }

        return false;
    }

    private static void EnsureSelectorWindow()
    {
        if (_selectorWindow is not null)
        {
            return;
        }

        _selectorWindow = new SelectorWindow();
        _selectorWindow.Closed += (_, args) =>
        {
            if (!args.Handled)
            {
                _selectorWindow = null;
                (Current as App)?.ExitIfIdle();
            }
        };
    }

    private static void ShowSelector()
    {
        EnsureSelectorWindow();
        _selectorWindow!.ShowWindow();
    }

    private void SetBackgroundMode(bool enabled)
    {
        if (enabled)
        {
            trayService ??= new TrayService(ShowSelector, () => ShowSettings("settings"), ReloadApp, ExitApp);
            return;
        }

        DisposeTray();
        if (_selectorWindow is { IsHiddenToTray: true })
        {
            _selectorWindow.Close();
        }
    }

    private void SettingsChanged(object? sender, EventArgs e)
    {
        bool runInBackground = Services!.GetRequiredService<ISettingsService>().LoadSettings().AppSettings.RunInBackground;
        if (lastRunInBackground == runInBackground)
        {
            return;
        }

        lastRunInBackground = runInBackground;
        SetBackgroundMode(runInBackground);
    }

    private void QuickView_WindowClosed(object? sender, EventArgs e) => ExitIfIdle();

    private void ExitIfIdle()
    {
        if (!isLaunched || !pendingActivations.IsEmpty || IsExiting || trayService is not null || _selectorWindow is not null || _settingsWindow is not null)
        {
            return;
        }

        if (Services?.GetRequiredService<IQuickViewService>().HasOpenWindows == true)
        {
            return;
        }

        ExitApp();
    }

    private void DisposeTray()
    {
        trayService?.Dispose();
        trayService = null;
    }

    private void ReloadApp()
    {
        string appPath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Hurl.exe");
        Process.Start(new ProcessStartInfo(appPath)
        {
            UseShellExecute = true
        });
        ExitApp();
    }

    private void ExitApp()
    {
        IsExiting = true;
        DisposeTray();
        Exit();
    }

    private void DispatcherQueue_ShutdownStarting(DispatcherQueue sender, DispatcherQueueShutdownStartingEventArgs args)
    {
        IsExiting = true;
        if (Services is not null)
        {
            Services.GetRequiredService<ISettingsService>().SettingsChanged -= SettingsChanged;
            Services.GetRequiredService<IQuickViewService>().WindowClosed -= QuickView_WindowClosed;
        }

        DisposeTray();
        dispatcherQueue.ShutdownStarting -= DispatcherQueue_ShutdownStarting;
    }

    public static void ShowSettings(string page = "browsers")
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow();
            _settingsWindow.Closed += (_, _) =>
            {
                _settingsWindow = null;
                (Current as App)?.ExitIfIdle();
            };
        }

        _settingsWindow.NavigateToPage(page);
        _settingsWindow.Restore();
        _settingsWindow.Activate();
        _settingsWindow.SetForegroundWindow();
        _selectorWindow?.DismissWindow();
    }

    private void Dispatcher_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        var exception = e.Exception?.GetBaseException();
        string title = exception is JsonException ? "Hurl - Invalid JSON" : "Hurl - Error";
        string summary = exception is JsonException
            ? "The UserSettings.json file contains invalid JSON."
            : "An unexpected error has occurred.";
        string errorMessage = $"{summary}\n\n{exception?.Message ?? e.Message}\n\nHurl will close when you dismiss this message.";

        try
        {
            string crashDirectory = Path.Combine(Constants.ROAMING, "Hurl", "crashes");
            Directory.CreateDirectory(crashDirectory);
            string crashFile = Path.Combine(crashDirectory, $"{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}.txt");
            File.AppendAllText(crashFile, $"{e.Message}\n\n{e.Exception}\n");
            errorMessage += $"\n\nCrash log: {crashFile}";
        }
        catch (Exception logException)
        {
            Debug.WriteLine(logException);
        }

        try
        {
            const uint MB_ICONERROR = 0x00000010;
            const uint MB_TASKMODAL = 0x00002000;
            const uint MB_SETFOREGROUND = 0x00010000;

            NativeMethods.MessageBox(IntPtr.Zero, errorMessage, title, MB_ICONERROR | MB_TASKMODAL | MB_SETFOREGROUND);
        }
        finally
        {
            ExitApp();
        }
    }
}
