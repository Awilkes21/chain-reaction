@echo off
setlocal
cd /d "%~dp0"
if exist ".godot\sdk10\dotnet.exe" (
    set "DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0"
    set "DOTNET_ROOT=%CD%\.godot\sdk10"
    set "PATH=%CD%\.godot\sdk10;%PATH%"
    set "NUGET_PACKAGES=%CD%\.godot\packages"
    set "DOTNET_CLI_HOME=%CD%\.godot\cli"
)
if /i "%~1"=="test" goto tests
if /i "%~1"=="lab" goto lab
if not defined GODOT4 set "GODOT4=C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe"
if not exist "%GODOT4%" (
    echo Set GODOT4 to your Godot 4.8 .NET executable.
    exit /b 1
)
dotnet build ChainReaction.csproj -c Debug --nologo
if errorlevel 1 exit /b 1
if /i "%~1"=="editor" (
    "%GODOT4%" --editor --path .
) else if /i "%~1"=="audit" (
    "%GODOT4%" --headless --path . -- --audit
) else (
    "%GODOT4%" --path .
)
exit /b %errorlevel%

:tests
dotnet test Tests\Circuit.Tests.csproj
exit /b %errorlevel%

:lab
dotnet run --project Lab -c Release -- %2 %3 %4 %5 %6 %7 %8 %9
exit /b %errorlevel%
