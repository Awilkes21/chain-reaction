@echo off
setlocal
cd /d "%~dp0"
if exist ".godot\sdk10\dotnet.exe" (
    set "DOTNET_ROOT=%CD%\.godot\sdk10"
    set "PATH=%CD%\.godot\sdk10;%PATH%"
    set "NUGET_PACKAGES=%CD%\.godot\packages"
    set "DOTNET_CLI_HOME=%CD%\.godot\cli"
)
dotnet run --project LabDesk -c Release -- --open
exit /b %errorlevel%
