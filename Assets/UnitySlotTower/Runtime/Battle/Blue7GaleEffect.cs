using System;
using UnityEngine;
using UnitySlotTower.Core.Battle;
using UnitySlotTower.Core.Simulation;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Battle
{
    /// <summary>
    /// 青7の疾風の演出（spec 024 FR-001・FR-002）。<see cref="BarPowerEffect"/> と同じく 3D のフィールドの上のパーティクルを戦闘カメラで写す。
    /// 揃うと盤面を青い風の筋が横切り、味方の足元へ風が渦を巻いて集まる（溜め）。Core が攻撃速度アップを始めた瞬間
    /// （<see cref="BattleController.BlueSped"/>）に味方ごとに青い竜巻が巻き上がる（揺れなし）。
    /// 攻撃速度アップの間は味方の体のまわりで小さな稲妻を光らせ（spec 040 FR-003）、味方が攻撃する（<see cref="BattleController.UnitAttacked"/>）たびに
    /// 攻撃した敵の向きへ青い残像の筋を出す。効果が切れたら消す。時間は戦闘の時間（Time.deltaTime）。パーティクルは Setup（Build Blue7 Gale Effect）が作る。
    /// </summary>
    public sealed class Blue7GaleEffect : MonoBehaviour
    {
        // 竜巻が来ないとき（ステージが先に終わった）に溜めを止めるまでの、待ち時間を過ぎてからの余裕（秒）。
        private const float WhirlGrace = 0.5f;

        // 目印を付ける味方の数の上限。
        private const int MaxUnits = 64;

        // 味方1体の稲妻の数と、1回の周期のうち光っている割合。
        private const int BoltsPerUnit = 3;
        private const float BoltShown = 0.6f;

        [SerializeField] private SlotCabinet cabinet;
        [SerializeField] private BattleController battle;
        [SerializeField] private BattleFieldView fieldView;

        [Header("パーティクル（Setup が作る）")]
        [Tooltip("盤面を横切る風の筋（飛ぶ向きに伸ばす）。")]
        [SerializeField] private ParticleSystem gustStreaks;
        [Tooltip("盤面を横切る太い風の帯（ぼかした煙を伸ばす）。")]
        [SerializeField] private ParticleSystem gustWisps;
        [Tooltip("溜めの間に味方の足元へ渦を巻いて集まる風の粒。")]
        [SerializeField] private ParticleSystem gatherMotes;
        [Tooltip("竜巻: 渦を巻いて昇る風の筋。")]
        [SerializeField] private ParticleSystem whirlStreaks;
        [Tooltip("竜巻: 縦長の風の柱。大きさは実行時に入れる。")]
        [SerializeField] private ParticleSystem whirlPillar;
        [Tooltip("竜巻: 足元から地面に広がる輪。")]
        [SerializeField] private ParticleSystem whirlRing;
        [Tooltip("攻撃したときの残像の筋。")]
        [SerializeField] private ParticleSystem afterimages;

        [Header("溜め（風の筋）")]
        [Tooltip("盤面を横切る筋の数（毎秒）。盤面の幅に比例させない（マップが広くても同じくらいの密度に見えるよう、行の数で割る）。")]
        [SerializeField, Min(0f)] private float gustsPerSecond = 220f;
        [Tooltip("筋の速さ（ワールド / 秒）。")]
        [SerializeField] private Vector2 gustSpeed = new Vector2(14f, 22f);
        [Tooltip("風の筋1本ごとに太い帯も出す割合。")]
        [SerializeField, Range(0f, 1f)] private float wispChance = 0.25f;
        [Tooltip("集まる粒の数（毎秒、味方1体あたり）。竜巻の直前ほど増える。")]
        [SerializeField, Min(0f)] private float motesPerSecond = 22f;
        [Tooltip("粒が集まってくる距離（マス = 1）。")]
        [SerializeField, Min(0f)] private float moteReach = 1.6f;
        [Tooltip("粒が足元へ入るときの渦の強さ。")]
        [SerializeField, Min(0f)] private float moteSwirl = 4f;

        [Header("竜巻")]
        [SerializeField, Min(0)] private int whirlStreaksPerUnit = 90;
        [Tooltip("筋が昇りながら巻く回数と、横向きの速さ（渦の強さ）。")]
        [SerializeField, Min(0f)] private float whirlTurns = 3f;
        [SerializeField, Min(0f)] private float whirlSwirl = 5f;
        [Tooltip("風の柱の幅と高さ（マス = 1）。")]
        [SerializeField] private Vector2 pillarSize = new Vector2(2f, 6f);

        [Header("攻撃速度アップの目印（spec 040 FR-003）")]
        [SerializeField] private BattleActorsView actors;
        [Tooltip("稲妻の材質。Setup が入れる。")]
        [SerializeField] private Material boltMaterial;
        [Tooltip("稲妻の高さ（ワールド）と、体の端からの離れ。")]
        [SerializeField, Min(0f)] private float boltSize = 0.55f;
        [SerializeField, Min(0f)] private float boltGap = 0.14f;
        [Tooltip("1本が光ってから次に光るまでの秒数。3本が少しずつずれて光る。")]
        [SerializeField, Min(0.05f)] private float boltSeconds = 0.5f;
        [Tooltip("攻撃したときの残像の筋の数。")]
        [SerializeField, Min(0)] private int afterimagesPerAttack = 7;

        private readonly Vector3[] _gatherPositions = new Vector3[MaxUnits];
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock _block;
        private int _markCount;
        private bool _marksShown;
        private Mesh _boltMesh;
        private int _gusting;
        private int _expectedWhirls;

        /// <summary>青7で溜めを始めた回数（テスト用）。</summary>
        public int PlayCount { get; private set; }

        /// <summary>竜巻が巻き上がった数（テスト用）。</summary>
        public int WhirlCount { get; private set; }

        /// <summary>攻撃で残像を出した回数（テスト用）。</summary>
        public int AfterimageCount { get; private set; }

        /// <summary>効果が切れて目印が消えた回数（テスト用）。</summary>
        public int FadeCount { get; private set; }

        /// <summary>風の筋が盤面を横切っている（竜巻の前）。</summary>
        public bool IsGusting => _gusting > 0;

        /// <summary>稲妻の目印が付いている味方の数（攻撃速度アップの間だけ 0 より大きい）。</summary>
        public int MarkCount => _marksShown ? _markCount : 0;

        /// <summary>演出中か（溜め・目印・残っている粒のどれか）。</summary>
        public bool IsPlaying => IsGusting || _marksShown || ActiveParticleCount > 0;

        /// <summary>出ている粒の数（テスト用。演出が終われば 0）。</summary>
        public int ActiveParticleCount =>
            Count(gustStreaks) + Count(gustWisps) + Count(gatherMotes) + Count(whirlStreaks) + Count(whirlPillar) + Count(whirlRing) +
            Count(afterimages);

        private void OnEnable()
        {
            cabinet.Aligned += OnAligned;
            battle.BlueSped += OnWhirl;
            battle.UnitAttacked += OnUnitAttacked;
            battle.NodeBegan += OnNodeBegan;
        }

        private void OnDisable()
        {
            cabinet.Aligned -= OnAligned;
            battle.BlueSped -= OnWhirl;
            battle.UnitAttacked -= OnUnitAttacked;
            battle.NodeBegan -= OnNodeBegan;
        }

        // 前のステージで来なかった竜巻を待たない。前のステージの目印は消す。
        private void OnNodeBegan()
        {
            _expectedWhirls = WhirlCount;
            HideMarks();
        }

        private void OnAligned(SlotSymbol symbol)
        {
            if (symbol == SlotSymbol.Blue7)
            {
                Play();
            }
        }

        /// <summary>青7の溜め（風の筋）を始める（筐体の揃いの通知と撮影から呼ぶ）。待ちが 0 なら溜めは出さない。</summary>
        public void Play()
        {
            var field = battle.Field;
            if (field?.Effects == null || fieldView.Map == null)
            {
                return;
            }

            PlayCount++;
            _expectedWhirls++;
            var delay = (float)field.Effects.BlueDelaySteps / SimulationClock.StepsPerSecond;
            // 待ちが 0 なら竜巻は揃いと同時（ApplySlot の中）なので溜めは出さない。
            if (delay > 0f)
            {
                _ = Gust(delay, _expectedWhirls);
            }
        }

        private async Awaitable Gust(float delay, int whirlIndex)
        {
            _gusting++;
            var token = destroyCancellationToken;
            try
            {
                var gustDebt = 0f;
                var windFromHighX = WindFromHighX(fieldView.Map);
                var moteDebt = 0f;
                for (var t = 0f; WhirlCount < whirlIndex && t < delay + WhirlGrace; t += Time.deltaTime)
                {
                    var progress = Mathf.Clamp01(t / delay);
                    var map = fieldView.Map;
                    if (map == null)
                    {
                        break;
                    }

                    // 風の筋: 自陣側（出現口と反対の端）の外から敵側へ、行をばらして高さも少しずらす。始めと竜巻の直前は多い。
                    var fromX = windFromHighX ? map.Width + 1.5 : -1.5;
                    var toX = windFromHighX ? -1.5 : map.Width + 1.5;
                    gustDebt += gustsPerSecond * (1.2f - 0.6f * Mathf.Sin(Mathf.PI * progress)) * Time.deltaTime;
                    for (; gustDebt >= 1f; gustDebt -= 1f)
                    {
                        var row = UnityEngine.Random.Range(-0.5f, map.Height - 0.5f);
                        var from = fieldView.PositionToWorld(fromX, row, false) + Vector3.up * UnityEngine.Random.Range(0.2f, 1.2f);
                        var to = fieldView.PositionToWorld(toX, row, false);
                        var direction = (new Vector3(to.x, from.y, to.z) - from).normalized;
                        var start = from + direction * UnityEngine.Random.Range(0f, map.Width * 0.5f);
                        Emit(gustStreaks, start,
                            direction * UnityEngine.Random.Range(gustSpeed.x, gustSpeed.y) + Vector3.up * UnityEngine.Random.Range(-0.3f, 0.3f));
                        // 太い風の帯（ぼかした煙）をときどき重ねて、風に厚みを出す。
                        if (gustWisps != null && UnityEngine.Random.value < wispChance)
                        {
                            Emit(gustWisps, start, direction * UnityEngine.Random.Range(gustSpeed.x, gustSpeed.y) * 0.7f);
                        }
                    }

                    // 集まる粒: 味方の足元へ渦を巻いて入る。竜巻の直前ほど多い。
                    var count = GatherPoints();
                    moteDebt += motesPerSecond * (0.4f + 1.6f * progress) * count * Time.deltaTime;
                    for (; moteDebt >= 1f && count > 0; moteDebt -= 1f)
                    {
                        var at = _gatherPositions[UnityEngine.Random.Range(0, count)];
                        var side = UnityEngine.Random.insideUnitCircle.normalized * (moteReach * UnityEngine.Random.Range(0.7f, 1f));
                        var from = at + new Vector3(side.x, UnityEngine.Random.Range(0.1f, 0.8f), side.y);
                        var swirlVelocity = new Vector3(-side.y, 0f, side.x) * moteSwirl;
                        Emit(gatherMotes, from, (at + Vector3.up * 0.3f - from) * 2.4f + swirlVelocity);
                    }

                    await Awaitable.NextFrameAsync(token);
                }
            }
            catch (OperationCanceledException)
            {
                // シーンを離れた: 粒ごと消えるので片付けない。
                return;
            }
            finally
            {
                _gusting--;
            }
        }

        // 出現口が左半分（x の小さい側）にあれば、風は x の大きい側（自陣）から吹く。出現口がなければ x の大きい側から。
        private static bool WindFromHighX(BattleMap map)
        {
            if (map == null)
            {
                return true;
            }

            var sum = 0;
            var count = 0;
            for (var x = 0; x < map.Width; x++)
            {
                for (var y = 0; y < map.Height; y++)
                {
                    if (map.SpawnNumberAt(new GridPoint(x, y)) > 0)
                    {
                        sum += x;
                        count++;
                    }
                }
            }

            return count == 0 || sum < count * (map.Width - 1) * 0.5f;
        }

        // 生きている味方の足元（最大 MaxUnits）。
        private int GatherPoints()
        {
            var field = battle.Field;
            var count = 0;
            if (field == null)
            {
                return 0;
            }

            foreach (var unit in field.Units)
            {
                if (count >= MaxUnits)
                {
                    break;
                }

                if (unit.IsAlive)
                {
                    _gatherPositions[count++] = fieldView.CellTopToWorld(unit.Cell) + Vector3.up * 0.04f;
                }
            }

            return count;
        }

        // Core が攻撃速度アップを始めた: 味方ごとに竜巻を巻き上げる（揺れなし）。
        private void OnWhirl()
        {
            WhirlCount++;
            var field = battle.Field;
            if (field == null || fieldView.Map == null)
            {
                return;
            }

            gatherMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var shown = 0;
            foreach (var unit in field.Units)
            {
                if (!unit.IsAlive || shown++ >= MaxUnits)
                {
                    continue;
                }

                var at = fieldView.CellTopToWorld(unit.Cell);
                Emit(whirlRing, at + Vector3.up * 0.05f, Vector3.zero);
                whirlPillar.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * (pillarSize.y * 0.45f),
                    startSize3D = new Vector3(pillarSize.x, pillarSize.y, 1f),
                    applyShapeToPosition = false,
                }, 1);
                // 筋は細い足元から広がりながら渦を巻いて昇る（竜巻の形）。
                for (var k = 0; k < whirlStreaksPerUnit; k++)
                {
                    var u = k / (float)Mathf.Max(1, whirlStreaksPerUnit);
                    var angle = u * Mathf.PI * 2f * whirlTurns + UnityEngine.Random.Range(-0.25f, 0.25f);
                    var radius = 0.15f + 0.45f * u;
                    var out1 = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var tangent = new Vector3(-out1.z, 0f, out1.x);
                    Emit(whirlStreaks, at + out1 * radius + Vector3.up * (0.1f + 1.2f * u),
                        Vector3.up * UnityEngine.Random.Range(3f, 6f) + tangent * whirlSwirl * (0.6f + u) + out1 * UnityEngine.Random.Range(0.3f, 1.2f));
                }
            }
        }

        // 味方が攻撃した: 攻撃速度アップの間だけ、その味方から敵の向きへ残像の筋を出す。
        private void OnUnitAttacked(BattleUnit unit, BattleEnemy enemy)
        {
            var field = battle.Field;
            if (field?.Effects == null || !field.Effects.IsSpeedUp || fieldView.Map == null)
            {
                return;
            }

            AfterimageCount++;
            var from = fieldView.CellTopToWorld(unit.Cell) + Vector3.up * 0.5f;
            var toward = enemy != null ? fieldView.PositionToWorld(enemy.X, enemy.Y, enemy.Definition.IsAir) + Vector3.up * 0.4f : from + Vector3.right;
            var direction = toward - from;
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.right;
            for (var k = 0; k < afterimagesPerAttack; k++)
            {
                var offset = UnityEngine.Random.insideUnitSphere * 0.25f;
                Emit(afterimages, from + offset, direction * UnityEngine.Random.Range(8f, 13f));
            }
        }

        // 攻撃速度アップの間は毎フレーム生きている味方に目印を描き、切れたら消す。体の位置が決まった後に描く。
        private void LateUpdate()
        {
            var field = battle.Field;
            if (field?.Effects != null && field.Effects.IsSpeedUp && fieldView.Map != null)
            {
                DrawMarks(field);
            }
            else if (_marksShown)
            {
                FadeCount++;
                HideMarks();
            }
        }

        private void DrawMarks(Battlefield field)
        {
            _marksShown = true;
            _markCount = 0;
            _block ??= new MaterialPropertyBlock();
            if (_boltMesh == null) _boltMesh = CreateBolt();
            var view = fieldView.BattleCamera.transform;
            foreach (var unit in field.Units)
            {
                if (!unit.IsAlive || _markCount >= MaxUnits) continue;
                _markCount++;
                if (!actors.TryGetBodyBounds(unit, out var bounds)) continue;

                // 体の左右（画面で見た端）に3本。順に光り、光るたびに高さと傾きを変える。
                var e = bounds.extents;
                var halfWidth = Extent(e, view.right);
                var halfHeight = Extent(e, view.up);
                var front = bounds.center - view.forward * Extent(e, view.forward);
                for (var i = 0; i < BoltsPerUnit; i++)
                {
                    var time = Time.time / boltSeconds + (float)i / BoltsPerUnit + _markCount * 0.37f;
                    var turn = Mathf.Floor(time);
                    var age = time - turn;
                    if (age > BoltShown) continue;
                    var seed = turn * 7.13f + i * 3.71f + _markCount * 1.93f;
                    var side = i == 1 ? 1f : i == 0 ? -1f : Hash(seed + 5f) < 0.5f ? -1f : 1f;
                    var height = Mathf.Lerp(-0.6f, 0.9f, Hash(seed));
                    var scale = boltSize * Mathf.Lerp(0.8f, 1.1f, Hash(seed + 1f));
                    var at = front + view.right * (side * (halfWidth + boltGap)) + view.up * (halfHeight * height);
                    var rotation = view.rotation * Quaternion.Euler(0f, 0f, -side * Mathf.Lerp(5f, 35f, Hash(seed + 2f)));
                    // 光った直後に一度またたいてから消える。
                    var alpha = age < 0.08f || age > 0.16f ? 1f - Mathf.InverseLerp(BoltShown * 0.6f, BoltShown, age) : 0.35f;
                    _block.SetColor(ColorId, new Color(1f, 1f, 1f, alpha));
                    Graphics.RenderMesh(new RenderParams(boltMaterial) { layer = gameObject.layer, matProps = _block }, _boltMesh, 0,
                        Matrix4x4.TRS(at, rotation, new Vector3(side * scale, scale, scale)));
                }
            }
        }

        private static float Extent(Vector3 extents, Vector3 axis) =>
            Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;

        private static float Hash(float seed) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f) * 43758.547f, 1f);

        // 高さ 1 の稲妻。奥から順に、ぼけた青い光・青い縁・白い芯。
        private static Mesh CreateBolt()
        {
            var shape = new[]
            {
                new Vector2(0.09f, 0.5f), new Vector2(-0.24f, -0.07f), new Vector2(-0.03f, -0.07f),
                new Vector2(-0.13f, -0.5f), new Vector2(0.25f, 0.12f), new Vector2(0.04f, 0.12f),
            };
            var n = shape.Length;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var colors = new System.Collections.Generic.List<Color>();
            var triangles = new System.Collections.Generic.List<int>();
            var glow = new Color(0.15f, 0.6f, 1f, 0.55f);
            AddRing(0.06f, glow);
            AddRing(0.2f, new Color(glow.r, glow.g, glow.b, 0f));
            for (var i = 0; i < n; i++)
            {
                var next = (i + 1) % n;
                triangles.AddRange(new[] { i, next, n + i, next, n + next, n + i });
            }

            AddRing(0.06f, new Color(0.25f, 0.75f, 1f, 1f));
            Fill(2 * n);
            AddRing(0f, new Color(0.95f, 1f, 1f, 1f));
            Fill(3 * n);
            var mesh = new Mesh { name = "Bolt Mark", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            return mesh;

            // 形を外へ grow だけ広げた輪郭。
            void AddRing(float grow, Color color)
            {
                for (var i = 0; i < n; i++)
                {
                    var before = (shape[i] - shape[(i + n - 1) % n]).normalized;
                    var after = (shape[(i + 1) % n] - shape[i]).normalized;
                    var a = new Vector2(before.y, -before.x);
                    var b = new Vector2(after.y, -after.x);
                    var miter = (a + b).normalized;
                    vertices.Add(shape[i] + miter * (grow / Mathf.Max(0.5f, Vector2.Dot(miter, a))));
                    colors.Add(color);
                }
            }

            void Fill(int start)
            {
                foreach (var k in new[] { 0, 1, 2, 0, 2, 5, 2, 3, 4, 2, 4, 5 }) triangles.Add(start + k);
            }
        }

        private void OnDestroy()
        {
            if (_boltMesh != null) Destroy(_boltMesh);
        }

        private void HideMarks()
        {
            _marksShown = false;
            _markCount = 0;
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity) =>
            system.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                applyShapeToPosition = false,
            }, 1);

        private static int Count(ParticleSystem system) => system != null ? system.particleCount : 0;
    }
}
