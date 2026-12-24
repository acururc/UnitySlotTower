using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnitySlotTower.Core.Audio;

namespace UnitySlotTower.Tests.EditMode.Audio
{
    /// <summary>spec 033 AC-001: 実際のカタログの割り当て。</summary>
    public sealed class SoundCatalogAssetTests
    {
        private const string CatalogPath = "Assets/UnitySlotTower/Audio/SoundCatalog.asset";

        // 別バージョンを使い分ける出来事。ほかは1個。
        private static readonly Dictionary<SoundId, int> Versions = new Dictionary<SoundId, int>
        {
            [SoundId.SwordAttack] = 2,
            [SoundId.BowAttack] = 2,
            [SoundId.Hit] = 3,
            [SoundId.EnemyDefeat] = 3,
            [SoundId.CoinGet] = 3,
        };

        private static readonly Dictionary<SoundId, int> MaxVoices = new Dictionary<SoundId, int>
        {
            [SoundId.Bet] = 2, [SoundId.Lever] = 1, [SoundId.ReelSpin] = 1, [SoundId.ReelStop] = 3,
            [SoundId.LineHit] = 3, [SoundId.LineFanfare] = 3, [SoundId.Miss] = 1,
            [SoundId.Red7] = 2, [SoundId.White7] = 2, [SoundId.Blue7] = 2, [SoundId.Green7] = 2,
            [SoundId.Yellow7] = 2, [SoundId.Bar] = 2, [SoundId.CoinSymbol] = 2,
            [SoundId.Place] = 2, [SoundId.SwordAttack] = 3, [SoundId.BowAttack] = 3, [SoundId.Hit] = 4,
            [SoundId.EnemyDefeat] = 3, [SoundId.BossDefeat] = 1, [SoundId.BaseHit] = 2,
            [SoundId.WaveStart] = 1, [SoundId.BossAppear] = 1, [SoundId.Victory] = 1, [SoundId.Defeat] = 1,
            [SoundId.Button] = 2, [SoundId.Reject] = 1, [SoundId.CoinGet] = 3, [SoundId.Upgrade] = 2,
        };

        private static IEnumerable<SoundId> AllIds => (SoundId[])Enum.GetValues(typeof(SoundId));

        [TestCaseSource(nameof(AllIds))]
        public void Every_Event_Uses_Generated_Sounds_With_The_Same_Limits(SoundId id)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(CatalogPath);
            Assert.That(catalog.TryGet(id, out var entry), Is.True);
            Assert.That(entry.clips, Has.None.Null);
            var names = entry.clips.Select(c => c.name).ToArray();
            Assert.That(names, Has.All.StartsWith("gen_"));
            Assert.That(names, Is.Unique);
            Assert.That(entry.clips.Length, Is.EqualTo(Versions.TryGetValue(id, out var count) ? count : 1));
            Assert.That(entry.maxVoices, Is.EqualTo(MaxVoices[id]));
            Assert.That(entry.volume, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
        }
    }
}
