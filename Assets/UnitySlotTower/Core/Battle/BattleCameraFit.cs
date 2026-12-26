using System;
using UnitySlotTower.Core.Layout;

namespace UnitySlotTower.Core.Battle
{
    /// <summary>
    /// 戦闘マップ全体が収まるカメラの距離と注視点（D-71、plan 16.6）。座標はフィールドのローカル（グリッドの中心が原点、
    /// x が列の右、z が奥〔CSV の上の行〕、y が上。マスの横幅は1単位、奥行きは <see cref="CellDepth"/>）。
    /// カメラは x 方向に傾けず、手前の上から俯角で注視点を向く。
    /// </summary>
    public static class BattleCameraFit
    {
        /// <summary>
        /// 俯角。spec 021 D-07 で 55°→70°、変更3 D-11 で キャラを横から見せるため 60° に。
        /// </summary>
        public const double DefaultPitchDegrees = 60;

        /// <summary>
        /// マスの奥行き（横幅 1 に対する、フィールドのローカルの z の長さ）。spec 021 変更3 D-11: 俯角を下げて縦に空く分を、
        /// マスを前後に長くして埋める。マスの数・道・射程は変わらない。
        /// </summary>
        public const float CellDepth = 1.25f;

        /// <summary>戦闘カメラの縦横比。筐体の上端から上の全部（1440:1200、spec 021 FR-007）。</summary>
        public const double DefaultAspect = PortraitLayout.ReferenceWidth /
            (PortraitLayout.ReferenceHeight * (1 - (double)PortraitLayout.SlotAreaTop));

        /// <summary>
        /// 縦の画角。横の画角を 6:4 のとき（縦 45°・1440:1152）と同じにする値: 2·atan(tan(22.5°) × 1440/1152 ÷ DefaultAspect)。
        /// </summary>
        public const double DefaultVerticalFovDegrees = 46.67773502987796;

        /// <summary>上下に HUD が重なる割合（spec 021）。マップの上下はこの内側に収める。</summary>
        public const double DefaultTopInset = PortraitLayout.HudTopInset;

        public const double DefaultBottomInset = PortraitLayout.HudBottomInset;

        /// <summary>開いた札が重なる割合。上に空きがある分だけマップを上へずらし、手前の道をこの上に出す（2026-12-26）。</summary>
        public const double DefaultOpenBottomInset = PortraitLayout.HudOpenBottomInset;

        /// <summary>マップの外側に足す余白（マス）。D-87（T368）で 0。</summary>
        public const double DefaultMargin = 0;

        /// <summary>上下に収める高さ（空中の敵の高さ）。</summary>
        public const double DefaultHeight = 1.2;

        /// <summary>左右に収める高さ（高台の上面）。空中の敵は手前の角で左右がわずかに切れてよい（D-87、T368）。</summary>
        public const double DefaultSideHeight = 0.5;

        /// <summary>カメラの置き方。<see cref="IsVisible"/> で点が視野に入るかを確かめられる。</summary>
        public readonly struct Pose
        {
            private Pose(double distance, double targetZ, double pitchDegrees, double verticalFovDegrees, double aspect)
            {
                Distance = distance;
                TargetZ = targetZ;
                PitchDegrees = pitchDegrees;
                VerticalFovDegrees = verticalFovDegrees;
                Aspect = aspect;
            }

            public static Pose Create(double distance, double targetZ, double pitchDegrees, double verticalFovDegrees,
                double aspect) => new Pose(distance, targetZ, pitchDegrees, verticalFovDegrees, aspect);

            /// <summary>注視点からカメラまでの距離。</summary>
            public double Distance { get; }

            /// <summary>注視点（x=0, y=0）の z。</summary>
            public double TargetZ { get; }

            public double PitchDegrees { get; }
            public double VerticalFovDegrees { get; }
            public double Aspect { get; }

            private double Pitch => PitchDegrees * Math.PI / 180;

            public double PositionY => Distance * Math.Sin(Pitch);
            public double PositionZ => TargetZ - Distance * Math.Cos(Pitch);

            /// <summary>
            /// 点が視野（左右・上下とも画角の内側、カメラの前）に入るか。境界上は入るとみなす。
            /// <paramref name="topInset"/>・<paramref name="bottomInset"/> は画面の上下で除く割合（HUD が重なる所）。
            /// </summary>
            public bool IsVisible(double x, double y, double z, double topInset = 0, double bottomInset = 0)
            {
                const double epsilon = 1e-9;
                var sin = Math.Sin(Pitch);
                var cos = Math.Cos(Pitch);
                var dy = y - PositionY;
                var dz = z - PositionZ;
                var depth = -dy * sin + dz * cos;
                if (depth <= 0)
                {
                    return false;
                }

                var up = dy * cos + dz * sin;
                var tanV = Math.Tan(VerticalFovDegrees * Math.PI / 360);
                var limit = depth * tanV * (1 - 2 * (up > 0 ? topInset : bottomInset));
                return Math.Abs(up) <= limit + epsilon &&Math.Abs(x) <= depth * tanV * Aspect + epsilon;
            }
        }

        /// <summary>
        /// 列数×行数（マスの奥行き <paramref name="cellDepth"/>）のマップの四隅（外側に <paramref name="margin"/> の余白）が視野に入る最小の距離を、注視点をマップの中心にして求める。
        /// 上下は地面と <paramref name="height"/>、左右は地面と <paramref name="sideHeight"/> の高さで収める。
        /// 上下は画面の上 <paramref name="topInset"/>・下 <paramref name="bottomInset"/> の割合（HUD が重なる所）を除いた内側に収める。
        /// そのあと、マスの大きさを変えずにカメラを下げ、手前の端を下 <paramref name="openBottomInset"/> の割合より上に出す（上が <paramref name="topInset"/> に当たるまで）。
        /// </summary>
        public static Pose Fit(int columns, int rows, double pitchDegrees = DefaultPitchDegrees,
            double verticalFovDegrees = DefaultVerticalFovDegrees, double aspect = DefaultAspect,
            double margin = DefaultMargin, double height = DefaultHeight, double sideHeight = DefaultSideHeight,
            double topInset = DefaultTopInset, double bottomInset = DefaultBottomInset, double cellDepth = CellDepth,
            double openBottomInset = DefaultOpenBottomInset)
        {
            if (columns <= 0 || rows <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(columns), $"マップの大きさが不正: {columns}×{rows}");
            }

            var pitch = pitchDegrees * Math.PI / 180;
            var sin = Math.Sin(pitch);
            var cos = Math.Cos(pitch);
            var tanV = Math.Tan(verticalFovDegrees * Math.PI / 360);
            var tanH = tanV * aspect;
            var hx = columns * 0.5 + margin;
            var hz = rows * cellDepth * 0.5 + margin;

            // 注視点から見た点 Q で、カメラは注視点 − 前方×距離。深さ = Q·前方 + 距離、上下 = Q·上、左右 = Q.x。
            var distance = 0.0;
            foreach (var z in new[] { -hz, hz })
            {
                foreach (var y in new[] { 0.0, height })
                {
                    var up = y * cos + z * sin;
                    var limit = tanV * (1 - 2 * (up > 0 ? topInset : bottomInset));
                    distance = Math.Max(distance, Math.Abs(up) / limit - (-y * sin + z * cos));
                }

                foreach (var y in new[] { 0.0, sideHeight })
                {
                    distance = Math.Max(distance, hx / tanH - (-y * sin + z * cos));
                }
            }

            // カメラを画面の下向きに動かす量（どの点の深さも変わらないので、マスの大きさと左右の収まりはそのまま）。
            double Depth(double y, double z) => -y * sin + z * cos + distance;
            var lift = hz * sin - Depth(0, -hz) * tanV * (1 - 2 * openBottomInset);
            foreach (var y in new[] { 0.0, height })
            {
                lift = Math.Min(lift, Depth(y, hz) * tanV * (1 - 2 * topInset) - (y * cos + hz * sin));
            }

            lift = Math.Max(0, lift);
            // 注視点は床（y=0）に置くので、下へ動かした分を注視点の z と距離に分ける。
            var targetZ = -lift / sin;
            return Pose.Create(distance + targetZ * cos, targetZ, pitchDegrees, verticalFovDegrees, aspect);
        }
    }
}
