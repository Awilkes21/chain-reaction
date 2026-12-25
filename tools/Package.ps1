param(
    [string] $Godot = $env:GODOT4,
    [string] $RuntimePackages = $env:NUGET_PACKAGES
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
if (!$Godot) { $Godot = 'C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe' }
if (!$RuntimePackages) { $RuntimePackages = Join-Path $HOME '.nuget\packages' }
if (Test-Path '.godot\sdk10\dotnet.exe') {
    $env:DOTNET_ROOT = "$PWD\.godot\sdk10"
    $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
    $env:DOTNET_CLI_HOME = "$PWD\.godot\cli"
    $RuntimePackages = "$PWD\.godot\packages"
}
$env:NUGET_PACKAGES = $RuntimePackages
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'

# Prefer the isolated template cache when it has already been populated.
if (Test-Path '.godot\releasehome\Godot\export_templates\4.8.stable.mono\windows_release_x86_64.exe') {
    $env:APPDATA = "$PWD\.godot\releasehome"
    $env:LOCALAPPDATA = $env:APPDATA
}

# A new staging folder prevents an older export leaving DLLs in this build.
$stage = Join-Path "$PWD\.godot" ("pack-" + [guid]::NewGuid().ToString('N'))
$game = Join-Path $stage 'ChainReaction'
[void][IO.Directory]::CreateDirectory($game)
[void][IO.Directory]::CreateDirectory("$PWD\dist")
function Invoke-GodotRelease([string[]] $Options) {
    $process = Start-Process -FilePath $Godot -WindowStyle Hidden -ArgumentList $Options -WorkingDirectory $PWD.Path -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Godot failed. Inspect the log in $stage" }
}
Invoke-GodotRelease @('--headless', '--path', '.', '--log-file', ('"' + $stage + '\export.log"'), '--export-release', '"Windows Desktop"', ('"' + $game + '\ChainReaction.exe"'))
Invoke-GodotRelease @('--headless', '--path', '.', '--log-file', ('"' + $stage + '\credits.log"'), '--script', 'tools/Credits.gd', '--', ('"' + $game + '"'))
$data = Join-Path $game 'data_ChainReaction_windows_x86_64'
$config = Get-Content -Raw -LiteralPath "$data\ChainReaction.runtimeconfig.json" | ConvertFrom-Json
$version = ($config.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' }).version
$runtime = Join-Path $RuntimePackages "microsoft.netcore.app.runtime.win-x64\$version"
Copy-Item -LiteralPath "$runtime\LICENSE.TXT" -Destination "$game\DotNet-License.txt"
Copy-Item -LiteralPath "$runtime\THIRD-PARTY-NOTICES.TXT" -Destination "$game\DotNet-ThirdParty.txt"
Copy-Item -LiteralPath 'tools\StartHere.txt' -Destination $game
foreach ($file in 'ChainReaction.exe','ChainReaction.pck','Godot-Notices.txt','data_ChainReaction_windows_x86_64\coreclr.dll') {
    if (!(Test-Path -LiteralPath "$game\$file")) { throw "Missing $file" }
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = "$stage\ChainReaction-win-x64.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($game, $archive, [IO.Compression.CompressionLevel]::Optimal, $true)

# Verify the actual distributed archive, independently of the editor cache.
[IO.Compression.ZipFile]::ExtractToDirectory($archive, "$stage\play")
$executable = "$stage\play\ChainReaction\ChainReaction.exe"
$test = Start-Process -FilePath $executable -WorkingDirectory (Split-Path $executable) -WindowStyle Hidden -ArgumentList @('--headless', '--log-file', ('"' + $stage + '\audit.log"'), '--', '--audit') -Wait -PassThru
if ($test.ExitCode -ne 0 -or !(Select-String -Path "$stage\audit.log" -SimpleMatch 'Audit passed')) {
    throw "Export failed the gameplay audit. See $stage\audit.log"
}
Get-Content -LiteralPath "$stage\audit.log" -Tail 4
Copy-Item -LiteralPath $archive -Destination "$PWD\dist\ChainReaction-win-x64.zip"
Get-FileHash -LiteralPath "$PWD\dist\ChainReaction-win-x64.zip" | Format-List
