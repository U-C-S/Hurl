using Hurl.App.ViewModels;
using Hurl.Library;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Win32;
using System;
using System.Diagnostics;

namespace Hurl.App.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsPage()
    {
        this.InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        ViewModel = App.Services!.GetRequiredService<SettingsPageViewModel>();
    }
    public SettingsPageViewModel ViewModel { get; }

    private const string DefaultAppsUri = "ms-settings:defaultapps";

    private const string AppRegistrationName = "Hurl";

    private async void DefaultAppButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        string? parameter = IsRegistered(Registry.CurrentUser) ? "registeredAppUser"
            : IsRegistered(Registry.LocalMachine) ? "registeredAppMachine"
            : null;

        if (parameter is not null)
        {
            var uri = new Uri($"{DefaultAppsUri}?{parameter}={Uri.EscapeDataString(AppRegistrationName)}");
            await global::Windows.System.Launcher.LaunchUriAsync(uri);
            return;
        }
        else
        {
            await global::Windows.System.Launcher.LaunchUriAsync(new Uri(DefaultAppsUri));
        }
    }

    private static bool IsRegistered(RegistryKey hive)
    {
        using var registeredApplications = hive.OpenSubKey(@"Software\RegisteredApplications");
        return registeredApplications?.GetValue(AppRegistrationName) is string { Length: > 0 };
    }

    private void EditJsonButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        Process.Start("explorer", "\"" + Constants.APP_SETTINGS_MAIN + "\"");
    }
}
