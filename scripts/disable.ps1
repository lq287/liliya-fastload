#requires -Version 5.1
<#
.SYNOPSIS
    Temporarily disable the LiliyaFastLoad patch without removing any file.
    Creates <game>\Optimization\disable.txt - the mod checks for this file at startup
    and does nothing when it exists.
#>
param([string]$GameDir = '')

$ErrorActionPreference = 'Stop'
$scriptDir = $PSScriptRoot
. (Join-Path $scriptDir '_common.ps1')
$root = Resolve-LiliyaGameRoot -GameDir $GameDir -ScriptDir $scriptDir
$opt = Join-Path $root 'Optimization'
New-Item -ItemType Directory -Force -Path $opt | Out-Null
Set-Content -LiteralPath (Join-Path $opt 'disable.txt') -Value 'disabled' -Encoding ASCII
Write-Host "已临时禁用：$opt\disable.txt （下次启动游戏不加载补丁）"
Write-Host '重新启用请运行 Enable.cmd'
