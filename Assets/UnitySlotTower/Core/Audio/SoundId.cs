namespace UnitySlotTower.Core.Audio
{
    /// <summary>効果音を鳴らす出来事（spec 014 FR-001〜FR-003）。音の割り当ては Runtime の SoundCatalog。</summary>
    public enum SoundId
    {
        // スロット（FR-001）
        Bet,
        Lever,
        ReelSpin,
        ReelStop,
        LineHit,
        Miss,
        Red7,
        Blue7,
        Green7,
        Yellow7,
        Bar,
        CoinSymbol,

        // 戦闘（FR-002）
        Place,
        SwordAttack,
        BowAttack,
        Hit,
        EnemyDefeat,
        BossDefeat,
        BaseHit,
        WaveStart,
        BossAppear,
        Victory,
        Defeat,

        // UI（FR-003）
        Button,
        Reject,
        CoinGet,

        // spec 015 FR-023: 揃いに重ねる上昇音（既存の番号を変えないよう末尾に足す）。
        LineFanfare,

        // 2026-12-04: 札の強化に成功した音。
        Upgrade,

        // spec 023: 白7（凍結、旧青7の音）。青7は攻撃速度アップの音になる。
        White7,
    }

    /// <summary>BGM（spec 014 FR-004）。</summary>
    public enum BgmTrack
    {
        None,
        Title,
        Battle,
        Boss,

        // spec 035: 戦闘・後半と最終ボス（既存の番号を変えないよう末尾に足す）。Battle は前半、Boss は中ボス。
        BattleLate,
        FinalBoss,
    }
}
