using System;
using UnityEngine;
using UnitySlotTower.Core.Slot;
using UnitySlotTower.Slot;

namespace UnitySlotTower.Flow
{
    /// <summary>
    /// タイトルのリール（spec 029 FR-001）。決まった並びをゆっくり回し続けるだけの飾りで、抽選・乱数・コインには関わらない。
    /// 筐体の光も待ち受けの見た目（周りを光が流れる）にする。
    /// </summary>
    public sealed class TitleReels : MonoBehaviour
    {
        private static readonly SlotSymbol[] Order =
        {
            SlotSymbol.Red7, SlotSymbol.Coin, SlotSymbol.Blue7, SlotSymbol.Yellow7, SlotSymbol.Bar, SlotSymbol.Green7, SlotSymbol.White7,
        };

        [SerializeField] private SlotReelView[] reels = Array.Empty<SlotReelView>();
        [SerializeField] private SlotCabinetLights lights;
        [SerializeField] private Color lightColor = new Color(0.25f, 0.6f, 1f);
        [SerializeField, Range(0f, 1f)] private float lightLevel = 0.8f;
        [SerializeField, Range(0f, 1f)] private float lightChase = 0.7f;

        private void Start()
        {
            Canvas.ForceUpdateCanvases(); // リールのマスの高さは配置が決まってから測る。
            for (var i = 0; i < reels.Length; i++)
            {
                reels[i].Initialize(new ReelLayout(Order), i * 2);
                reels[i].StartSpin();
            }

            if (lights != null) lights.SetMood(lightColor, lightLevel, lightChase);
        }
    }
}
