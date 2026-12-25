using System;
using UnityEngine;
using UnityEngine.UI;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Run;
using UnitySlotTower.Flow;
using UnitySlotTower.Slot;
using UnitySlotTower.Ui;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// ボスの登場の演出（spec 034）。警告（暗い盤面・赤い縁と筐体・出口の光）→ 予告（盤面の奥の帯と印・赤い進路）→
    /// 登場（足元の衝撃の輪。体の大きさは <see cref="BattleActorsView"/>）。
    /// 進み具合は <see cref="BattleController.BossEntranceTime"/> に合わせるので一時停止中は止まる。クリックはどれも通す。
    /// </summary>
    public sealed class BossEntranceView : MonoBehaviour
    {
        private const float ShadeAlpha = 0.4f;
        private const float EdgeAlpha = 0.6f;
        private const float PulseSeconds = 0.25f;
        private const float BandOpenSeconds = 0.08f;
        private const float BandCloseSeconds = 0.12f;
        // 印は大きい所から叩きつける（帯が開いてからの秒）。
        private const float SlamStart = 0.05f;
        private const float SlamEnd = 0.17f;
        private const float RouteSeconds = 0.6f;
        private const float BandTop = 0.92f;
        private const float BandMinHeight = 0.14f;
        private const float RingHeight = 0.12f;
        private const int RingSegments = 64;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color Red = new Color(1f, 0.16f, 0.1f);
        private static readonly Color CabinetRed = new Color(1f, 0.12f, 0.08f);
        private static readonly Color BandColor = new Color(0.1f, 0.008f, 0.014f, 0.96f);

        private BattleController _battle;
        private BattleFieldView _field;
        private Camera _camera;
        private SlotCabinetLights _lights;
        private RectTransform _overlay;
        private Action _fitOverlay;

        private Image _shade;
        private Image _exitGlow;
        private RectTransform _band;
        private Image _mark;
        private Texture2D _glowTexture;
        private Sprite _glowSprite;
        private readonly Ring[] _rings = new Ring[2];
        private MaterialPropertyBlock _block;

        private BattleEnemy _boss;
        private bool _slammed;
        private bool _landed;

        private sealed class Ring
        {
            public GameObject Root;
            public Mesh Mesh;
            public readonly Vector3[] Vertices = new Vector3[RingSegments * 2];
        }

        /// <summary>いま登場の演出を見せているか。</summary>
        public bool IsShowing => _boss != null;

        public bool IsBandVisible => _band.gameObject.activeSelf;

        /// <summary>演出を見せた回数（テスト用）。</summary>
        public int PlayCount { get; private set; }

        /// <summary><see cref="BattleIntroView"/> が、開始の帯と同じ重ね場所・絵・光を渡して作る。</summary>
        internal void Build(BattleController battle, BattleFieldView field, Camera battleCamera, SlotCabinetLights lights,
            RectTransform overlay, Action fitOverlay, Sprite mark, Sprite bandSprite)
        {
            _battle = battle;
            _field = field;
            _camera = battleCamera;
            _lights = lights;
            _overlay = overlay;
            _fitOverlay = fitOverlay;
            _block = new MaterialPropertyBlock();

            _shade = Picture("Boss Shade", overlay, Vector2.zero, Vector2.one, UiStyle.ScreenFill, null);
            _exitGlow = Picture("Boss Exit Glow", overlay, Vector2.zero, Vector2.zero, Red, BuildGlow());
            _band = RouteNodeIcons.CreateRect("Boss Band", overlay, new Vector2(0f, 0.7f), new Vector2(1f, BandTop));
            Picture("Fill", _band, Vector2.zero, Vector2.one, BandColor, bandSprite);
            Picture("Line Top", _band, new Vector2(0f, 0.975f), Vector2.one, UiStyle.Danger, bandSprite);
            Picture("Line Bottom", _band, Vector2.zero, new Vector2(1f, 0.025f), UiStyle.Danger, bandSprite);
            _mark = Picture("Mark", _band, new Vector2(0.3f, -0.04f), new Vector2(0.7f, 1.1f), Color.white, mark);
            _mark.preserveAspect = true;
            for (var i = 0; i < _rings.Length; i++) _rings[i] = BuildRing(i);
            HideAll();
        }

        private static Image Picture(string name, RectTransform parent, Vector2 min, Vector2 max, Color color, Sprite sprite)
        {
            var image = RouteNodeIcons.CreateImage(name, parent, min, max, color, sprite);
            image.raycastTarget = false;
            return image;
        }

        private void LateUpdate()
        {
            if (_battle == null) return;
            var boss = _battle.EnteringBoss;
            if (boss != _boss)
            {
                if (_boss != null) End();
                if (boss != null) Begin(boss);
            }

            if (_boss != null) Show(_battle.BossEntranceTime);
        }

        private void Begin(BattleEnemy boss)
        {
            _boss = boss;
            _slammed = _landed = false;
            PlayCount++;
            _fitOverlay();
            _shade.gameObject.SetActive(true);
            _exitGlow.gameObject.SetActive(true);

            // 帯の下の辺は盤面の一番奥の列より上。道には重ねない（FR-003）。
            var back = _field.CellToWorld(new GridPoint(0, 0)) + (_field.CellToWorld(new GridPoint(0, 0)) - _field.CellToWorld(new GridPoint(0, 1))) * 0.5f;
            var bottom = Mathf.Min(_camera.WorldToViewportPoint(back).y + 0.01f, BandTop - BandMinHeight);
            _band.anchorMin = new Vector2(0f, bottom);

            var exit = _camera.WorldToViewportPoint(ExitPosition);
            var width = Mathf.Abs(_camera.WorldToViewportPoint(ExitPosition + Vector3.right).x - exit.x) * _overlay.rect.width;
            var glow = _exitGlow.rectTransform;
            glow.anchorMin = glow.anchorMax = new Vector2(exit.x, exit.y);
            glow.sizeDelta = Vector2.one * (width * 2.6f);
        }

        private Vector3 ExitPosition => _field.CellToWorld(_boss.Path.Cells[0]);

        private bool IsFinal => _battle.NodeKind == RouteNodeKinds.Boss;

        private void Show(float time)
        {
            const float warning = BattlePresentationTiming.BossWarning;
            const float notice = BattlePresentationTiming.BossNotice;
            const float total = BattlePresentationTiming.BossEntrance;
            var arrive = Mathf.InverseLerp(notice, total, time);

            var pulse = 0.5f - 0.5f * Mathf.Cos(time / PulseSeconds * 2f * Mathf.PI);
            var red = time < warning ? 0.35f + 0.65f * pulse : 1f - arrive;
            _battle.EdgeFlash.SetWarning(EdgeAlpha * (time < warning ? red : 0.35f * red));
            if (_lights != null) _lights.SetMood(CabinetRed, 0.4f + 0.6f * red, 0.8f);

            Fade(_shade, ShadeAlpha * Mathf.Clamp01(time / 0.15f) * (1f - Mathf.Clamp01(arrive * 3f)));
            Fade(_exitGlow, (0.55f + 0.45f * pulse) * Mathf.Clamp01(time / 0.1f) * (1f - arrive));

            ShowBand(time - warning, notice - time);
            // 警告の間は 0（出現で出る白い矢印も隠す）。
            _field.LightBossPath(_boss.Path.Id, Mathf.Clamp01((time - warning) / RouteSeconds));
            ShowRings(arrive);
            if (time >= notice && !_landed)
            {
                _landed = true;
                Shake(IsFinal ? 0.45f : 0.3f, IsFinal ? 0.22f : 0.13f);
            }
        }

        private void ShowBand(float since, float left)
        {
            var visible = since >= 0f && left > 0f;
            if (_band.gameObject.activeSelf != visible) _band.gameObject.SetActive(visible);
            if (!visible) return;
            var open = Mathf.Min(Mathf.Clamp01(since / BandOpenSeconds), Mathf.Clamp01(left / BandCloseSeconds));
            _band.localScale = new Vector3(1f, 1f - (1f - open) * (1f - open), 1f);
            var fall = Mathf.InverseLerp(SlamStart, SlamEnd, since);
            _mark.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, fall * fall);
            Fade(_mark, Mathf.Clamp01(fall * 3f));
            if (fall < 1f || _slammed) return;
            _slammed = true;
            Shake(0.25f, IsFinal ? 0.16f : 0.1f);
        }

        // 揺れは戦闘の時間で進むので、倍速や配置中のスローでも同じ長さに見えるように直す。
        private void Shake(float seconds, float amplitude) =>
            BattleCameraShake.Of(_camera).Shake(seconds * Time.timeScale, amplitude);

        private void ShowRings(float arrive)
        {
            for (var i = 0; i < _rings.Length; i++)
            {
                var ring = _rings[i];
                var t = Mathf.Clamp01((arrive - i * 0.25f) / (1f - i * 0.25f));
                var visible = t > 0f && t < 1f;
                if (ring.Root.activeSelf != visible) ring.Root.SetActive(visible);
                if (!visible) continue;
                var ease = 1f - (1f - t) * (1f - t);
                var radius = (IsFinal ? 3.2f : 2.2f) * ease;
                // 不透明の材質なので、薄くする代わりに細くして消す。
                var width = (IsFinal ? 0.34f : 0.24f) * (1f - t);
                for (var s = 0; s < RingSegments; s++)
                {
                    var angle = s * 2f * Mathf.PI / RingSegments;
                    var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    ring.Vertices[s * 2] = direction * Mathf.Max(0f, radius - width);
                    ring.Vertices[s * 2 + 1] = direction * radius;
                }

                ring.Mesh.vertices = ring.Vertices;
                ring.Mesh.RecalculateBounds();
                ring.Root.transform.position = ExitPosition + Vector3.up * RingHeight;
            }
        }

        private void End()
        {
            _field.EndBossPath(_boss.Path.Id);
            _boss = null;
            HideAll();
            if (_battle.EdgeFlash != null) _battle.EdgeFlash.SetWarning(0f);
            if (_lights != null) _lights.ClearMood();
        }

        private void HideAll()
        {
            _shade.gameObject.SetActive(false);
            _exitGlow.gameObject.SetActive(false);
            _band.gameObject.SetActive(false);
            foreach (var ring in _rings) ring.Root.SetActive(false);
        }

        private static void Fade(Graphic graphic, float alpha)
        {
            var color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        private Ring BuildRing(int index)
        {
            var ring = new Ring { Root = new GameObject($"Boss Shock Ring {index}"), Mesh = new Mesh { name = "Boss Shock Ring" } };
            ring.Root.transform.SetParent(_field.transform, false);
            var triangles = new int[RingSegments * 6];
            for (var s = 0; s < RingSegments; s++)
            {
                int inner = s * 2, outer = inner + 1, nextInner = (inner + 2) % (RingSegments * 2), nextOuter = nextInner + 1;
                var at = s * 6;
                triangles[at] = inner; triangles[at + 1] = nextInner; triangles[at + 2] = outer;
                triangles[at + 3] = outer; triangles[at + 4] = nextInner; triangles[at + 5] = nextOuter;
            }

            var normals = new Vector3[RingSegments * 2];
            for (var i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            ring.Mesh.MarkDynamic();
            ring.Mesh.vertices = ring.Vertices;
            ring.Mesh.normals = normals;
            ring.Mesh.triangles = triangles;
            ring.Root.AddComponent<MeshFilter>().sharedMesh = ring.Mesh;
            var view = ring.Root.AddComponent<MeshRenderer>();
            view.sharedMaterial = _field.PrimitiveMaterial;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _block.SetColor(BaseColor, Red);
            view.SetPropertyBlock(_block);
            return ring;
        }

        // 出口の光のにじみ（実行時に1枚だけ作る）。
        private Sprite BuildGlow()
        {
            const int size = 64;
            _glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Boss Exit Glow" };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude;
                    var t = 1f - Mathf.Clamp01(distance);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * t * t));
                }
            }

            _glowTexture.SetPixels32(pixels);
            _glowTexture.Apply(false, true);
            _glowSprite = Sprite.Create(_glowTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _glowSprite;
        }

        private void OnDestroy()
        {
            foreach (var ring in _rings)
            {
                if (ring?.Mesh != null) Destroy(ring.Mesh);
            }

            if (_glowSprite != null) Destroy(_glowSprite);
            if (_glowTexture != null) Destroy(_glowTexture);
        }
    }
}
