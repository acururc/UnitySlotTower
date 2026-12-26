using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnitySlotTower.Battle;
using UnitySlotTower.Slot;
using Object = UnityEngine.Object;
using R = UnitySlotTower.Editor.Setup.Red7BreathEffectSetup;

namespace UnitySlotTower.Editor.Setup
{
    /// <summary>
    /// spec 024: 開いている Game シーンに青7の疾風の演出（<see cref="Blue7GaleEffect"/>）とパーティクルを作る。
    /// 作り方はバーの Setup（<see cref="BarPowerEffectSetup"/>）と同じ。絵は Kenney を流用。攻撃速度アップの目印（spec 040）の材質もここで作る。
    /// パーティクルの値はここが初期値で、作った後は Inspector で調整してよい（もう一度実行すると初期値に戻る）。何度実行しても同じ結果になる。
    /// </summary>
    internal static class Blue7GaleEffectSetup
    {
        private const string RootName = "Blue7 Gale Effect";
        private const string ShaderName = "UnitySlotTower/VFX Particle";

        private static readonly Color Pale = new Color(0.8f, 0.97f, 1f);
        private static readonly Color Deep = new Color(0.15f, 0.45f, 1f);

        [MenuItem("Tools/UnitySlotTower/Setup/Build Blue7 Gale Effect (spec 024)")]
        private static void Build()
        {
            var cabinet = Object.FindAnyObjectByType<SlotCabinet>(FindObjectsInactive.Include);
            var battle = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
            var fieldView = Object.FindAnyObjectByType<BattleFieldView>(FindObjectsInactive.Include);
            if (cabinet == null || battle == null || fieldView == null)
            {
                Debug.LogError("[SlotTower Setup] Game シーンの筐体・戦闘・フィールドが見つからない。");
                return;
            }

            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[SlotTower Setup] シェーダー {ShaderName} が見つからない。");
                return;
            }

            var glow = R.Material(shader, "Blue7 Gale Glow", "circle_05", additive: true);
            var streak = R.Material(shader, "Blue7 Gale Streak", "spark_04", additive: true);
            var wisp = R.Material(shader, "Blue7 Gale Wisp", "smoke_04", additive: true);
            var ghostShader = Shader.Find("UnitySlotTower/Speed Ghost");
            var actors = Object.FindAnyObjectByType<BattleActorsView>(FindObjectsInactive.Include);
            if (ghostShader == null || actors == null)
            {
                Debug.LogError("[SlotTower Setup] 残像のシェーダーか味方の表示が見つからない。");
                return;
            }

            var rim = GhostMaterial(ghostShader, "Blue7 Speed Rim", new Color(0.55f, 1.05f, 1.6f, 1f), UnityEngine.Rendering.CullMode.Front, 3001);
            var ghost = GhostMaterial(ghostShader, "Blue7 Speed Ghost", new Color(0.12f, 0.55f, 1.2f, 0.5f), UnityEngine.Rendering.CullMode.Back, 3000);
            // 体の形。色は塗らず、縁と残像を描かない所の印だけ付ける。
            var mask = GhostMaterial(ghostShader, "Blue7 Speed Mask", Color.clear, UnityEngine.Rendering.CullMode.Back, 2900);
            mask.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.Always);
            mask.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Replace);
            mask.SetFloat("_ColorMask", 0f);
            mask.SetFloat("_DepthOffset", -1f);

            var scene = fieldView.gameObject.scene;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == RootName)
                {
                    Object.DestroyImmediate(go);
                }
            }

            var root = new GameObject(RootName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var layer = fieldView.gameObject.layer;
            root.layer = layer;
            var effect = root.AddComponent<Blue7GaleEffect>();

            // 盤面を横切る風の筋: 細く長く、飛ぶ向きに伸ばす。
            var gustStreaks = R.Create(root.transform, "Gust Streaks", streak, layer, 600, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
                main.startColor = new Color(0.7f, 0.92f, 1f, 1f);
                R.Fade(ps, Pale, Deep, 0.1f);
                Stretch(ps, 0.12f, 5f);
            });

            // 太い風の帯: ぼかした煙を飛ぶ向きに長く伸ばす。
            var gustWisps = R.Create(root.transform, "Gust Wisps", wisp, layer, 300, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
                main.startColor = new Color(0.5f, 0.85f, 1f, 0.55f);
                R.Fade(ps, Pale, Deep, 0.15f);
                Stretch(ps, 0.1f, 2.5f);
            });

            // 溜めの粒: 味方の足元へ渦を巻いて集まる。
            var gatherMotes = R.Create(root.transform, "Gather Motes", glow, layer, 800, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = 0.4f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                main.startColor = new Color(0.6f, 0.9f, 1f, 1f);
                R.Fade(ps, Color.white, Deep, 0.2f);
                R.Grow(ps, 1f, 0.4f);
            });

            // 竜巻の筋: 渦を巻いて昇る。
            var whirlStreaks = R.Create(root.transform, "Whirl Streaks", streak, layer, 1500, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
                main.startColor = new Color(0.75f, 0.95f, 1f, 1f);
                main.gravityModifier = -0.2f;
                R.Fade(ps, Pale, Deep, 0.02f);
                Stretch(ps, 0.08f, 2f);
            });

            // 竜巻の柱: 縦長の煙の絵を回しながら立てる。大きさは実行時に入れる（縦長）。
            var whirlPillar = R.Create(root.transform, "Whirl Pillar", wisp, layer, 64, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = 0.75f;
                main.startSize3D = true;
                main.startSizeX = 2f;
                main.startSizeY = 6f;
                main.startSizeZ = 1f;
                var color = ps.colorOverLifetime;
                color.enabled = true;
                color.color = R.Gradient(
                    new[] { (Color.white, 0f), (new Color(0.5f, 0.85f, 1f), 0.3f), (Deep, 1f) },
                    new[] { (0f, 0f), (1f, 0.08f), (0.9f, 0.5f), (0f, 1f) });
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.separateAxes = true;
                size.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1.1f), new Keyframe(1f, 1.4f)));
                size.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1.15f)));
                size.z = 1f;
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            });

            // 竜巻の輪: 足元から地面に広がる。
            var whirlRing = R.Create(root.transform, "Whirl Ring", glow, layer, 64, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = 0.45f;
                main.startSize = 5.5f;
                main.startColor = new Color(0.6f, 0.9f, 1f, 1f);
                R.Fade(ps, Color.white, Deep, 0.02f);
                R.Grow(ps, 0.2f, 1.4f);
                Flat(ps);
            });

            // 攻撃速度アップの間、味方の後ろへ流れる筋。
            var speedStreaks = R.Create(root.transform, "Speed Streaks", streak, layer, 600, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
                main.startColor = new Color(0.7f, 0.92f, 1f, 0.9f);
                R.Fade(ps, Pale, Deep, 0.1f);
                Stretch(ps, 0.08f, 2f);
            });

            // 攻撃の残像の筋: 敵の向きへ速く伸びる。
            var afterimages = R.Create(root.transform, "Afterimages", streak, layer, 600, false, ps =>
            {
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
                main.startColor = new Color(0.75f, 0.95f, 1f, 1f);
                R.Fade(ps, Pale, Deep, 0.01f);
                Stretch(ps, 0.07f, 2f);
            });

            var serialized = new SerializedObject(effect);
            serialized.FindProperty("cabinet").objectReferenceValue = cabinet;
            serialized.FindProperty("battle").objectReferenceValue = battle;
            serialized.FindProperty("fieldView").objectReferenceValue = fieldView;
            serialized.FindProperty("gustStreaks").objectReferenceValue = gustStreaks;
            serialized.FindProperty("gustWisps").objectReferenceValue = gustWisps;
            serialized.FindProperty("gatherMotes").objectReferenceValue = gatherMotes;
            serialized.FindProperty("whirlStreaks").objectReferenceValue = whirlStreaks;
            serialized.FindProperty("whirlPillar").objectReferenceValue = whirlPillar;
            serialized.FindProperty("whirlRing").objectReferenceValue = whirlRing;
            serialized.FindProperty("speedStreaks").objectReferenceValue = speedStreaks;
            serialized.FindProperty("actors").objectReferenceValue = actors;
            serialized.FindProperty("rimMaterial").objectReferenceValue = rim;
            serialized.FindProperty("ghostMaterial").objectReferenceValue = ghost;
            serialized.FindProperty("maskMaterial").objectReferenceValue = mask;
            serialized.FindProperty("afterimages").objectReferenceValue = afterimages;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SlotTower Setup] 青7の疾風の演出を作った（spec 024、レイヤー {LayerMask.LayerToName(layer)}）。");
        }

        private static Material GhostMaterial(Shader shader, string name, Color color, UnityEngine.Rendering.CullMode cull, int queue)
        {
            var path = $"Assets/UnitySlotTower/Art/VFX/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_Color", color);
            material.SetFloat("_Cull", (float)cull);
            material.SetFloat("_ZWrite", 0f);
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            return material;
        }

        // 地面に平らに置く（上から見た模様）。粒より下（奥）に描く。
        private static void Flat(ParticleSystem ps)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sortingFudge = 5f;
        }

        // 飛ぶ向きに伸ばす（風の筋）。
        private static void Stretch(ParticleSystem ps, float velocityScale, float lengthScale)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = lengthScale;
        }
    }
}
