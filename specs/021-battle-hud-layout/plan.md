# 021 計画

## 方針
- 部品は作り直さず、今の部品（`OperationBarStatus` の参照先、札の `UnitBarIcon`/`UnitUpgradeIcon`）を新しい入れ物へ移す。シリアライズ参照はそのまま残る。移動と新しい配置は新しい Setup `Tools/UnitySlotTower/Setup/Battle HUD Layout (spec 021)`（`Editor/Setup/BattleHudLayoutSetup.cs`）が1回で行い、文字なし・文字ありの両方の `TextModeLayout` の値を置き直す。
- 古い Setup（`BattleHudRestyleSetup`・`OperationBarSetup`・`SlotEffectBandSetup`・`TextModeLayoutSetup` の帯の部分）は、新しい配置があれば帯・操作バーに触らず警告して戻る（再実行で配置が壊れないように）。

## 画面の配置（基準 1440×1920、Portrait Root は中身 0.88 倍）
- 戦闘の領域: Portrait Root の y 0.375〜1.0（今の操作バー＋戦闘＋上の帯）。`PortraitLayout.BattleView` をこの範囲にし、`TopBandRatio` は「HUD が重なる上端の割合」として残す（カメラの領域からは除かない）。
- FR-001 上中央 `HUD Top/Status Center`: Life Icon・Life・Enemy Icon・Remaining。半透明の下地つき。
- FR-002 左上 `HUD Top/Skill Tray`: Attack Rate・Money Rate・Stop Effect・Poison Effect。新しい `Runtime/Battle/SlotSkillTray.cs` が発動中のものだけを左詰めに並べる（出入りは 0.15 秒の拡大縮小と濃さ）。発動していない部品は濃さ0で「次に入る場所」に置く（揃いの演出がそこへ飛べるように、FR-009）。`OperationBarStatus` の薄い表示（`inactiveRateAlpha`）と一時停止中に隠す処理は、トレイの表示に置き換える。トレイの部品の位置はコードが動かすので `TextModeLayout` の Rect は外す。
- FR-003 右上 `HUD Top/Buttons`: Speed・Pause・Open・Home（一時停止中の ?・ホーム）。
- FR-004・FR-005 札 `Card Drawer`（RectMask2D、y 0.375〜0.5＋つまみ分）: 中に `Operation Bar`（今の札、位置は今のまま）と、その上の端に `Tab`（▲と所持金 Coin Icon・Coins）。新しい `Runtime/Battle/CardDrawer.cs` が `Operation Bar`＋`Tab` を縦に動かす。閉じると札は枠の下（台の上）へ隠れて、つまみだけが戦闘の領域の下端に残る。
  - 開く条件: ポインターがつまみ・札の列・その上 `hoverMargin`（仮 40 px）の範囲にある。閉じる条件: 範囲の外に `closeDelay`（仮 0.25 秒）いる。配置中（`DeployPhase` が置き場所・向きの選択中）でポインターが札の列の外なら、すぐ閉じる（FR-006）。動きは `slideSeconds`（仮 0.18 秒）、`Time.unscaledDeltaTime`（一時停止中も動く）。キー操作（1〜4 の札選択）は閉じたままでも働く。
  - テスト用に `IsOpen`・`OpenAmount`・`SetPointerForTest` を持つ。
- FR-007 カメラ: 俯角 `DefaultPitchDegrees` 55→70。縦横比は 1440:(1920×0.625)=1.2、横の画角は今と同じ（縦の画角を計算し直す）。`Fit` に上下の除外（上の HUD 約 0.09、下のつまみ約 0.06、領域の高さに対する割合）を足し、マップの上下はその内側に収める。マップは横幅で決まるので、マスの横幅は今と同じ（計算で 10×5: 122 px、12×6: 102 px）。`GameSceneSetup` のカメラの画角の初期値も同じ定数を使う。
- `UnitDetailPanel`（選んだ味方の詳細、今は操作バーのすぐ上）はそのまま。開いた札とは重ならない。

## コインの演出（FR-008）
- `CoinFountainEffect`: 噴水の金貨を 36→5 枚にし、吸い込み先を倍率の札にする。新しく「倍率の札」（下地＋¥の絵＋「×1.1 → ×1.2」＋上向きの三角、実行時に組み立て、字は `status` の数字と同じフォント）を足す:
  1. 揃った直後に画面中央へ拡大して出る（0.2 秒）。
  2. 待ち時間（`coin_delay_seconds`）の 0.55 まで中央で止まり、金貨が札に吸い込まれる。
  3. 残りで左上の `MoneyRateRect` へ縮みながら飛ぶ。着く瞬間＝倍率が上がる瞬間（Core の `CoinGained`、今のまま）。着いたら消えて、`OnGained` の弾み・光の輪は今のまま。
- 待ち時間が今の約1.5秒では短いので、`slot_rules.csv` の `coin_delay_seconds` を 1.5→2.0 に（仮、ユーザーのプレイで調整）。
- 札の部品は `Clear`（ステージ開始）と `OnDisable` で消す。テスト用に `IsRateCardShown`。

## ほかの演出の行き先（FR-009）
- `SlotAlignEffect` は `status.AttackRateRect` などを使っているので、部品の移動でそのまま左上へ向く。発動していない部品はトレイの「次に入る場所」にあるので、そこへ飛ぶ。
- 倒した敵のお札は `MoneyRect`（つまみの所持金）へ飛ぶ（今のコードのまま）。

## 影響するファイル
- Core: `Core/Layout/PortraitLayout.cs`、`Core/Battle/BattleCameraFit.cs`、`Data/slot_rules.csv`
- Runtime: 新 `SlotSkillTray.cs`・`CardDrawer.cs`、`OperationBarStatus.cs`、`CoinFountainEffect.cs`、`BattleFieldView.cs`（Fit の呼び方）
- Editor: 新 `BattleHudLayoutSetup.cs`、古い Setup の防御、`GameSceneSetup.cs`
- シーン: `Scenes/Game.unity`（Setup で変更、保存）
- テスト: `Tests/EditMode/Layout/PortraitLayoutTests.cs`・`Battle/BattleCameraFitTests.cs` の更新、PlayMode に `SlotSkillTrayTests`・`CardDrawerTests`、コインの演出のテストの更新、`HelpTests`（`Top Band` の名前の確認）の更新

## リスク
- 文字ありモードの配置（帯の名前が数字の上にある作り）が新しい場所で画面外に出る → 文字ありでは名前を数字の下に置き、画像で確認する。
- 早見表（spec 016）が戦闘画面の部品を写している所があれば、見た目がずれる（範囲外、見つけたら報告）。
- カメラの領域が操作バーの位置まで広がるので、`UnitPlacementInput.IsFieldPress` が札の上の押下を戦場と取り違えないか（UI のレイキャストで除外している、テストで確認）。
- 俯角 70°で背の高いモデル（本拠地の塔・高台）が奥のマスを隠す量が変わる → 画像で確認。

## 検証
- EditMode: レイアウト・カメラの式（全マップで角が除外の内側、マスの横幅が今以上）。
- PlayMode: トレイの出入り、札の開閉と配置中の閉じ、コインの札の流れと倍率の時刻・後始末、既存全件。
- Editor 画像: first・battle_a・elite_a・boss_a、文字あり、札を開いた所、コインの札の途中。
- ハーネス。

## 変更3（D-09〜D-12）
- FR-002 縦並び: `SlotSkillTray` の並べ方を x から y へ（上端を基準、pivot.y = 1、下へ `Height + spacing` ずつ）。Setup の部品の pivot も合わせ、再実行で同じ結果。揃いの演出の行き先（「次に入る場所」）も縦になる。
- FR-005 開いて始まる: `CardDrawer` に `startOpen`（既定 true）を足し、ステージ開始の初期化で `SetOpen(startOpen, immediate)`。札を押すテストの `OpenCards` は、開いていれば押さない形に直す。
- FR-007 カメラと奥行き: `BattleCameraFit.DefaultPitchDegrees` 70→60。マスの奥行き `CellDepth`（Core の定数、横は 1）を足し、`Fit` の hz を `rows × CellDepth / 2` にする。`CellDepth` は 10×5・12×6 とも上下の空きが 70°の今より少なくなり、角が除外の内側に入る値を EditMode テストで確かめて決める（仮 1.25）。`BattleFieldView` の `CellToLocal`・`PositionToWorld`・`TryGetCell`・マスの箱と枠・タイルのモデルの z の大きさに `CellDepth` を掛ける（本拠地の塔の部品は伸ばさない）。経路の矢印・射程の表示は `CellToLocal` を通るので追従する。
- FR-011 斜めの体: `BattleActorsView` の味方は根（`root`）を本当の向きのまま、体（Body）だけ y 軸に振る。右向き −30°・左向き +30°（手前へ）、上・下向きは右へ 30°（仮、Inspector の `bodyTurnDegrees`）。Nose は根の子のまま本当の向きを指す。
- テスト: EditMode `BattleCameraFitTests`（60°・`CellDepth` で角が内側、上下の空きが 70°・奥行き1 より少ない、マス幅が前以上）。PlayMode トレイの縦の並び、札の初期状態が開、体の振り。既存全件、ハーネス。画像は4マップ・札の開閉・スキル4つ・味方の4方向。
- リスク: 60°で高台・本拠地の塔が奥のマスを隠す量が増える → 画像で確認。マスを前後に伸ばすとタイルのモデル（石の箱など）が少し縦長に見える → 画像で確認して、気になれば別に直す。開いた札で手前の段のマスが隠れて始まる（変更2 で合意済みの見え方、クリックで閉じる）。

## 変更4（D-13・D-14）
- FR-011 倒した体: `BattleActorsView.BodyTilt()` = フィールドの横（`fieldView.transform.right`）の軸で −`bodyTiltDegrees`（30、`FormerlySerializedAs("bodyTurnDegrees")`）。体は足元を支点に `root.position + tilt × (上 × 高さ/2)`、回転 `tilt × root.rotation`。縦の軸の振りはやめる。ゲージと狙う点も `Actor.Tilt` で倒した頭に合わせる。Nose は床の高さ（0.08）で倒さない。
- FR-008 金色の光とスタンプ: `CoinFountainEffect` の中央の札をなくす。金貨は待ち時間の `burstRatio`（0.4）で戦場の上の一点に集まって弾け、そこから `sweepEndRatio`（0.75）まで光の帯が上から下へ降り、戦場に金色が明滅し、光の粒が降る。弾けた瞬間に `BattleActorsView.FlashEnemiesGold(降りる秒数)` で、画面の上にいる敵から順に1秒ずつ金色（HDR）に光る。`stampStartRatio`（0.8）から「¥×後 ▲」のスタンプが中央から縮みながら左上の倍率の表示の位置へ降り、`CoinGained` の瞬間に押されて揺れ、0.6秒残って消える。スタンプはモニターの左上の内側に収める。
- テスト: PlayMode `UnitBodyTurnTests`（横の軸で約30°・縦の軸で回らない・足元がマスの上・Nose）、`SlotCabinetEffectTests` のコイン（金色の幕・倍率が上がる前にスタンプが現れる・敵が光る・押された文字と左上・後始末と色の戻り）。
- 注意: 新しい Inspector の値はシーンに保存していない（既定値が使われる）。Editor のメモリ上のシーンには古い既定値が残ることがあるので、確かめる前に保存済みのシーンを開き直す。

## 変更5（D-15・D-16）
- FR-011 立てる: 変更4 の「カメラ側へ 30°」は逆（頭がカメラを向いた）。`BattleActorsView.UprightTilt(足元)` = `FromToRotation(上, カメラの上向きを視線に直角な面へ写した向き)`。足元を支点に奥へ倒れ、画面の端では遠近の傾きも打ち消す。味方の体と地上の敵の体・盾を `Stand` で覚え、毎フレーム（ゲージを置く所で）今のカメラに合わせて立て直す。Nose は床のまま。`bodyTiltDegrees` は消した。
- FR-012 ステージの金色: 点光源は戦場の材質に効かなかった（画像で確認）ので、画面に重ねる金色にした。`CoinFountainEffect.UpdateStageGold`（LateUpdate）が倍率から毎フレーム決める: 戦場に重ねる金色（`stageGoldStay` 0.2 まで、ゆっくり脈打つ）、揃った瞬間の強い金色（`stageGoldSpike` 0.6 → 1.4 秒で落ち着く）、`stageSweepInterval` 2.5 秒ごとに光の帯、漂う光の粒（`moteMax`）、敵のきらめき（`shimmerInterval` 2 秒、`FlashEnemiesGold` の強さ・長さ）。揃いの演出の幕と帯も同じ描き方にまとめた。倍率が 1 に戻れば（ステージ開始）消える。
- テスト: `UnitBodyTurnTests`（視線に直角・奥へ倒れる・画面で 1°未満・足元・Nose）、`StageGoldTests`（倍率 1 で無し → 上がると金色・粒・きらめき → `BeginStage` で消える）、`SlotCabinetEffectTests`（演出の後も金色が残る）。

## 変更6（2026-12-06）
- 向きの印: `BattleActorsView.CreateUnit` で Nose を体の前面の高さに置き、`Stand(actor, body, nose)` で体と一緒に立てる。
- コイン: `CoinFountainEffect` から金色の幕・帯・粒・スタンプ・周期のきらめきを削除。`UpdateFrame`（LateUpdate）が倍率から段を出し、`_frameFill` を `frameGrowSeconds` で段へ近づけ、`DrawFrame` が下・左・右の Tiled Image を置く（raycastTarget なし）。揃うと噴水の金貨の行き先を `FrameTips(段+1)` の左右へ、`OnGained` で `FlashEnemiesGold(0)`。`Clear`（NodeBegan）で `HideFrame`。
- 絵は `frameSprite`（未設定なら金貨の絵の仮）。素材が決まったら入れ替える。
