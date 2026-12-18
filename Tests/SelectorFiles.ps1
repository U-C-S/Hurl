# Run on a Windows desktop with Hurl stopped and no automatic PDF handling rules or transient default.
using namespace System.Windows.Automation
param([string]$Hurl = "$PSScriptRoot\..\_Publish\Hurl.exe")

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
if (Get-Process -Name Hurl -ErrorAction SilentlyContinue) {
    throw 'Close Hurl before running this test.'
}

function Wait-FileSelection([string[]]$Expected) {
    $condition = [PropertyCondition]::new([AutomationElement]::NameProperty, "$($Expected.Count) files")
    $timeout = [DateTime]::UtcNow.AddSeconds(15)
    do {
        Start-Sleep -Milliseconds 100
        $app.Refresh()
        if ($app.HasExited) { throw 'Hurl exited before displaying the selector.' }
        if ($app.MainWindowHandle -eq [IntPtr]::Zero) { continue }
        $window = [AutomationElement]::FromHandle($app.MainWindowHandle)
        $summary = $window.FindFirst([TreeScope]::Descendants, $condition)
        if ($summary -and $summary.Current.HelpText -ceq ($Expected -join [Environment]::NewLine)) {
            return
        }
    } while ([DateTime]::UtcNow -lt $timeout)
    throw "Expected the selector to list these paths in order exactly once: $Expected"
}

$folder = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
try {
    $files = foreach ($name in 'first.pdf', 'two words.pdf', 'redirect.pdf') {
        (New-Item -ItemType File -Path (Join-Path $folder.FullName $name)).FullName
    }
    $app = Start-Process -FilePath $Hurl -ArgumentList ('"{0}" "{1}"' -f $files[0], $files[1]) -PassThru
    Wait-FileSelection -Expected $files[0..1]
    Start-Process -FilePath $Hurl -ArgumentList ('"{0}"' -f $files[2])
    Wait-FileSelection -Expected $files
} finally {
    if ($app -and !$app.HasExited) { [void]$app.CloseMainWindow() }
    Remove-Item -LiteralPath $folder.FullName -Recurse
}
