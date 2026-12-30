#requires -Version 5.1
<#
.SYNOPSIS
    Build LiliyaFastLoad.dll from src\*.cs against the game's own Managed assemblies.

.DESCRIPTION
    Needs a Roslyn C# compiler (Visual Studio Build Tools: ...\MSBuild\Current\Bin\Roslyn\csc.exe),
    or set LILIYA_CSC to a csc.exe path. It references every DLL in <game>\リンネのリビア_Data\Managed
    (no game files are copied into this repository).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1 -GameDir "D:\RE liliya"
#>
param([string]$GameDir = '', [string]$OutDir = '')

$ErrorActionPreference = 'Stop'
$scriptDir = $PSScriptRoot
$repoRoot  = Split-Path -Parent $scriptDir
. (Join-Path $scriptDir '_common.ps1')
$root = Resolve-LiliyaGameRoot -GameDir $GameDir -ScriptDir $scriptDir
$man  = Join-Path $root 'リンネのリビア_Data\Managed'

if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $repoRoot 'dist' }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$csc = $null
if ($env:LILIYA_CSC -and (Test-Path -LiteralPath $env:LILIYA_CSC)) { $csc = $env:LILIYA_CSC }
if (-not $csc) {
    $pf86 = ${env:ProgramFiles(x86)}
    $pf   = $env:ProgramFiles
    $cands = @(
        (Join-Path $pf86 'Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'),
        (Join-Path $pf   'Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'),
        (Join-Path $pf86 'Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe'),
        (Join-Path $pf   'Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe'),
        (Join-Path $pf   'Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe'),
        (Join-Path $pf   'Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe')
    )
    foreach ($c in $cands) { if (Test-Path -LiteralPath $c) { $csc = $c; break } }
}
if (-not $csc) {
    throw '找不到 Roslyn csc.exe。请安装 Visual Studio Build Tools，或设置环境变量 LILIYA_CSC 指向 csc.exe。'
}

$outDll = Join-Path $OutDir 'LiliyaFastLoad.dll'
$list = @('-nologo', '-target:library', '-nostdlib+', '-noconfig', '-langversion:latest',
          '-nowarn:0618,0219,0169,0168,0414,0649,0436', ('-out:' + $outDll))
Get-ChildItem -LiteralPath $man -Filter *.dll |
    Where-Object { $_.Name -ne 'LiliyaFastLoad.dll' } |
    ForEach-Object { $list += ('-r:' + $_.FullName) }
Get-ChildItem -LiteralPath (Join-Path $repoRoot 'src') -Filter *.cs |
    Sort-Object Name |
    ForEach-Object { $list += $_.FullName }

Write-Host "csc: $csc"
Write-Host "out: $outDll"
& $csc @list
if ($LASTEXITCODE -ne 0) { throw "编译失败 (exit $LASTEXITCODE)" }
Write-Host "OK"
