@echo off
chcp 936 >nul
rem 开发版启动器：只使用游戏文件夹里的 工具链\ 前置，不依赖本机安装的 Godot/.NET。
setlocal
cd /d "%~dp0"

if not exist "godot\project.godot" (
    echo [错误] 找不到游戏工程目录 godot\。
    echo 请确认双击的是游戏项目文件夹里的 启动游戏.bat。
    pause
    exit /b 1
)

set "LOCAL_GODOT=%~dp0工具链\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
set "LOCAL_DOTNET=%~dp0工具链\dotnet\dotnet.exe"

if not exist "%LOCAL_GODOT%" (
    echo [错误] 找不到游戏文件夹内的 Godot 前置。
    echo 预期位置：工具链\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe
    echo 换电脑时请把整个项目文件夹一起复制（工具链 文件夹不能少）。
    pause
    exit /b 1
)

if not exist "%LOCAL_DOTNET%" (
    echo [错误] 找不到游戏文件夹内的 .NET 前置：工具链\dotnet\dotnet.exe
    echo 换电脑时请把整个项目文件夹一起复制（工具链 文件夹不能少）。
    pause
    exit /b 1
)

rem 让 Godot 使用游戏文件夹里的 .NET；本机没装 .NET 也能启动。
set "DOTNET_ROOT=%~dp0工具链\dotnet"
set "PATH=%~dp0工具链\dotnet;%~dp0工具链\git\cmd;%PATH%"
set "DOTNET_CLI_HOME=%~dp0工具链\dotnet-home"
set "DOTNET_ROLL_FORWARD=Major"
set "DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"

start "" "%LOCAL_GODOT%" --path "%~dp0godot"
