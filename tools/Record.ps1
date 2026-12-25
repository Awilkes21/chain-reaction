param([string] $Godot = $env:GODOT4)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
if (!$Godot) { $Godot = 'C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe' }
if (Test-Path '.godot\sdk10\dotnet.exe') {
    $env:DOTNET_ROOT = "$PWD\.godot\sdk10"
    $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
    $env:DOTNET_CLI_HOME = "$PWD\.godot\cli"
    $env:NUGET_PACKAGES = "$PWD\.godot\packages"
    $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
}
[void][IO.Directory]::CreateDirectory("$PWD\dist")
dotnet run --project Lab -c Release -- showcase
if ($LASTEXITCODE) { throw "Replay generation failed" }
dotnet build ChainReaction.csproj -c Debug --nologo
if ($LASTEXITCODE) { throw "Godot build failed" }
$log = "$PWD\.godot\showcase\render.log"
$options = @('--path', '.', '--fixed-fps', '30', '--write-movie', '.godot/showcase/reel.avi', '--log-file', ('"' + $log + '"'), '--', '--showcase')
$process = Start-Process -FilePath $Godot -WindowStyle Hidden -ArgumentList $options -WorkingDirectory $PWD.Path -Wait -PassThru
if ($process.ExitCode -ne 0 -or !(Select-String -Path $log -SimpleMatch 'Showcase complete.')) {
    throw "Recording failed. Inspect $log"
}
ffmpeg -v error -y -i .godot/showcase/reel.avi -vf "scale=in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p" -color_primaries bt709 -color_trc bt709 -colorspace bt709 -c:v libx264 -crf 17 -preset slow -g 60 -af "volume=2dB" -c:a aac -b:a 160k -movflags +faststart dist/chain-reaction.mp4
if ($LASTEXITCODE) { throw "Video encoding failed" }
ffmpeg -v error -y -ss 23.1 -i dist/chain-reaction.mp4 -frames:v 1 -c:v libwebp -quality 93 dist/chain-reaction.webp
if ($LASTEXITCODE) { throw "Poster capture failed" }
ffprobe -v error -show_entries format=duration,size:stream=codec_name,width,height,nb_frames -of default=nw=1 dist/chain-reaction.mp4
