param(
  [ValidateSet("x64", "arm64")]
  [string]$Arch = "x64"
)

$OUTPUT_PATH = if ($Arch -eq "arm64") { "./_Publish_arm64" } else { "./_Publish" }
$INNO_SETUP_COMPILER = "C:/Program Files (x86)/Inno Setup 6/ISCC.exe"

Write-Output "Building NativeMessagingHost...."
if ($Arch -eq "arm64") {
  rustup target add aarch64-pc-windows-msvc
  cargo build --release --workspace --target aarch64-pc-windows-msvc
}
else {
  cargo build --release --workspace
}

Write-Output "Building Hurl...."
dotnet restore

Write-Output "Building Hurl app...."
dotnet publish .\Source\Hurl.App\Hurl.App.csproj -c Release -r win-$Arch -o $OUTPUT_PATH

Write-Output "Building Installer...."
& $INNO_SETUP_COMPILER "/DArch=$Arch" ./Utils/installer.iss
