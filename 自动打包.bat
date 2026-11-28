@echo off
chcp 936 >nul
rem 自动打包入口：输入版本号后交给 tools\自动打包.ps1，依次完成导出、改名、复制说明、压 7z、清理临时文件。
setlocal
cd /d "%~dp0"

echo ==========================================
echo            方块战斗 自动打包
echo ==========================================
echo 导出前请先关闭 Godot 编辑器和正在运行的游戏。
echo.

set "VER=%~1"
if not defined VER set /p "VER=请输入本次版本号（例如 1.3，可带 v 前缀）："
if not defined VER (
    echo [错误] 没有输入版本号，已取消。
    pause
    exit /b 1
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\自动打包.ps1" -Version "%VER%"
set "EXITCODE=%ERRORLEVEL%"

echo.
if "%EXITCODE%"=="0" (
    echo [完成] 可以按上面的路径把 7z 压缩包发给玩家。
    pause
    exit /b 0
)

echo [失败] 自动打包没有完成，请按上面的中文提示处理。
pause
exit /b 1
