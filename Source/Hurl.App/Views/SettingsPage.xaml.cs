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
    private const string DefaultAppsUri = "ms-settings:defaultapps";
    private const string AppRegistrationName = "Hurl";

    public SettingsPage()
    {
        this.InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        ViewModel = App.Services!.GetRequiredService<SettingsPageViewModel>();
    }
    public SettingsPageViewModel ViewModel { get; }

    private async void DefaultAppButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        try
        {
            string? parameter = IsRegistered(Registry.CurrentUser) ? "registeredAppUser"
                : IsRegistered(Registry.LocalMachine) ? "registeredAppMachine"
                : null;

            if (parameter is not null
                && await global::Windows.System.Launcher.LaunchUriAsync(
                    new Uri($"{DefaultAppsUri}?{parameter}={Uri.EscapeDataString(AppRegistrationName)}")))
            {
                return;
            }
        }
        catch (Exception)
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
