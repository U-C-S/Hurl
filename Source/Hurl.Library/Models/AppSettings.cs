using CommunityToolkit.Mvvm.ComponentModel;
using System.Text.Json.Serialization;

namespace Hurl.Library.Models;

public partial class AppSettings : ObservableObject
{
    // DEPRECATED
    [JsonInclude]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)]
    internal bool LaunchUnderMouse { get; set; }

    private SelectorLaunchPosition? selectorLaunchPosition;

    [JsonConverter(typeof(JsonStringEnumConverter<SelectorLaunchPosition>))]
    public SelectorLaunchPosition SelectorLaunchPosition
    {
        get => selectorLaunchPosition
            ?? (LaunchUnderMouse ? SelectorLaunchPosition.UnderMouse : SelectorLaunchPosition.Default);
        set => SetProperty(ref selectorLaunchPosition, value);
    }

    [ObservableProperty]
    public partial bool MinimizeOnFocusLoss { get; set; } = true;

    [ObservableProperty]
    public partial bool RunInBackground { get; set; } = true;

    [ObservableProperty]
    public partial string BackgroundType { get; set; } = "mica";

    [ObservableProperty]
    public partial bool RuleMatching { get; set; } = false;

    [ObservableProperty]
    public partial int[] WindowSize { get; set; } = [500, 260];
}

public enum SelectorLaunchPosition
{
    Default,
    CenterScreen,
    UnderMouse
}

public enum BackgroundMaterial
{
    Acrylic,
    Mica
}
