# 計画（spec 038）

- `Runtime/Flow/PlayLogFile.cs`: 1周1ファイル（`yyyyMMdd-HHmmss-fff.jsonl`、1行1出来事）。1行ごとに書き出す。書けなければ警告1回で以後は何もしない。
- `Runtime/Flow/PlayRecorder.cs`: `RunController.Start` が自分に付ける（シーンは変えない）。`LateUpdate` で前のフレームとの違いを書く。倒した敵・倒れた味方・レバーは event から。
- 自動テストは `PlayModeTestSetup`、撮影は `TrailerCapture` が `PlayRecorder.Disabled = true` にする。MCP で Play を動かすときも `true` にする。
- `WaveSchedule.Pattern` を足した（記録に出現パターンを書くため）。
- 集計: `scripts/playlog/Get-PlayLogSummary.ps1`（既定は最新の1周、`-List`、`-Path`）。
- リスク: 毒の続きのダメージで倒した敵は、スロットで倒した数に入らない（集計の注記に書く）。
