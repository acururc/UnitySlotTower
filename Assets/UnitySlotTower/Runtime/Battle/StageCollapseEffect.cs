using System.Collections.Generic;
using UnityEngine;
using UnitySlotTower.Core.Battle;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// ステージ1の見せ場の後に、両脇の建物が内側へ倒れて上下の道をふさぐ演出（spec 031 FR-001・FR-002）。
    /// 建物は、崩れた後に置けなくなる高台のマスの上にステージの開始から立てておく。倒れる進みは戦闘の時計
    /// （<see cref="Battlefield.CollapseFall"/>）に合わせるので、一時停止と倍速に従う。道に落ちた瞬間に建物を消し、
    /// 作り直したマス（がれき）を土ぼこりで隠す。
    /// </summary>
    public sealed class StageCollapseEffect : MonoBehaviour
    {
        private const float FallAngle = 84f;
        private const float StartShakeSeconds = 0.9f;
        private const float StartShake = 0.03f;
        private const float ImpactShakeSeconds = 0.6f;
        private const float ImpactShake = 0.14f;
        private const int DustPerCell = 9;
        // 手前の列の建物は低くして、開始の群れが通る下の道を隠さない。
        private const float FrontHeight = 0.5f;

        private struct Building
        {
            public Transform Pivot;
            public float Sign;
            public float Delay;
        }

        private readonly List<Building> _buildings = new List<Building>();
        private readonly List<GridPoint> _buried = new List<GridPoint>();
        private BattleFieldView _view;
        private Battlefield _field;
        private ParticleSystem _dust;

        /// <summary>立っている（倒れている途中を含む）建物の数（テスト用）。</summary>
        public int BuildingCount => _buildings.Count;

        /// <summary>いまの土ぼこりの粒の数（テスト用）。</summary>
        public int DustCount => _dust != null ? _dust.particleCount : 0;

        internal static StageCollapseEffect Create(BattleFieldView view)
        {
            var root = new GameObject("Stage Collapse") { layer = view.gameObject.layer };
            root.transform.SetParent(view.transform, false);
            var effect = root.AddComponent<StageCollapseEffect>();
            effect._view = view;
            return effect;
        }

        /// <summary>ステージの開始: 前の演出を片づけ、<paramref name="after"/> に変わるステージなら倒れる建物を立てる。</summary>
        public void Prepare(BattleMap after, Battlefield field)
        {
            Clear();
            _field = field;
            if (_dust != null) _dust.Clear();
            var pieces = _view.Look != null ? _view.Look.collapseBuildings : null;
            if (after == null) return;

            var map = _view.Map;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    var cell = new GridPoint(x, y);
                    if (map.TileAt(cell) != MapTile.HighGround && after.TileAt(cell) == MapTile.HighGround) _buried.Add(cell);
                }
            }

            if (pieces == null || pieces.Length == 0) return;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x + 1 < map.Width; x += 2)
                {
                    if (!Falls(map, after, x, y) || !Falls(map, after, x + 1, y)) continue;
                    var piece = pieces[(x / 2 + y) % pieces.Length];
                    if (piece?.model != null) Stand(piece.model, new GridPoint(x, y), y * 2 < map.Height - 1 ? -1f : 1f);
                }
            }
        }

        private static bool Falls(BattleMap map, BattleMap after, int x, int y)
        {
            var cell = new GridPoint(x, y);
            return map.TileAt(cell) == MapTile.HighGround && after.TileAt(cell) == MapTile.Blocked;
        }

        // sign: 倒れる向き（-1 で手前、+1 で奥）。足元の道側の辺を軸にする。
        private void Stand(GameObject prefab, GridPoint cell, float sign)
        {
            var pivot = new GameObject($"Collapsing {cell.X},{cell.Y}").transform;
            pivot.SetParent(transform, false);
            var model = _view.PlacePiece(prefab, cell, 2, 1, transform, "Building", _view.HighTop);
            if (sign > 0f) model.localScale = Vector3.Scale(model.localScale, new Vector3(1f, FrontHeight, 1f));
            pivot.localPosition = model.localPosition + new Vector3(0f, 0f, sign * BattleFieldView.CellDepth * 0.5f);
            model.SetParent(pivot, true);
            _buildings.Add(new Building { Pivot = pivot, Sign = sign, Delay = PiecePacker.Hash(cell.X, cell.Y) % 100 / 100f * 0.3f });
        }

        /// <summary>倒れ始め: 弱く揺らし、足元に少し土ぼこりを出す。</summary>
        public void Begin()
        {
            Shake(StartShakeSeconds, StartShake);
            foreach (var building in _buildings) Dust(building.Pivot.localPosition, 5, 0.8f);
        }

        /// <summary>道に落ちた: 建物を消し、埋まったマスを土ぼこりで覆って強く揺らす。</summary>
        public void Impact()
        {
            foreach (var cell in _buried) Dust(_view.CellToLocal(cell) + Vector3.up * _view.HighTop, DustPerCell, 1.35f);
            Clear();
            Shake(ImpactShakeSeconds, ImpactShake);
        }

        private void Clear()
        {
            foreach (var building in _buildings)
            {
                if (building.Pivot != null) Destroy(building.Pivot.gameObject);
            }

            _buildings.Clear();
            _buried.Clear();
        }

        private void LateUpdate()
        {
            if (_field == null || !_field.IsCollapsing) return;
            var fall = (float)_field.CollapseFall;
            foreach (var building in _buildings)
            {
                // ゆっくり傾き始めて、だんだん速く倒れる。
                var t = Mathf.Clamp01((fall - building.Delay) / (1f - building.Delay));
                building.Pivot.localRotation = Quaternion.Euler(building.Sign * FallAngle * t * t * t, 0f, 0f);
            }
        }

        private void Shake(float seconds, float amplitude)
        {
            if (_view.BattleCamera != null) BattleCameraShake.Of(_view.BattleCamera).Shake(seconds, amplitude);
        }

        private void Dust(Vector3 position, int count, float size)
        {
            var material = _view.Look != null ? _view.Look.dustMaterial : null;
            if (material == null) return;
            if (_dust == null) _dust = CreateDust(material);
            for (var i = 0; i < count; i++)
            {
                var around = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0f, 0.3f), Random.Range(-0.5f, 0.5f));
                var grey = Random.Range(0.6f, 0.8f);
                _dust.Emit(new ParticleSystem.EmitParams
                {
                    position = position + around,
                    velocity = new Vector3(around.x * 0.8f, Random.Range(0.2f, 0.7f), around.z * 0.8f),
                    startSize = size * Random.Range(1.1f, 1.9f),
                    startLifetime = Random.Range(0.7f, 1.4f),
                    rotation = Random.Range(0f, 360f),
                    startColor = new Color(grey, grey * 0.94f, grey * 0.86f, 0.85f),
                }, 1);
            }
        }

        private ParticleSystem CreateDust(Material material)
        {
            var go = new GameObject("Dust") { layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 320;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.35f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.3f));
            var drawer = go.GetComponent<ParticleSystemRenderer>();
            drawer.sharedMaterial = material;
            drawer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }
    }
}
