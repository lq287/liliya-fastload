# Shared helpers for the LiliyaFastLoad installer scripts.

function Find-LiliyaGameRoot {
    param([string]$StartPath)
    if ([string]::IsNullOrWhiteSpace($StartPath)) { return $null }
    $p = $StartPath.Trim().Trim('"')
    if (-not (Test-Path -LiteralPath $p)) { return $null }
    $d = Get-Item -LiteralPath $p
    if (-not $d.PSIsContainer) { $d = $d.Parent }
    for ($i = 0; $i -lt 10 -and $d; $i++) {
        $data = Join-Path $d.FullName 'リンネのリビア_Data'
        if (Test-Path -LiteralPath (Join-Path $data 'Managed\Assembly-CSharp.dll')) { return $d.FullName }
        if (Test-Path -LiteralPath (Join-Path $d.FullName 'リンネのリビア.exe')) { return $d.FullName }
        $d = $d.Parent
    }
    return $null
}

function Resolve-LiliyaGameRoot {
    param([string]$GameDir, [string]$ScriptDir)
    if (-not [string]::IsNullOrWhiteSpace($GameDir)) {
        $r = Find-LiliyaGameRoot $GameDir
        if (-not $r) { throw "不是有效的游戏目录：$GameDir（里面应该有 リンネのリビア_Data 和 リンネのリビア.exe）" }
        return $r
    }
    $candidates = @($ScriptDir, (Split-Path -Parent $ScriptDir), (Get-Location).Path, $env:LILIYA_GAME_DIR, 'D:\RE liliya', 'C:\RE liliya')
    foreach ($c in $candidates) {
        $r = Find-LiliyaGameRoot $c
        if ($r) { return $r }
    }
    throw '找不到游戏目录。请在游戏目录下运行，或指定 -GameDir "<游戏目录>"。'
}
