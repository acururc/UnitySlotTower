using System;

namespace UnitySlotTower.Core.Layout
{
    /// <summary>画面に対する割合（0〜1、左下原点）。Unity の Camera.rect と同じ向き。</summary>
    public readonly struct NormalizedRect
    {
        public NormalizedRect(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public double X { get; }
        public double Y { get; }
        public double Width { get; }
        public double Height { get; }
    }

    /// <summary>
    /// 縦長 3:4（12:16）の画面配置（plan 2章）。どの解像度でも 3:4 の領域を中央に置き、余白は黒帯にする。
    /// 3:4 領域の外枠（T614）の内側の上半分が戦闘カメラ、下半分が操作バーとスロット筐体（2026-11-17 D-87・T368 で 6:4 から変更）。
    /// </summary>
    public static class PortraitLayout
    {
        public const int ReferenceWidth = 1440;
        public const int ReferenceHeight = 1920;

        /// <summary>戦闘の高さの割合（上から。基準解像度で 960 px）。</summary>
        public const double BattleHeightRatio = 0.50;

        /// <summary>
        /// 戦闘の領域の上端の帯（T383、基準解像度で 96 px）の割合。spec 021 からカメラの領域は帯を除かない（HUD は戦闘の上に重なる）。
        /// 古い Setup（帯の配置）だけが使う。
        /// </summary>
        public const double TopBandRatio = 0.10;

        /// <summary>
        /// 戦闘カメラの領域（spec 021 FR-007）の上で HUD（上中央の HP・左上のスキル・右上のボタン）が重なる割合（領域の高さに対する割合）。
        /// マップの上下はこの内側に収める。
        /// </summary>
        public const double HudTopInset = 0.09;

        /// <summary>戦闘カメラの領域の下で、閉じた札のつまみ（spec 021 FR-005）が重なる割合。</summary>
        public const double HudBottomInset = 0.06;

        /// <summary>戦闘カメラの領域の下で、開いた札と所持金のつまみが重なる割合（2026-12-26、つまみの上端まで）。</summary>
        public const double HudOpenBottomInset = 0.28;

        /// <summary>スロット筐体の上端（下からの割合。基準解像度で 720 px）。ここから戦闘の下端までが操作バー（240 px）。</summary>
        public const float SlotAreaTop = 0.375f;

        /// <summary>
        /// 3:4 の領域のうち、スロット台の外枠（T614、FR-116）の内側に置く中身の大きさの割合。中身は同じ比のまま縮めて左右の中央・
        /// 下寄せに置く（基準解像度で 1267.2×1689.6 px、左右の柱 86.4 px・上のアーチ 182.4 px・下 48 px）。寸法は仮置き。
        /// </summary>
        public const double ContentScale = 0.88;

        /// <summary>中身の下の外枠の高さの割合（基準解像度で 48 px）。上のアーチは残り（1 − ContentScale − これ）。</summary>
        public const double ContentBottomRatio = 0.025;

        private const double Aspect = (double)ReferenceWidth / ReferenceHeight;

        public static NormalizedRect Letterbox(int screenWidth, int screenHeight)
        {
            if (screenWidth <= 0 || screenHeight <= 0)
            {
                return new NormalizedRect(0, 0, 1, 1);
            }

            if (MatchHeight(screenWidth, screenHeight))
            {
                var width = screenHeight * Aspect / screenWidth;
                return new NormalizedRect((1 - width) / 2, 0, width, 1);
            }

            var height = screenWidth / Aspect / screenHeight;
            return new NormalizedRect(0, (1 - height) / 2, 1, height);
        }

        /// <summary>外枠の内側の中身の領域（3:4 の領域を <see cref="ContentScale"/> 倍に縮め、左右の中央・下から <see cref="ContentBottomRatio"/> に置く）。</summary>
        public static NormalizedRect Content(int screenWidth, int screenHeight)
        {
            var box = Letterbox(screenWidth, screenHeight);
            var width = box.Width * ContentScale;
            var height = box.Height * ContentScale;
            return new NormalizedRect(box.X + (box.Width - width) / 2, box.Y + box.Height * ContentBottomRatio, width, height);
        }

        /// <summary>戦闘の領域（中身の上半分）。</summary>
        public static NormalizedRect Battle(int screenWidth, int screenHeight)
        {
            var box = Content(screenWidth, screenHeight);
            var height = box.Height * BattleHeightRatio;
            return new NormalizedRect(box.X, box.Y + box.Height - height, box.Width, height);
        }

        /// <summary>3:4 より横長なら高さ基準（CanvasScaler の match = 1）、縦長なら幅基準。</summary>
        public static bool MatchHeight(int screenWidth, int screenHeight) =>
            (double)screenWidth / Math.Max(1, screenHeight) >= Aspect;

        /// <summary>
        /// 戦闘カメラの領域（spec 021 FR-007）: 中身のうち、スロット筐体の上端（<see cref="SlotAreaTop"/>）から上の全部。
        /// HUD と開閉式の札の列は、この上に重なる。
        /// </summary>
        public static NormalizedRect BattleView(int screenWidth, int screenHeight)
        {
            var box = Content(screenWidth, screenHeight);
            var bottom = box.Height * SlotAreaTop;
            return new NormalizedRect(box.X, box.Y + bottom, box.Width, box.Height - bottom);
        }
    }
}
