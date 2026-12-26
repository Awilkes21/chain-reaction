@echo off
setlocal
cd /d "%~dp0.."
set "OUT=dist\LabDesk-win-x64"
dotnet publish LabDesk\LabDesk.csproj -c Release -r win-x64 --self-contained true -o "%OUT%" || exit /b 1
for %%F in (LabDesk.exe "Start Lab.cmd" wwwroot\index.html Models\reinforced.json) do (
    if not exist "%OUT%\%%~F" (
        echo Missing %%~F
        exit /b 1
    )
)
powershell.exe -NoProfile -Command "Compress-Archive -Path 'dist/LabDesk-win-x64/*' -DestinationPath 'dist/Chain-Reaction-Lab-win-x64.zip' -Force -CompressionLevel Fastest"
exit /b %errorlevel%
