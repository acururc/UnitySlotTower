# 計画（spec 037）

- 表: `unit_upgrades.csv` に `attack_speed_mult`（1〜10）と `block_add`（0〜9）を足す。表にない列は 1 と 0 とみなす（テスト用の小さい表のため）。本物の表は検証器が列の欠けを見つける。
- Core: `UnitUpgradeLevel.AttackSpeedMult`・`BlockAdd`・`BlockOf`・`GainsOver`（次の段で伸びるもの）。`BattleUnit.Block` は強化込みの値。攻撃の間隔は青7の倍率と掛け合わせる（`Battlefield.Act`）。
- 表示: `UnitUpgradeIcon` と `GuiBattleSetup.BuildUpgrade`。形は見本 `Artifacts/design/037-unit-roles/mock.png`（git 管理外）の B。板は `UnitUpgradePreview`（札の枠は RectMask2D の中なので、その外の `Upgrade Preview` に置く）。真ん中の2枚は、所持金に重ならないようつまみの上に出す。
- リスク: 剣士の Lv5（攻撃6・速さ2倍）が強すぎる、弓の HP を減らしたぶん全体が難しくなる。数字は CSV だけで戻せる。
