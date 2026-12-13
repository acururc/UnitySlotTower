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
    /// 攻撃速度アップの間は味方の足元に風の渦を回し、味方が攻撃する（<see cref="BattleController.UnitAttacked"/>）たびに
    /// 攻撃した敵の向きへ青い残像の筋を出す。効果が切れたら渦を消す。時間は戦闘の時間（Time.deltaTime）。パーティクルは Setup（Build Blue7 Gale Effect）が作る。
    /// </summary>
    public sealed class Blue7GaleEffect : MonoBehaviour
    {
        // 竜巻が来ないとき（ステージが先に終わった）に溜めを止めるまでの、待ち時間を過ぎてからの余裕（秒）。
        private const float WhirlGrace = 0.5f;

        // 渦の上限（味方の数）。
        private const int MaxUnits = 64;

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
        [Tooltip("効果中の足元の渦（味方に付いて動く、回る）。位置と大きさは実行時に毎フレーム入れる。")]
        [SerializeField] private ParticleSystem swirl;
        [Tooltip("効果中に渦から昇る風の筋。")]
        [SerializeField] private ParticleSystem swirlStreaks;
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

        [Header("効果中")]
        [Tooltip("足元の渦の大きさ（マス = 1）。")]
        [SerializeField, Min(0f)] private float swirlSize = 1.8f;
        [Tooltip("渦が回る速さ（度 / 秒）。")]
        [SerializeField] private float swirlDegreesPerSecond = 540f;
        [SerializeField] private Color swirlColor = new Color(0.35f, 0.75f, 1f, 0.85f);
        [Tooltip("渦から昇る筋の数（毎秒、味方1体あたり）。続く効果なので控えめにして戦闘の邪魔をしない。")]
        [SerializeField, Min(0f)] private float swirlStreaksPerSecond = 10f;
        [Tooltip("攻撃したときの残像の筋の数。")]
        [SerializeField, Min(0)] private int afterimagesPerAttack = 7;

        private readonly ParticleSystem.Particle[] _swirlParticles = new ParticleSystem.Particle[MaxUnits];
        private readonly Vector3[] _swirlPositions = new Vector3[MaxUnits];
        private readonly Vector3[] _gatherPositions = new Vector3[MaxUnits];
        private int _swirlCount;
        private bool _swirlShown;
        private float _swirlAngle;
        private float _streakDebt;
        private int _gusting;
        private int _expectedWhirls;

        /// <summary>青7で溜めを始めた回数（テスト用）。</summary>
        public int PlayCount { get; private set; }

        /// <summary>竜巻が巻き上がった数（テスト用）。</summary>
        public int WhirlCount { get; private set; }

        /// <summary>攻撃で残像を出した回数（テスト用）。</summary>
        public int AfterimageCount { get; private set; }

        /// <summary>効果が切れて渦が消えた回数（テスト用）。</summary>
        public int FadeCount { get; private set; }

        /// <summary>風の筋が盤面を横切っている（竜巻の前）。</summary>
        public bool IsGusting => _gusting > 0;

        /// <summary>出ている足元の渦の数（攻撃速度アップの間だけ 0 より大きい）。</summary>
        public int SwirlCount => _swirlShown ? _swirlCount : 0;

        /// <summary>演出中か（溜め・渦・残っている粒のどれか）。</summary>
        public bool IsPlaying => IsGusting || _swirlShown || ActiveParticleCount > 0;

        /// <summary>出ている粒の数（テスト用。演出が終われば 0）。</summary>
        public int ActiveParticleCount =>
            Count(gustStreaks) + Count(gustWisps) + Count(gatherMotes) + Count(whirlStreaks) + Count(whirlPillar) + Count(whirlRing) +
            Count(swirl) + Count(swirlStreaks) + Count(afterimages);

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

        // 前のステージで来なかった竜巻を待たない。前のステージの渦は消す。
        private void OnNodeBegan()
        {
            _expectedWhirls = WhirlCount;
            HideSwirl();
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

        // 攻撃速度アップの間は毎フレーム生きている味方に渦を置き、切れたら消す。
        private void LateUpdate()
        {
            var field = battle.Field;
            var fast = field?.Effects != null && field.Effects.IsSpeedUp && fieldView.Map != null;
            if (fast)
            {
                PlaceSwirl(field);
            }
            else if (_swirlShown)
            {
                FadeCount++;
                for (var i = 0; i < _swirlCount; i++)
                {
                    Emit(swirlStreaks, _swirlPositions[i], Vector3.up * 2f);
                }

                HideSwirl();
            }
        }

        private void PlaceSwirl(Battlefield field)
        {
            _swirlCount = 0;
            _swirlAngle = Mathf.Repeat(_swirlAngle + swirlDegreesPerSecond * Time.deltaTime, 360f);
            foreach (var unit in field.Units)
            {
                if (_swirlCount >= MaxUnits)
                {
                    break;
                }

                if (!unit.IsAlive)
                {
                    continue;
                }

                var position = fieldView.CellTopToWorld(unit.Cell) + Vector3.up * 0.05f;
                var breath = 1f + 0.08f * Mathf.Sin(Time.time * 9f + _swirlCount * 1.3f);
                _swirlPositions[_swirlCount] = position;
                _swirlParticles[_swirlCount] = new ParticleSystem.Particle
                {
                    position = position,
                    startSize = swirlSize * breath,
                    rotation = _swirlCount * 47f - _swirlAngle,
                    startColor = swirlColor,
                    startLifetime = 100f,
                    remainingLifetime = 100f,
                };
                _swirlCount++;
            }

            if (!swirl.isPlaying)
            {
                swirl.Play();
            }

            swirl.SetParticles(_swirlParticles, _swirlCount);
            _swirlShown = true;

            // 渦から昇る筋。
            _streakDebt += swirlStreaksPerSecond * _swirlCount * Time.deltaTime;
            for (; _streakDebt >= 1f && _swirlCount > 0; _streakDebt -= 1f)
            {
                var at = _swirlPositions[UnityEngine.Random.Range(0, _swirlCount)];
                var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                var out1 = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var tangent = new Vector3(-out1.z, 0f, out1.x);
                Emit(swirlStreaks, at + out1 * 0.45f + Vector3.up * 0.1f, Vector3.up * UnityEngine.Random.Range(2f, 3.2f) + tangent * 2.5f);
            }
        }

        private void HideSwirl()
        {
            swirl.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _swirlShown = false;
            _swirlCount = 0;
            _streakDebt = 0f;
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
