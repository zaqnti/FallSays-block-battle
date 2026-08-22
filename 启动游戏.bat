@echo off
cd /d "%~dp0"
if not exist "runtime\python.exe" (
    echo [错误] 找不到游戏运行环境！
    echo 请确认整个游戏文件夹是完整的（里面应该有 runtime 文件夹）。
    pause
    exit /b 1
)
start "" runtime\python.exe 主程序.py %* --hide-console
exit
