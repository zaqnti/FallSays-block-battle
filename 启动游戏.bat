@echo off
cd /d "%~dp0"
if not exist "godot\project.godot" (
    echo [错误] 找不到 Godot 工程目录 godot\！
    pause
    exit /b 1
)
if not exist "Godot 安装目录\Godot_v4.7.2-stable_mono_win64.exe" (
    echo [错误] 找不到 Godot 4.7.2（预期路径 Godot 安装目录）。
    echo 请确认 Godot 装在哪里，或用 Godot 编辑器打开 godot\project.godot。
    pause
    exit /b 1
)
start "" "Godot 安装目录\Godot_v4.7.2-stable_mono_win64.exe" --path "%~dp0godot"
