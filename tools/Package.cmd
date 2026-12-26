@echo off
setlocal
cd /d "%~dp0.."
if exist ".godot\sdk10\dotnet.exe" (
    set "DOTNET_ROOT=%CD%\.godot\sdk10"
    set "PATH=%CD%\.godot\sdk10;%PATH%"
    set "DOTNET_CLI_HOME=%CD%\.godot\cli"
    set "NUGET_PACKAGES=%CD%\.godot\packages"
)
set "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0"
dotnet run --file tools\Package.cs -- %*
exit /b %errorlevel%
