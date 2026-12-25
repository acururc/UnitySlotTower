using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Battle;
using UnitySlotTower.Core.Audio;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 014: 音の取り込み設定、SoundCatalog の割り当て（下の表が正本）、Title と Game への配置。
    /// 何度実行しても同じ結果になる（前に置いたものは消して作り直す）。
    /// </summary>
    internal static class SoundSetup
    {
        private const string AudioFolder = "Assets/UnitySlotTower/Audio";
        private const string SeFolder = AudioFolder + "/Se";
        private const string BgmFolder = AudioFolder + "/Bgm";
        public const string CatalogPath = AudioFolder + "/SoundCatalog.asset";
        private const string TitleScenePath = "Assets/UnitySlotTower/Scenes/Title.unity";

        private const string AudioObject = "Game Audio";
        private const string ButtonSoundsObject = "UI Button Sounds";
        private const string BattleSoundObject = "Battle Sound";
        private const string VolumeObject = "Sound Volume";

        // 出来事 → ファイル（Se フォルダ）・音量・同時数の上限。gen_ は spec 033 で生成した音（scripts/audio/gen_sounds.json）。
        private static readonly (SoundId id, string[] files, float volume, int maxVoices)[] Sounds =
        {
            (SoundId.Bet, new[] { "gen_bet" }, 0.8f, 2),
            (SoundId.Lever, new[] { "gen_lever" }, 1f, 1),
            (SoundId.ReelSpin, new[] { "gen_reel_spin" }, 1f, 1),
            (SoundId.ReelStop, new[] { "gen_reel_stop" }, 0.75f, 3),
            (SoundId.LineHit, new[] { "gen_line_hit" }, 0.9f, 3),
            (SoundId.LineFanfare, new[] { "gen_line_fanfare" }, 0.5f, 3),
            (SoundId.Miss, new[] { "gen_miss" }, 0.6f, 1),
            (SoundId.Red7, new[] { "gen_red7" }, 1f, 2),
            (SoundId.White7, new[] { "gen_white7" }, 0.9f, 2),
            (SoundId.Blue7, new[] { "gen_blue7" }, 1f, 2), // spec 024: 攻撃速度アップ（竜巻の瞬間）
            (SoundId.Green7, new[] { "gen_green7" }, 0.8f, 2),
            (SoundId.Yellow7, new[] { "gen_yellow7" }, 0.5f, 2),
            (SoundId.Bar, new[] { "gen_bar" }, 0.6f, 2),
            (SoundId.CoinSymbol, new[] { "gen_coin_symbol" }, 0.6f, 2),
            (SoundId.Place, new[] { "gen_place" }, 1f, 2),
            (SoundId.SwordAttack, new[] { "gen_sword_1", "gen_sword_2" }, 0.4f, 3),
            (SoundId.BowAttack, new[] { "gen_bow_1", "gen_bow_2" }, 0.35f, 3),
            (SoundId.Hit, new[] { "gen_hit_1", "gen_hit_2", "gen_hit_3" }, 0.45f, 4),
            (SoundId.EnemyDefeat, new[] { "gen_enemy_defeat_1", "gen_enemy_defeat_2", "gen_enemy_defeat_3" }, 0.75f, 3),
            (SoundId.BossDefeat, new[] { "gen_boss_defeat" }, 1f, 1),
            (SoundId.BaseHit, new[] { "gen_base_hit" }, 0.7f, 2),
            (SoundId.WaveStart, new[] { "gen_wave_start" }, 0.3f, 1),
            (SoundId.BossAppear, new[] { "gen_boss_appear" }, 0.7f, 1),
            (SoundId.Victory, new[] { "gen_victory" }, 0.9f, 1),
            (SoundId.Defeat, new[] { "gen_defeat" }, 0.7f, 1),
            (SoundId.Button, new[] { "gen_button" }, 0.35f, 2),
            (SoundId.Reject, new[] { "gen_reject" }, 0.45f, 1),
            (SoundId.CoinGet, new[] { "gen_coin_get_1", "gen_coin_get_2", "gen_coin_get_3" }, 0.2f, 3),
            (SoundId.Upgrade, new[] { "gen_upgrade" }, 0.6f, 2),
        };

        // spec 035: 曲 → ファイル（gen_<名前>_<セット>.ogg、scripts/audio/gen_bgm.json）。大きさはファイルの側でそろえてある。
        private static readonly (BgmTrack track, string file)[] Bgms =
        {
            (BgmTrack.Title, "gen_title"),
            (BgmTrack.Battle, "gen_battle_early"),
            (BgmTrack.BattleLate, "gen_battle_late"),
            (BgmTrack.Boss, "gen_mid_boss"),
            (BgmTrack.FinalBoss, "gen_final_boss"),
        };

        // a: カジノ（ピアノ）、b: カジノ（ブラス）、c: 荒廃、d: 機械、e: チップチューン。
        private static readonly string[] BgmSets = { "a", "b", "c", "d", "e" };
        private const float BgmVolume = 1f;

        // e のタイトルは前からの曲（spec 035 D-05）。元の音が大きいので、ほかの曲と同じ大きさになるよう下げる。
        private const string ChiptuneTitle = "junkala_stage_select";
        private const float ChiptuneTitleVolume = 0.47f;

        [MenuItem("Tools/UnitySlotTower/Setup/Sound (spec 014)")]
        private static void Build()
        {
            ConfigureImporters();
            var catalog = BuildCatalog();
            if (catalog == null)
            {
                return;
            }

            if (!SetupTitle(catalog) || !SetupGame(catalog))
            {
                return;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[SlotTower Setup] 音: 効果音 {catalog.Sounds.Count} 件・BGM {catalog.Bgms.Count} 件を割り当て、Title と Game に配置した。");
        }

        /// <summary>spec 033 FR-006: 音の差し替えだけのとき。シーンは作り直さない。</summary>
        [MenuItem("Tools/UnitySlotTower/Setup/Sound Catalog Only (spec 033)")]
        private static void BuildCatalogOnly()
        {
            ConfigureImporters();
            var catalog = BuildCatalog();
            if (catalog != null)
            {
                Debug.Log($"[SlotTower Setup] 音の一覧だけ更新: 効果音 {catalog.Sounds.Count} 件・BGM {catalog.Bgms.Count} 件。");
            }
        }

        private static void ConfigureImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SeFolder, BgmFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
                {
                    continue;
                }

                var bgm = path.StartsWith(BgmFolder + "/");
                var settings = importer.defaultSampleSettings;
                settings.loadType = bgm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                // リール回転（spec 033）は、ループの継ぎ目を崩さないよう PCM のまま。
                settings.compressionFormat = path.EndsWith("/gen_reel_spin.wav") ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                settings.quality = bgm ? 0.6f : 0.8f;
                settings.preloadAudioData = !bgm;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = !bgm;
                importer.loadInBackground = bgm;
                importer.SaveAndReimport();
            }
        }

        private static SoundCatalog BuildCatalog()
        {
            var missing = new List<string>();
            var sounds = new List<SoundCatalog.SoundEntry>();
            foreach (var (id, files, volume, maxVoices) in Sounds)
            {
                var clips = new List<AudioClip>();
                foreach (var file in files)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SeFolder}/{file}.ogg")
                        ?? AssetDatabase.LoadAssetAtPath<AudioClip>($"{SeFolder}/{file}.wav");
                    if (clip == null) missing.Add(file);
                    else clips.Add(clip);
                }

                sounds.Add(new SoundCatalog.SoundEntry { id = id, clips = clips.ToArray(), volume = volume, maxVoices = maxVoices });
            }

            var bgms = new List<SoundCatalog.BgmEntry>();
            for (var set = 0; set < BgmSets.Length; set++)
            {
                foreach (var (track, file) in Bgms)
                {
                    var kept = track == BgmTrack.Title && BgmSets[set] == "e";
                    var name = kept ? ChiptuneTitle : $"{file}_{BgmSets[set]}";
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{BgmFolder}/{name}.ogg");
                    if (clip == null) missing.Add(name);
                    bgms.Add(new SoundCatalog.BgmEntry { track = track, set = set, clip = clip, volume = kept ? ChiptuneTitleVolume : BgmVolume });
                }
            }

            if (missing.Count > 0)
            {
                Debug.LogError($"[SlotTower Setup] 音のファイルが見つからない: {string.Join(", ", missing)}");
                return null;
            }

            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<SoundCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.SetEntries(sounds, bgms);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static bool SetupTitle(SoundCatalog catalog)
        {
            var scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
            var screen = Object.FindAnyObjectByType<TitleScreen>();
            if (screen == null || screen.StartButton == null)
            {
                Debug.LogError("[SlotTower Setup] Title シーンに TitleScreen がない。");
                return false;
            }

            PlaceAudio(catalog);
            var parent = screen.StartButton.transform.parent;
            RemoveChild(parent, VolumeObject);
            BuildVolumePanel(parent, new Vector2(0.15f, 0.08f), new Vector2(0.85f, 0.22f), null, null, null);
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }

        private static bool SetupGame(SoundCatalog catalog)
        {
            var scene = EditorSceneManager.OpenScene(GameSceneSetup.ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("Portrait Root")?.transform as RectTransform;
            var battle = Object.FindAnyObjectByType<BattleController>();
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>();
            var actors = Object.FindAnyObjectByType<BattleActorsView>();
            var help = root != null ? root.GetComponentInChildren<HelpScreen>(true) : null;
            var quit = help != null ? help.GetComponent<QuitToTitle>() : null;
            if (root == null || battle == null || cabinet == null || actors == null || help == null || quit == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンに Portrait Root・BattleController・SlotCabinet・BattleActorsView・早見表・一時停止メニューが揃っていない。");
                return false;
            }

            PlaceAudio(catalog);
            DestroyRoot(BattleSoundObject);
            new GameObject(BattleSoundObject).AddComponent<BattleSound>().Bind(battle, cabinet, actors);

            RemoveChild(root, VolumeObject);
            var volume = BuildVolumePanel(root, new Vector2(0.15f, 0.66f), new Vector2(0.85f, 0.80f), battle, help, quit);
            // 確認の板・早見表より下に置く（それらが開いている間は消える）。
            volume.transform.SetSiblingIndex(help.transform.GetSiblingIndex());
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }

        private static void PlaceAudio(SoundCatalog catalog)
        {
            DestroyRoot(AudioObject);
            DestroyRoot(ButtonSoundsObject);
            new GameObject(AudioObject).AddComponent<GameAudio>().SetCatalog(catalog);
            new GameObject(ButtonSoundsObject).AddComponent<UiButtonSounds>();
        }

        // 板の上に、音符＋スライダー（BGM）とスピーカー＋スライダー（効果音）の2行。文字は使わない（D2）。
        private static SoundVolumePanel BuildVolumePanel(Transform parent, Vector2 min, Vector2 max,
            BattleController battle, HelpScreen help, QuitToTitle quit)
        {
            var holder = Rect(parent, VolumeObject, min, max);
            var board = Rect(holder, "Panel", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            board.color = UiStyle.ScreenFill;
            board.raycastTarget = true;
            UiSkin.Apply(board, UiStyle.ScreenFill, UiStyle.PanelBorder);

            var bgmRow = Rect(board.transform, "Bgm Row", new Vector2(0.05f, 0.54f), new Vector2(0.95f, 0.94f));
            NoteIcon(Rect(bgmRow, "Note Icon", new Vector2(0f, 0.1f), new Vector2(0.14f, 0.9f)));
            var bgm = CreateSlider(bgmRow);

            var seRow = Rect(board.transform, "Se Row", new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.46f));
            SpeakerIcon(Rect(seRow, "Speaker Icon", new Vector2(0f, 0.1f), new Vector2(0.14f, 0.9f)));
            var se = CreateSlider(seRow);

            var panel = holder.gameObject.AddComponent<SoundVolumePanel>();
            var fields = new SerializedObject(panel);
            fields.FindProperty("panel").objectReferenceValue = board.gameObject;
            fields.FindProperty("bgmSlider").objectReferenceValue = bgm;
            fields.FindProperty("seSlider").objectReferenceValue = se;
            fields.FindProperty("battle").objectReferenceValue = battle;
            fields.FindProperty("help").objectReferenceValue = help;
            fields.FindProperty("quit").objectReferenceValue = quit;
            fields.ApplyModifiedPropertiesWithoutUndo();
            if (battle != null) board.gameObject.SetActive(false);
            return panel;
        }

        private static Slider CreateSlider(RectTransform row)
        {
            var area = Rect(row, "Slider", new Vector2(0.2f, 0.25f), new Vector2(1f, 0.75f));
            var background = area.gameObject.AddComponent<Image>();
            background.color = UiStyle.SectionFill;
            background.raycastTarget = true;

            var fillArea = Rect(area, "Fill Area", Vector2.zero, Vector2.one);
            var fill = Rect(fillArea, "Fill", Vector2.zero, new Vector2(0f, 1f)).gameObject.AddComponent<Image>();
            fill.color = UiStyle.Ready;
            fill.raycastTarget = false;

            var handleArea = Rect(area, "Handle Area", Vector2.zero, Vector2.one);
            var handle = Rect(handleArea, "Handle", Vector2.zero, new Vector2(0f, 1f));
            handle.offsetMin = new Vector2(-24f, -16f);
            handle.offsetMax = new Vector2(24f, 16f);
            var knob = handle.gameObject.AddComponent<Image>();
            knob.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            knob.color = Color.white;

            var slider = area.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        private static void NoteIcon(RectTransform icon)
        {
            var head = IconPart(icon, "Head", new Vector2(0.15f, 0f), new Vector2(0.6f, 0.4f));
            head.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            IconPart(icon, "Stem", new Vector2(0.5f, 0.2f), new Vector2(0.6f, 1f));
            IconPart(icon, "Flag", new Vector2(0.5f, 0.75f), new Vector2(0.85f, 1f));
        }

        private static void SpeakerIcon(RectTransform icon)
        {
            IconPart(icon, "Box", new Vector2(0.1f, 0.35f), new Vector2(0.35f, 0.65f));
            var cone = Rect(icon, "Cone", new Vector2(0.3f, 0.1f), new Vector2(0.7f, 0.9f)).gameObject.AddComponent<TriangleGraphic>();
            cone.Pointing = TriangleGraphic.Direction.Left;
            cone.raycastTarget = false;
            IconPart(icon, "Wave", new Vector2(0.78f, 0.3f), new Vector2(0.86f, 0.7f));
        }

        private static Image IconPart(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var image = Rect(parent, name, min, max).gameObject.AddComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void RemoveChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }

        private static void DestroyRoot(string name)
        {
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == name) Object.DestroyImmediate(go);
            }
        }
    }
}
