# 計画: GUI とアイコンの全面作り直し

## 方針
- 形は `Runtime/UI/NeonFrame` に集める。角の丸い形に、左上と右下を切った形（Cut）と、左右の辺が斜めの形（四隅の x のずれ）を足す。一時停止・3択・リザルト・ヘルプの枠はこれを使っているので一緒に揃う。
- 立体の部品（レバー・ストップボタン・段）とアイコンは、見本の SVG から透過 PNG にする（`Art/Ui/Hud/`、元は `Artifacts/design/032-gui-redesign/hud5.js`）。
- 数字は `NumericOnly SDF` の中身だけを差し替える（名前と GUID は残す）。元の字は Barlow Semi Condensed Bold Italic（SIL OFL）、面に明暗の帯を貼り、色は今までどおり文字の色で決める。
- シーンは Setup メニューで作り替える。`GUI Redesign Battle (spec 032)` → 既存の画面の Setup → `GUI Redesign Title (spec 032)`。

## 影響
- Runtime: `NeonFrame`、`OperationBarStatus`、`UnitBarIcon`、`UnitUpgradeIcon`、`SlotCabinet`（枚数の表示）、`StageTrack`、`ResultScreen`、`RewardChoiceScreen`、`BattleIntroView`、`HelpScreen`。新規: `SlotControlDeck`、`SevenSegment`、`SegmentBar`。
- 筐体の 3D モデルはリールを下げるため作り直す。Title は Game の筐体を写すので最後に作り直す。
- 文字あり版は更新を止めている。文字なし版の値だけ正しく保つ。

## リスク
- `TextModeLayout` は Play の開始時に文字なし版の値を書き戻す。動かした部品は両方の版の値を今の値にする。
- 金の縁は札とつまみの位置を実行時に読むので、つまみを高くしても付いてくる。画像で確かめる。
