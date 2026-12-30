#requires -Version 5.1
<#
.SYNOPSIS
    Install / reinstall the LiliyaFastLoad patch into the リンネのリビア game folder.

.DESCRIPTION
    Copies LiliyaFastLoad.dll into <game>\リンネのリビア_Data\Managed and registers it in
    ScriptingAssemblies.json + RuntimeInitializeOnLoads.json. The original two JSON files
    are backed up (first install only) to <game>\Optimization\backup.

.PARAMETER GameDir
    Path to the game folder (the folder that contains リンネのリビア.exe).
    If omitted, the script tries to find it from its own location, the current
    directory, LILIYA_GAME_DIR, D:\RE liliya, C:\RE liliya.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -GameDir "D:\RE liliya"
#>
param([string]$GameDir = '')

$ErrorActionPreference = 'Stop'
$scriptDir = $PSScriptRoot
. (Join-Path $scriptDir '_common.ps1')
$root = Resolve-LiliyaGameRoot -GameDir $GameDir -ScriptDir $scriptDir

$data   = Join-Path $root 'リンネのリビア_Data'
$man    = Join-Path $data 'Managed'
$opt    = Join-Path $root 'Optimization'
$backup = Join-Path $opt 'backup'
New-Item -ItemType Directory -Force -Path $opt, $backup | Out-Null

# --- locate the shipped DLL (dist\ next to the repo root, or beside the script) ---
$candidates = @(
    (Join-Path $scriptDir '..\dist\LiliyaFastLoad.dll'),
    (Join-Path $scriptDir '..\LiliyaFastLoad.dll'),
    (Join-Path $scriptDir 'LiliyaFastLoad.dll'),
    (Join-Path $scriptDir '..\..\dist\LiliyaFastLoad.dll')
)
$dll = $null
foreach ($c in $candidates) {
    if (Test-Path -LiteralPath $c) { $dll = (Resolve-Path -LiteralPath $c).Path; break }
}
if (-not $dll) { throw '找不到 LiliyaFastLoad.dll。请确认 dist\LiliyaFastLoad.dll 和脚本在同一个解压包里。' }

Write-Host "游戏目录: $root"
Write-Host "补丁 DLL: $dll"

# --- 1) back up the two JSON files (first install only; an existing backup is the pristine original) ---
foreach ($name in @('ScriptingAssemblies.json', 'RuntimeInitializeOnLoads.json')) {
    $src = Join-Path $data $name
    $bak = Join-Path $backup $name
    if (-not (Test-Path -LiteralPath $src)) { throw "缺少文件: $src" }
    if (-not (Test-Path -LiteralPath $bak)) {
        Copy-Item -LiteralPath $src -Destination $bak -Force
        Write-Host "已备份原版 $name"
    }
}

$utf8 = New-Object System.Text.UTF8Encoding($false)

# --- 2) ScriptingAssemblies.json: add "LiliyaFastLoad.dll" ---
$saPath = Join-Path $data 'ScriptingAssemblies.json'
$sa = Get-Content -LiteralPath $saPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($sa.names -notcontains 'LiliyaFastLoad.dll') {
    $sa.names += 'LiliyaFastLoad.dll'
    [System.IO.File]::WriteAllText($saPath, ($sa | ConvertTo-Json -Compress -Depth 6), $utf8)
    Write-Host 'ScriptingAssemblies.json: 已加入 LiliyaFastLoad.dll'
} else {
    Write-Host 'ScriptingAssemblies.json: 已经注册过'
}

# --- 3) RuntimeInitializeOnLoads.json: add the Boot.Init entry ---
$riPath = Join-Path $data 'RuntimeInitializeOnLoads.json'
$ri = Get-Content -LiteralPath $riPath -Raw -Encoding UTF8 | ConvertFrom-Json
$found = $false
foreach ($e in $ri.root) { if ($e.assemblyName -eq 'LiliyaFastLoad') { $found = $true; break } }
if (-not $found) {
    $entry = [pscustomobject]@{
        assemblyName = 'LiliyaFastLoad'
        nameSpace    = 'LiliyaFastLoad'
        className    = 'FastLoad'
        methodName   = 'Init'
        loadTypes    = 1
        isUnityClass = $false
    }
    $ri.root += $entry
    [System.IO.File]::WriteAllText($riPath, ($ri | ConvertTo-Json -Compress -Depth 6), $utf8)
    Write-Host 'RuntimeInitializeOnLoads.json: 已加入 LiliyaFastLoad.FastLoad.Init'
} else {
    Write-Host 'RuntimeInitializeOnLoads.json: 已经注册过'
}

# --- 4) copy the DLL into Managed (+ a copy in Optimization for local re-install) ---
Copy-Item -LiteralPath $dll -Destination (Join-Path $man 'LiliyaFastLoad.dll') -Force
Copy-Item -LiteralPath $dll -Destination (Join-Path $opt 'LiliyaFastLoad.dll') -Force

# --- 5) copy helper scripts next to the game for later (reinstall / uninstall / disable / enable) ---
foreach ($f in @('install.ps1', 'uninstall.ps1', 'disable.ps1', 'enable.ps1', '_common.ps1')) {
    $p = Join-Path $scriptDir $f
    if (Test-Path -LiteralPath $p) { Copy-Item -LiteralPath $p -Destination (Join-Path $opt $f) -Force }
}
foreach ($f in @('Install.cmd', 'Uninstall.cmd', 'Disable.cmd', 'Enable.cmd')) {
    $p = Join-Path $scriptDir "..\$f"
    if (Test-Path -LiteralPath $p) { Copy-Item -LiteralPath $p -Destination (Join-Path $opt $f) -Force }
}

# reinstalling always re-enables the patch
$dis = Join-Path $opt 'disable.txt'
if (Test-Path -LiteralPath $dis) {
    Remove-Item -LiteralPath $dis -Force
    Write-Host '已移除 disable.txt（重新启用补丁）'
}

Write-Host ''
Write-Host '安装完成。启动游戏即可（日志: Optimization\fastload.log）。'
