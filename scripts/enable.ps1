#requires -Version 5.1
<#
.SYNOPSIS
    Re-enable the LiliyaFastLoad patch after Disable.cmd (deletes disable.txt).
#>
param([string]$GameDir = '')

$ErrorActionPreference = 'Stop'
$scriptDir = $PSScriptRoot
. (Join-Path $scriptDir '_common.ps1')
$root = Resolve-LiliyaGameRoot -GameDir $GameDir -ScriptDir $scriptDir
$dis = Join-Path $root 'Optimization\disable.txt'
if (Test-Path -LiteralPath $dis) {
    Remove-Item -LiteralPath $dis -Force
    Write-Host '已重新启用（删除 disable.txt）。'
} else {
    Write-Host '补丁本来就是启用状态（没有 disable.txt）。'
}
