# plan 036

要求は [`spec.md`](spec.md)。

- 動き: `Runtime/Flow/CreditsScreen.cs`。「i」で開き、×と UI の Cancel（Esc）で閉じる。開いている間「i」は隠す（板の端から半分のぞくため）。選択の見た目（白い縁）もここで切り替える。`TitleScreen` は選択が外れたとき、クレジットが開いていれば × を、閉じていれば ▶ を選び直す。
- 後ろを押せなくする: 板の親の暗幕がクリックを受ける。× のナビゲーションは None なのでキーボードでも後ろへ移れない。▶ と「i」は明示のナビゲーション（右・下 ⇔ 左・上）。
- 作り方: `Editor/Setup/CreditsSetup.cs`、メニュー `Setup/Credits Screen (spec 036)`。Title シーンを開いて `Title Screen (spec 029)` のあとに実行する。何度でも作り直せる。部品は `GuiKit`。
- 字: Barlow から英数字と記号だけの静的フォント `Art/Fonts/Credits SDF.asset` を作る。数字専用フォントは変えない（`TextAuditTests` が字の一覧を固定している）。
- 「i」の印は自作の絵 `Art/Ui/Screens/Info.png`。字にしないので、文字の検査の例外は板だけで済む。
- 文字の検査: `TextAudit` の例外に「Title シーンの `Credits Panel` の下」を足す。
- ライセンス本文: `Editor/Build/LicenseFilesBuildStep.cs` がビルドの後に元のファイルを `Licenses/` へ写す（本文を二重に持たない）。LiberationSans は使っていないが TMP の Resources からビルドに入るので、その本文も写す。元のファイルがなければビルドを失敗にする。
- リスク: 半透明の色がリニア色空間で見本とずれる（`NeonFrame.DarkAlpha` で補正、画像で確認）。Title の Setup の再実行で配置が崩れないこと。
