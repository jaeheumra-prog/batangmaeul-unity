// ─────────────────────────────────────────────────────────────
// FoldTab.cs  —  마을 접기 탭의 자리 (마을 쪽과 바탕화면 쪽이 같이 쓴다)
//
//  · 펼쳤을 때: 마을 띠 윗면(천장) 위에 붙어 있다 → 바탕화면 엘프는 장애물로 보고 폴짝 뛰어넘는다
//  · 접었을 때: 작업 표시줄 바로 위 (예전 자리 그대로)
//  · 12/11: 채영 UI 2차 탭 그림(ui_fold_tab)이 연결돼 있으면 크기가 그 그림 크기(80×24)로 바뀐다
//  · 12/13: 탭 크기도 마을·엘프처럼 화면 크기 기준 (MaeulSpace.ArtScale) → 80×24 × ArtScale.
//           예전엔 윈도우 배율로 정해서 150% 노트북에서 160×48로 너무 컸다. 1920×1080 + 크기 '보통'이면 100×30
//  · 12/11: 탭을 잡고 양옆으로 끌어서 옮길 수 있다 (위아래는 그대로). 자리는 이 컴퓨터에 저장(PlayerPrefs).
//           바탕화면 문과는 겹치지 않게 비켜 선다 (DesktopElf가 KeepOut으로 문 자리를 알려 줌)
//  · 마을 쪽(VillageStrip)은 FoldTab.Gui(...)로 탭을 그리고,
//    바탕화면 쪽(DesktopElf)은 FoldTab.World(...)로 같은 자리에 장애물을 둔다.
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul.Shared
{
    public static class FoldTab
    {
        public const float WidthPx = 120f;      // UI 그림이 없을 때 (화면 px)
        public const float HeightPx = 24f;
        const float FoldedGapPx = 2f;           // 그림이 없을 때: 접었을 때 작업 표시줄과 띄우는 틈

        /// <summary>탭 크기 (화면 px) = 그림 크기(ui_fold_tab PNG 80×24) × MaeulSpace.ArtScale. 그림이 없으면 120×24 × ArtScale</summary>
        public static Vector2 SizePx
        {
            get
            {
                Vector2 png = ArtPng;
                Vector2 b = png.x > 0f ? png : new Vector2(WidthPx, HeightPx);
                float k = MaeulSpace.ArtScale;
                return new Vector2(Mathf.Round(b.x * k), Mathf.Round(b.y * k));
            }
        }

        /// <summary>탭 그림 PNG 크기 (없으면 0)</summary>
        static Vector2 ArtPng
        {
            get
            {
                UiArtSet art = UiArtSet.Current;
                UiArtSet.Piece p = art != null ? art.Get("ui_fold_tab") : null;
                return p != null && p.texture != null ? new Vector2(p.texture.width, p.texture.height) : Vector2.zero;
            }
        }

        static bool HasArt { get { return ArtPng.x > 0f; } }

        /// <summary>탭 그림 1px이 화면에서 몇 px인지 (화살표·점 크기에 곱함)</summary>
        public static float PixelScale { get { return MaeulSpace.ArtScale; } }

        // ── 가로 자리 (작업 영역 폭에 대한 비율, 0.5 = 가운데) ──
        const string PrefKey = "maeul.foldTabX";
        const float EdgePx = 8f;          // 화면 끝과 띄우는 틈
        static float fraction = -1f;
        static float keepMin = float.NaN, keepMax = float.NaN;   // 비켜야 할 자리 (월드 x, 바탕화면 문)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { fraction = -1f; keepMin = keepMax = float.NaN; }

        static float Fraction
        {
            get
            {
                if (fraction < 0f) fraction = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey, 0.5f));
                return fraction;
            }
        }

        /// <summary>탭 가운데의 월드 x (문·화면 끝을 비켜 선 자리)</summary>
        public static float CenterWorldX
        {
            get
            {
                PxRect area = MaeulSpace.WorkArea;
                return Clamp(MaeulSpace.ToWorldX(area.Left + area.Width * Fraction));
            }
        }

        /// <summary>끄는 중: 탭 가운데를 이 월드 x로 (양옆으로만). save = true면 이 컴퓨터에 저장</summary>
        public static void MoveTo(float worldX, bool save)
        {
            PxRect area = MaeulSpace.WorkArea;
            float px = Clamp(worldX) * MaeulSpace.PPU + MaeulSpace.Monitor.Left;
            fraction = Mathf.Clamp01((px - area.Left) / Mathf.Max(1f, area.Width));
            if (!save) return;
            PlayerPrefs.SetFloat(PrefKey, fraction);
            PlayerPrefs.Save();
        }

        /// <summary>탭이 들어가면 안 되는 자리 (월드 x 범위). 바탕화면 문 자리를 매 프레임 알려 준다</summary>
        public static void KeepOut(float minWorldX, float maxWorldX)
        {
            keepMin = minWorldX;
            keepMax = maxWorldX;
        }

        static float Clamp(float cx)
        {
            PxRect area = MaeulSpace.WorkArea;
            float half = SizePx.x / 2f / MaeulSpace.PPU, edge = EdgePx / MaeulSpace.PPU;
            float lo = MaeulSpace.ToWorldX(area.Left) + half + edge;
            float hi = MaeulSpace.ToWorldX(area.Right) - half - edge;
            cx = Mathf.Clamp(cx, lo, Mathf.Max(lo, hi));
            if (!float.IsNaN(keepMin) && cx + half + edge > keepMin && cx - half - edge < keepMax)
            {
                float left = keepMin - half - edge, right = keepMax + half + edge;
                bool goLeft = (cx - left < right - cx && left >= lo) || right > hi;
                cx = goLeft ? left : right;
            }
            return cx;
        }

        /// <summary>탭의 월드 사각형. folded=접힘, villageTopY=마을 띠 윗면(IVillageStrip.TopY)</summary>
        public static Rect World(bool folded, float villageTopY)
        {
            Vector2 px = SizePx;
            float w = px.x / MaeulSpace.PPU, h = px.y / MaeulSpace.PPU;
            float cx = CenterWorldX;
            float gap = HasArt ? 0f : FoldedGapPx;   // 그림 탭은 아랫변이 열려 있어서 바닥에 바로 붙임
            float bottom = folded ? MaeulSpace.GroundY + gap / MaeulSpace.PPU : villageTopY;
            return new Rect(cx - w / 2f, bottom, w, h);
        }

        /// <summary>탭을 그릴 IMGUI 사각형 (OnGUI 안에서)</summary>
        public static Rect Gui(Camera cam, bool folded, float villageTopY)
        {
            Vector2 px = SizePx;
            Rect w = World(folded, villageTopY);
            Vector3 s = cam.WorldToScreenPoint(new Vector3(w.center.x, w.yMin, 0f));
            return new Rect(Mathf.Round(s.x - px.x / 2f), Mathf.Round(Screen.height - s.y - px.y), px.x, px.y);
        }
    }
}
