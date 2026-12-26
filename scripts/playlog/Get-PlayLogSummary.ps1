# プレイの記録（spec 038、*.jsonl）を読み、ステージごとの表を出す。既定は最新の1周。
# 例: pwsh -NoProfile -File scripts/playlog/Get-PlayLogSummary.ps1
#   -List … 記録の一覧   -Path <ファイル> … その1周だけ
param([string]$Path = '', [switch]$List)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
$settings = Get-Content "$repo/ProjectSettings/ProjectSettings.asset"
$company = (($settings | Select-String '^\s*companyName: (.+)$').Matches[0].Groups[1].Value).Trim()
$product = (($settings | Select-String '^\s*productName: (.+)$').Matches[0].Groups[1].Value).Trim()
$folder = Join-Path (Split-Path $env:LOCALAPPDATA) "LocalLow/$company/$product/PlayLogs"

function Read-Log([string]$file) {
    # 書いている途中で閉じた最後の行は読み飛ばす。
    foreach ($line in [IO.File]::ReadLines($file)) { try { $line | ConvertFrom-Json } catch { } }
}
function Get-Mean($values) {
    $v = @($values | Where-Object { $null -ne $_ })
    if ($v.Count) { [math]::Round(($v | Measure-Object -Average).Average, 1).ToString('0.0') } else { '-' }
}

if ($List) {
    Get-ChildItem $folder -Filter *.jsonl | Sort-Object Name | ForEach-Object {
        $rows = @(Read-Log $_.FullName); $stages = @($rows | Where-Object e -eq 'stage')
        [pscustomobject]@{ File = $_.Name; 行 = $rows.Count; 最後のステージ = if ($stages) { $stages[-1].stage } else { '-' }; やり直し = @($stages | Where-Object retry).Count }
    } | Format-Table -AutoSize
    return
}
if (-not $Path) {
    $latest = Get-ChildItem $folder -Filter *.jsonl -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -Last 1
    if (-not $latest) { throw "記録がない: $folder" }
    $Path = $latest.FullName
}
$log = @(Read-Log $Path)
"記録: $Path"

# ステージの始まりごとに分ける（やり直しは別の行）。
$tries = [Collections.Generic.List[object]]::new(); $rows = $null
foreach ($r in $log) {
    if ($r.e -eq 'stage') { $rows = [Collections.Generic.List[object]]::new(); $tries.Add($rows) }
    if ($null -ne $rows) { $rows.Add($r) }
}
$table = foreach ($t in $tries) {
    $start = $t[0]; $end = $t | Where-Object e -eq 'end' | Select-Object -First 1
    $spins = @($t | Where-Object { $_.e -eq 'spin' -and -not $_.showcase })
    $kills = @($t | Where-Object { $_.e -eq 'kill' -and -not $_.showcase })
    $secs = @($t | Where-Object e -eq 'sec')
    $waves = @($t | Where-Object e -eq 'wave' | ForEach-Object wave)
    $idle = @($waves | Where-Object { $w = $_; -not ($spins | Where-Object wave -eq $w) }).Count
    [pscustomobject][ordered]@{
        St = "$($start.stage)$(if ($start.retry) { '*' })"; 型 = $start.pattern
        結果 = if ($end) { if ($end.win) { '勝' } else { '負' } } else { '中断' }
        秒 = if ($secs) { [int]$secs[-1].t } else { 0 }
        回した = $spins.Count; 賭け = Get-Mean $spins.bet
        '回さず/波' = "$idle/$($waves.Count)"
        敵なし秒 = @($secs | Where-Object { -not $_.enemies }).Count
        倒した = $kills.Count; スロットで = @($kills | Where-Object slot).Count
        '倒すまで秒' = Get-Mean $kills.lived
        ライフ減 = [int](@($t | Where-Object e -eq 'damage') | Measure-Object lost -Sum).Sum
        置いた = @($t | Where-Object e -eq 'place').Count; 倒れた = @($t | Where-Object e -eq 'fell').Count
        '¥始' = $start.money; '¥終' = if ($end) { $end.money } else { '-' }
        'ｺｲﾝ始' = $start.coins; 'ｺｲﾝ終' = if ($end) { $end.coins } else { '-' }
    }
}
# 1つの表だと端末の幅で右の列が落ちるので2つに分ける。
($table | Format-Table St, 型, 結果, 秒, 回した, 賭け, '回さず/波', 敵なし秒, 倒した, スロットで, '倒すまで秒' | Out-String -Width 200).Trim()
''
($table | Format-Table St, ライフ減, 置いた, 倒れた, '¥始', '¥終', 'ｺｲﾝ始', 'ｺｲﾝ終' | Out-String -Width 200).Trim()
''
'* はやり直し。倒すまで秒は出てから倒れるまでの平均。スロットでは揃いのターン中に倒した数（毒の続きは含まない）。'
''
'敵の種類ごとの、倒すまでの秒（数）'
foreach ($t in $tries) {
    $kinds = @($t | Where-Object { $_.e -eq 'kill' -and -not $_.showcase }) | Group-Object enemy | Sort-Object Name | ForEach-Object { "$($_.Name) $(Get-Mean $_.Group.lived)($($_.Count))" }
    "  $($t[0].stage)$(if ($t[0].retry) { '*' }): $($kinds -join '  ')"
}
''
'置いた味方'
foreach ($t in $tries) {
    $units = @($t | Where-Object e -eq 'place') | Group-Object unit | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Count)" }
    "  $($t[0].stage)$(if ($t[0].retry) { '*' }): $($units -join '  ')"
}
''
'強化の順: ' + ((@($log | Where-Object e -eq 'upgrade') | ForEach-Object { "$($_.unit)$($_.level)(St$($_.stage))" }) -join ' → ')
'3択: ' + ((@($log | Where-Object e -eq 'reward') | ForEach-Object { "St$($_.stage) $($_.chosen -replace '^shift:')" }) -join ' / ')
"一時停止 $(@($log | Where-Object e -eq 'pause').Count) 回、コイン不足でレバーを引いた $(@($log | Where-Object e -eq 'nocoin').Count) 回"
