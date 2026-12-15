using Hurl.Library.Models;
using Microsoft.Win32;

namespace Hurl.Library;

public static class GetBrowsers
{
    private static readonly (string Name, string RelativePath)[] LocalBrowsers =
    [
        ("Cromite", @"Microsoft\WinGet\Packages\uazo.cromite_Microsoft.Winget.Source_8wekyb3d8bbwe\chrome-win\chrome.exe"),
        ("Helium", @"imput\Helium\Application\chrome.exe")
    ];

    public static List<Browser> Discover()
    {
        var browsers = FromRegistry();
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            return browsers;
        }

        foreach (var (name, relativePath) in LocalBrowsers)
        {
            var path = Path.Combine(localAppData, relativePath);
            if (File.Exists(path) && !browsers.Any(browser => SameExePath(browser.ExePath, path)))
            {
                browsers.Add(new Browser(name, path));
            }
        }

        return browsers;
    }

    public static bool SameExePath(string? left, string? right)
    {
        static string? Normalize(string? path) => path?.Trim().Trim('"').Trim();

        return string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);
    }

    public static List<Browser> FromRegistry()
    {
        List<Browser> browsers = [];

        using (var key = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Clients\\StartMenuInternet"))
        {
            string[] x = key?.GetSubKeyNames() ?? [];
            for (int i = 0; i < x.Length; i++)
            {
                string? Name = null;
                string? ExePath = null;
                using (var subkey = key?.OpenSubKey(x[i] + "\\Capabilities"))
                {
                    if (subkey is RegistryKey capabilitiesKey)
                    {
                        var path = capabilitiesKey.GetValue("ApplicationIcon")?.ToString();
                        var comma = ',';

                        ExePath = path?.Split(comma)[0];
                        Name = capabilitiesKey.GetValue("ApplicationName")?.ToString();
                    }
                }

                if (Name is string _Name && ExePath is string _ExePath)
                {
                    Browser b = new(Name, ExePath);
                    browsers.Add(b);
                }
            }
        }

        return browsers;
    }

    public static List<Browser> FromSettingsFile(Settings settings, bool includeHidden = false)
    {
        return (from b in settings.Browsers
                where b.Name != null && b.ExePath != null && b.Hidden != true
                select b).ToList();
    }
}
