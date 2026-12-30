#requires -Version 5.1
<#
.SYNOPSIS
    Remove the LiliyaFastLoad patch from the リンネのリビア game folder and restore the
    original ScriptingAssemblies.json / RuntimeInitializeOnLoads.json.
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
$utf8   = New-Object System.Text.UTF8Encoding($false)

Write-Host "游戏目录: $root"

$restored = 0
foreach ($name in @('ScriptingAssemblies.json', 'RuntimeInitializeOnLoads.json')) {
    $dst = Join-Path $data $name
    $bak = Join-Path $backup $name
    if (Test-Path -LiteralPath $bak) {
        Copy-Item -LiteralPath $bak -Destination $dst -Force
        Write-Host "已还原 $name（来自 Optimization\backup）"
        $restored++
        continue
    }
    # fallback: no backup - strip only our entries
    try {
        if ($name -eq 'ScriptingAssemblies.json') {
            $j = Get-Content -LiteralPath $dst -Raw -Encoding UTF8 | ConvertFrom-Json
            $new = @($j.names | Where-Object { $_ -ne 'LiliyaFastLoad.dll' })
            if ($new.Count -ne $j.names.Count) {
                $j.names = $new
                [System.IO.File]::WriteAllText($dst, ($j | ConvertTo-Json -Compress -Depth 6), $utf8)
                Write-Host "已从 $name 移除 LiliyaFastLoad.dll"
            }
        } else {
            $j = Get-Content -LiteralPath $dst -Raw -Encoding UTF8 | ConvertFrom-Json
            $new = @($j.root | Where-Object { $_.assemblyName -ne 'LiliyaFastLoad' })
            if ($new.Count -ne $j.root.Count) {
                $j.root = $new
                [System.IO.File]::WriteAllText($dst, ($j | ConvertTo-Json -Compress -Depth 6), $utf8)
                Write-Host "已从 $name 移除 LiliyaFastLoad 启动项"
            }
        }
    } catch {
        Write-Warning "处理 $name 失败：$($_.Exception.Message)"
    }
}

$dll = Join-Path $man 'LiliyaFastLoad.dll'
if (Test-Path -LiteralPath $dll) {
    Remove-Item -LiteralPath $dll -Force
    Write-Host '已删除 Managed\LiliyaFastLoad.dll'
}

Write-Host ''
Write-Host '卸载完成（存档没有被改动）。'
