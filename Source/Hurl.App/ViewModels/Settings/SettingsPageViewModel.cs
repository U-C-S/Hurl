using CommunityToolkit.Mvvm.ComponentModel;
using Hurl.Library.Models;
using Hurl.App.Services.Interfaces;


namespace Hurl.App.ViewModels;

public partial class SettingsPageViewModel : ObservableObject
{
    [ObservableProperty]
    public partial AppSettings AppSettings { get; set; }

    private readonly ISettingsService _settingsService;

    public SettingsPageViewModel(ISettingsService settingsService)
    {
        AppSettings = settingsService.LoadSettings().AppSettings;
        _settingsService = settingsService;
    }


    public int Option_SelectorLaunchPosition
    {
        get => AppSettings.SelectorLaunchPosition switch
        {
            SelectorLaunchPosition.CenterScreen => 1,
            SelectorLaunchPosition.UnderMouse => 2,
            _ => 0
        };
        set
        {
            SelectorLaunchPosition? position = value switch
            {
                0 => SelectorLaunchPosition.Default,
                1 => SelectorLaunchPosition.CenterScreen,
                2 => SelectorLaunchPosition.UnderMouse,
                _ => null
            };
            if (position is { } selected && AppSettings.SelectorLaunchPosition != selected)
            {
                AppSettings.SelectorLaunchPosition = selected;
                _settingsService.UpdateAppSettings(AppSettings);
                OnPropertyChanged();
            }
        }
    }

    public bool Option_MinimizeOnFocusLoss
    {
        get => AppSettings.MinimizeOnFocusLoss;
        set
        {
            if (AppSettings.MinimizeOnFocusLoss != value)
            {
                AppSettings.MinimizeOnFocusLoss = value;
                _settingsService.UpdateAppSettings(AppSettings);

                OnPropertyChanged();
            }
        }
    }

    public int Option_BackgroundType
    {
        get => AppSettings.BackgroundType?.ToLowerInvariant() switch
        {
            "acrylic" => 1,
            _ => 0
        };
        set
        {
            AppSettings.BackgroundType = value switch
            {
                1 => "acrylic",
                _ => "mica"
            };
            _settingsService.UpdateAppSettings(AppSettings);
            OnPropertyChanged();
        }
    }
}
