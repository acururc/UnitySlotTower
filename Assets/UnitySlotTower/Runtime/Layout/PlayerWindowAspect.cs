using System;
using UnityEngine;

namespace UnitySlotTower.Layout
{
    /// <summary>
    /// ビルド版のウィンドウを 3:4 にする（2026-12-04）。既定の 960×1280 は 1080 の画面に入りきらず縦が縮んで比率が崩れるので、
    /// 起動時に画面の高さの 85% を上限に 3:4 の大きさへ直す。全画面のとき・Editor・自動撮影（-screen-width 指定）では何もしない。
    /// ウィンドウの大きさ変更は Player Settings で切ってある（比率を保つため）。
    /// </summary>
    public static class PlayerWindowAspect
    {
        private const int MaxHeight = 1280;
        private const float ScreenShare = 0.85f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply()
        {
            if (Application.isEditor || Screen.fullScreenMode != FullScreenMode.Windowed)
            {
                return;
            }

            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (arg.Equals("-screen-width", StringComparison.OrdinalIgnoreCase)
                    || arg.Equals("-screen-height", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            var (width, height) = Size(Display.main.systemHeight);
            Debug.Log($"[SlotTower] window {Screen.width}x{Screen.height} -> {width}x{height} (display height {Display.main.systemHeight})");
            if (Screen.width != width || Screen.height != height)
            {
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
            }
        }

        /// <summary>画面の高さ（px）に入る 3:4 のウィンドウの大きさ。高さは 4 の倍数にそろえる。</summary>
        public static (int width, int height) Size(int displayHeight)
        {
            var height = displayHeight > 0 ? Mathf.Min(MaxHeight, Mathf.FloorToInt(displayHeight * ScreenShare)) : MaxHeight;
            height = Mathf.Max(4, height - height % 4);
            return (height * 3 / 4, height);
        }
    }
}
