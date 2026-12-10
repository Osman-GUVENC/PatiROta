@echo off
setlocal
cd /d "%~dp0"
set "SDK=dotnet"
if exist "%~dp0..\..\work\dotnet\dotnet.exe" (
    set "SDK=%~dp0..\..\work\dotnet\dotnet.exe"
    set "DOTNET_ROOT=%~dp0..\..\work\dotnet"
    set "DOTNET_CLI_HOME=%~dp0..\..\work"
    set "NUGET_PACKAGES=%~dp0..\..\work\nuget"
)
"%SDK%" --version >nul 2>&1
if errorlevel 1 (
    echo Once .NET 10 SDK kurun: https://dotnet.microsoft.com/download/dotnet/10.0
    pause
    exit /b 1
)
echo Uygulama hazir oldugunda tarayicidan http://localhost:5096 adresini acin.
echo Durdurmak icin bu pencerede Ctrl+C basin.
"%SDK%" run --launch-profile PatiRota
if errorlevel 1 pause
