<#
    自动打包工具（制作者用）
    由项目根目录的 自动打包.bat 调用，也可以手动运行：
        powershell -NoProfile -ExecutionPolicy Bypass -File tools\自动打包.ps1 -Version 1.3

    流程：
        1. 校验版本号、工具链与 Godot 是否在运行；
        2. 用项目内 Godot 控制台版把游戏导出到临时目录（自包含 exe，约 190MB）；
        3. 新建 build\方块战斗 v<版本>_<时间>\，把 exe 改名为 方块战斗 v<版本>.exe，
           复制仓库根的 help.md，若 往期更新日志\ 有对应版本更新日志也复制一份；
        4. 用项目内 工具链\7z\7zr.exe 压成同名 .7z；
        5. 删除临时目录，打印发布物路径与大小。
    失败时保留临时目录，方便看日志排查。
#>
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Version
)

$ErrorActionPreference = 'Stop'

function Write-Step([string]$Message) {
    Write-Host ''
    Write-Host ('== ' + $Message + ' ==') -ForegroundColor Cyan
}

function Fail([string]$Message) {
    Write-Host ''
    Write-Host ('[错误] ' + $Message) -ForegroundColor Red
    exit 1
}

# 脚本在 tools\ 下，上一级就是项目根目录。
$toolsDir = $PSScriptRoot
$root = Split-Path -Parent $toolsDir

# ---------- 0. 版本号 ----------
$ver = $Version.Trim()
if ($ver -match '^[vV]') { $ver = $ver.Substring(1).Trim() }
if ([string]::IsNullOrWhiteSpace($ver)) { Fail '版本号不能为空。' }
if ($ver.Length -gt 40) { Fail '版本号太长（最多 40 个字符）。' }
if ($ver -match '[\\/:*?"<>|\x00-\x1F]') {
    Fail '版本号里不能包含 \ / : * ? " < > | 这些字符，也不能有换行。'
}

# ---------- 1. 检查必需文件 ----------
$projectFile = Join-Path $root 'godot\project.godot'
$godotExe = Join-Path $root '工具链\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe'
$dotnetExe = Join-Path $root '工具链\dotnet\dotnet.exe'
$sevenZip = Join-Path $root '工具链\7z\7zr.exe'
$helpFile = Join-Path $root 'help.md'
$updateLogDir = Join-Path $root '往期更新日志'

if (-not (Test-Path -LiteralPath $projectFile)) {
    Fail ('找不到游戏工程：' + $projectFile)
}
if (-not (Test-Path -LiteralPath $godotExe)) {
    Fail ('找不到 Godot 控制台版：' + $godotExe + [Environment]::NewLine +
        '换电脑时请把整个项目文件夹（含 工具链）一起复制。')
}
if (-not (Test-Path -LiteralPath $dotnetExe)) {
    Fail ('找不到 .NET：' + $dotnetExe + [Environment]::NewLine +
        '换电脑时请把整个项目文件夹（含 工具链）一起复制。')
}
if (-not (Test-Path -LiteralPath $sevenZip)) {
    Fail ('找不到 7z 压缩程序：' + $sevenZip + [Environment]::NewLine +
        '请从 https://www.7-zip.org/a/7zr.exe 下载 7zr.exe，放到 工具链\7z\ 文件夹里再试。')
}
if (-not (Test-Path -LiteralPath $helpFile)) {
    Fail ('找不到玩家说明：' + $helpFile)
}

# ---------- 2. 检查 Godot 是否在运行 ----------
$runningGodot = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like 'Godot*' })
if ($runningGodot.Count -gt 0) {
    $names = ($runningGodot | ForEach-Object { $_.ProcessName + '(PID ' + $_.Id + ')' }) -join '、'
    Fail ('检测到 Godot 正在运行：' + $names + '。请先关闭 Godot 编辑器/项目管理器和正在运行的游戏，再重新打包。')
}

# ---------- 3. 准备目录与文件名 ----------
$buildDir = Join-Path $root 'build'
if (-not (Test-Path -LiteralPath $buildDir)) {
    New-Item -ItemType Directory -Path $buildDir | Out-Null
}

$stamp = Get-Date -Format 'yyyy-MM-dd HH-mm'
$folderName = '方块战斗 v' + $ver + '_' + $stamp
$finalDir = Join-Path $buildDir $folderName
$archivePath = Join-Path $buildDir ($folderName + '.7z')
if ((Test-Path -LiteralPath $finalDir) -or (Test-Path -LiteralPath $archivePath)) {
    # 同一分钟内重复打包时补上秒，避免覆盖已有发布物。
    $stamp = Get-Date -Format 'yyyy-MM-dd HH-mm-ss'
    $folderName = '方块战斗 v' + $ver + '_' + $stamp
    $finalDir = Join-Path $buildDir $folderName
    $archivePath = Join-Path $buildDir ($folderName + '.7z')
}
if ((Test-Path -LiteralPath $finalDir) -or (Test-Path -LiteralPath $archivePath)) {
    Fail ('发布文件夹或压缩包已存在：' + $finalDir + '。请稍等几秒再打包。')
}

$tempDir = Join-Path $buildDir ('_打包临时_' + $stamp + '_' + $PID)
New-Item -ItemType Directory -Path $tempDir | Out-Null
$tempExe = Join-Path $tempDir '方块战斗.exe'

$logDir = Join-Path $root '工具链\构建日志'
if (-not (Test-Path -LiteralPath $logDir)) {
    New-Item -ItemType Directory -Path $logDir | Out-Null
}
$exportLog = Join-Path $logDir '导出.log'
$exportErr = Join-Path $logDir '导出.log.err'

# Godot 导出时要用 .NET 把运行时打进 exe；变量与 工具链\导出独立版.bat 保持一致。
$env:DOTNET_ROOT = Join-Path $root '工具链\dotnet'
$env:PATH = (Join-Path $root '工具链\dotnet') + ';' + (Join-Path $root '工具链\git\cmd') + ';' + $env:PATH
$env:DOTNET_CLI_HOME = Join-Path $root '工具链\dotnet-home'
$env:DOTNET_ROLL_FORWARD = 'Major'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$totalTimer = [System.Diagnostics.Stopwatch]::StartNew()

# ---------- 4. 导出 exe ----------
Write-Step ('1/5 导出 exe（版本 v' + $ver + '）')
Write-Host '正在导出，约 30 秒，请稍等……'
$argLine = '--headless --path "{0}" --export-release "Windows Desktop" "{1}"' -f (Join-Path $root 'godot'), $tempExe
# 先删掉上次的日志，避免把旧的 [ DONE ] 当成这次成功。
if (Test-Path -LiteralPath $exportLog) { Remove-Item -LiteralPath $exportLog -Force -ErrorAction SilentlyContinue }
if (Test-Path -LiteralPath $exportErr) { Remove-Item -LiteralPath $exportErr -Force -ErrorAction SilentlyContinue }

$exportTimer = [System.Diagnostics.Stopwatch]::StartNew()
try {
    $proc = Start-Process -FilePath $godotExe -ArgumentList $argLine `
        -RedirectStandardOutput $exportLog -RedirectStandardError $exportErr `
        -WindowStyle Hidden -PassThru
} catch {
    Fail ('无法启动 Godot：' + $_.Exception.Message + [Environment]::NewLine +
        '临时目录保留在：' + $tempDir)
}

# Godot 控制台版导出后偶尔不会自己退出（会一直挂着），所以不等待进程退出：
# 轮询日志里的 [ DONE ] savepack 与产物大小，最多等 5 分钟；完成后主动结束残留进程。
$deadline = (Get-Date).AddSeconds(300)
$done = $false
while ((Get-Date) -lt $deadline) {
    if ($proc.HasExited) { break }
    if (Test-Path -LiteralPath $exportLog) {
        $hasDone = $false
        try {
            $hasDone = Select-String -LiteralPath $exportLog -Pattern '\[ DONE \].*savepack' -Quiet -ErrorAction Stop
        } catch {
            $hasDone = $false
        }
        if ($hasDone -and (Test-Path -LiteralPath $tempExe)) {
            $size1 = (Get-Item -LiteralPath $tempExe).Length
            Start-Sleep -Milliseconds 500
            if (Test-Path -LiteralPath $tempExe) {
                $size2 = (Get-Item -LiteralPath $tempExe).Length
                if ($size1 -eq $size2 -and $size1 -ge 150000000) {
                    $done = $true
                    break
                }
            }
        }
    }
    Start-Sleep -Milliseconds 500
}
$exportTimer.Stop()

$killed = $false
if (-not $proc.HasExited) {
    if (-not $proc.WaitForExit(3000)) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
        $killed = $true
        Start-Sleep -Milliseconds 500
    }
}
$exitInfo = ''
$exitCodeValue = $null
if ($proc.HasExited) {
    try { $exitCodeValue = $proc.ExitCode } catch { $exitCodeValue = $null }
}
if ($killed) {
    $exitInfo = 'Godot 控制台版导出后没有自动退出，已由脚本结束。'
} elseif ($null -ne $exitCodeValue) {
    $exitInfo = 'Godot 退出码：' + $exitCodeValue + '。'
} else {
    $exitInfo = 'Godot 已退出。'
}

$logOk = $false
if (Test-Path -LiteralPath $exportLog) {
    try {
        $logOk = Select-String -LiteralPath $exportLog -Pattern '\[ DONE \].*savepack' -Quiet -ErrorAction Stop
    } catch {
        $logOk = $false
    }
}
if (-not ($done -or $logOk)) {
    Fail ('Godot 导出没有完成。' + $exitInfo + '日志：' + $exportLog +
        '；错误日志：' + $exportErr + '。临时目录保留在：' + $tempDir)
}
if (-not (Test-Path -LiteralPath $tempExe)) {
    Fail ('导出后没有找到 exe：' + $tempExe + '。请查看日志：' + $exportLog)
}

$tempExeInfo = Get-Item -LiteralPath $tempExe
if ($tempExeInfo.Length -lt 150000000) {
    Fail ('导出的 exe 只有 ' + [math]::Round($tempExeInfo.Length / 1MB, 1) +
        ' MB，小于 150MB，说明 .NET 没有打进去，不能发给玩家。临时目录保留在：' + $tempDir)
}
Write-Host ('导出完成：' + [math]::Round($tempExeInfo.Length / 1MB, 1) + ' MB，用时 ' +
    [math]::Round($exportTimer.Elapsed.TotalSeconds, 1) + ' 秒。' + $exitInfo)

# ---------- 5. 新建发布文件夹、改名、复制说明 ----------
Write-Step ('2/5 新建发布文件夹并给 exe 改名（v' + $ver + '）')
New-Item -ItemType Directory -Path $finalDir | Out-Null
$finalExe = Join-Path $finalDir ('方块战斗 v' + $ver + '.exe')
Move-Item -LiteralPath $tempExe -Destination $finalExe
Copy-Item -LiteralPath $helpFile -Destination (Join-Path $finalDir 'help.md')

$mdFiles = @('help.md')
Write-Host ('发布文件夹：' + $finalDir)
Write-Host ('游戏 exe：' + $finalExe)

Write-Step ('3/5 复制 v' + $ver + ' 的更新日志（如果有）')
$logCopied = $false
if (Test-Path -LiteralPath $updateLogDir) {
    $patternA = '^v?' + [regex]::Escape($ver) + '更新日志\.(md|txt)$'
    $patternB = '^更新日志 ?v?' + [regex]::Escape($ver) + '\.(md|txt)$'
    $found = @(Get-ChildItem -LiteralPath $updateLogDir -File -ErrorAction SilentlyContinue |
        Where-Object { ($_.Name -match $patternA) -or ($_.Name -match $patternB) } |
        Sort-Object Name)
    if ($found.Count -gt 0) {
        $pick = $found[0]
        Copy-Item -LiteralPath $pick.FullName -Destination (Join-Path $finalDir $pick.Name)
        $mdFiles += $pick.Name
        $logCopied = $true
        Write-Host ('已复制更新日志：' + $pick.Name)
    }
}
if (-not $logCopied) {
    Write-Host ('往期更新日志\ 里没有找到 v' + $ver + ' 的更新日志，这一步跳过，发布包只放 help.md。') -ForegroundColor Yellow
}

# ---------- 6. 压成 7z ----------
Write-Step '4/5 压成 7z 压缩包'
$compressTimer = [System.Diagnostics.Stopwatch]::StartNew()
Push-Location -LiteralPath $buildDir
try {
    & $sevenZip a -t7z -mx=5 $archivePath $folderName | Out-Null
    $zipExit = $LASTEXITCODE
} finally {
    Pop-Location
}
$compressTimer.Stop()
if ($zipExit -ne 0) {
    Fail ('7z 压缩失败（退出码 ' + $zipExit + '）。发布文件夹保留在：' + $finalDir)
}
if (-not (Test-Path -LiteralPath $archivePath)) {
    Fail ('没有生成 7z 压缩包：' + $archivePath)
}
& $sevenZip t $archivePath | Out-Null
if ($LASTEXITCODE -ne 0) {
    Fail ('7z 压缩包自检失败：' + $archivePath)
}
$archiveInfo = Get-Item -LiteralPath $archivePath
Write-Host ('压缩包：' + $archivePath)
Write-Host ('大小：' + [math]::Round($archiveInfo.Length / 1MB, 1) + ' MB，用时 ' +
    [math]::Round($compressTimer.Elapsed.TotalSeconds, 1) + ' 秒')

# ---------- 7. 删除临时文件 ----------
Write-Step '5/5 删除临时文件'
if (Test-Path -LiteralPath $tempDir) {
    Remove-Item -LiteralPath $tempDir -Recurse -Force
}
if (Test-Path -LiteralPath $tempDir) {
    Write-Host ('[提示] 临时文件夹没有删掉：' + $tempDir + '，可以手动删除。') -ForegroundColor Yellow
} else {
    Write-Host '临时文件已删除。'
}

# ---------- 8. 汇总 ----------
$totalTimer.Stop()
$finalExeInfo = Get-Item -LiteralPath $finalExe
Write-Host ''
Write-Host '---------------- 打包完成 ----------------' -ForegroundColor Green
Write-Host ('版本：v' + $ver)
Write-Host ('发布文件夹：' + $finalDir)
Write-Host ('  ' + (Split-Path $finalExe -Leaf) + '（' + [math]::Round($finalExeInfo.Length / 1MB, 1) + ' MB）')
foreach ($md in $mdFiles) {
    Write-Host ('  ' + $md)
}
Write-Host ('压缩包：' + $archivePath + '（' + [math]::Round($archiveInfo.Length / 1MB, 1) + ' MB）')
Write-Host ('总用时：' + [math]::Round($totalTimer.Elapsed.TotalSeconds, 1) + ' 秒')
exit 0
