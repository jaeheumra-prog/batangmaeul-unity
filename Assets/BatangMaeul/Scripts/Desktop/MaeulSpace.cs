// ─────────────────────────────────────────────────────────────
// MaeulSpace.cs  —  "화면 픽셀" ↔ "유니티 월드 좌표" 바꾸기
//
//  · 화면 픽셀 : 왼쪽 위가 (0,0), 아래로 갈수록 y 증가 (윈도우가 쓰는 방식)
//  · 월드 좌표 : 주 모니터 왼쪽 아래가 (0,0), 위로 갈수록 y 증가 (유니티가 쓰는 방식)
//  · 1 유닛 = 100 픽셀 (PPU). 물리 엔진이 다루기 좋은 크기라서 이렇게 정함.
//    → 1920x1080 화면 = 월드 19.2 x 10.8 유닛
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul
{
    public static class MaeulSpace
    {
        public const float PPU = 100f;

        /// <summary>주 모니터 전체 (화면 픽셀)</summary>
        public static PxRect Monitor = new PxRect(0, 0, 1920, 1080);

        /// <summary>작업 표시줄을 뺀 영역 (화면 픽셀). 마을 길은 이 영역의 맨 아래.</summary>
        public static PxRect WorkArea = new PxRect(0, 0, 1920, 1040);

        /// <summary>윈도우 화면 배율 (100% = 1, 150% = 1.5). 메뉴·말풍선 글자 크기(MaeulGui.K)에 씀.</summary>
        public static float UiScale = 1f;

        // ── 12/13 마을·엘프·문·접기 탭 크기 = 화면 크기 기준 ──
        //  예전엔 윈도우 배율(UiScale)로 키웠더니, 배율 150% 노트북에서는 크고 100% 데스크톱에서는 작았다.
        //  이제는 "모니터가 1920×1080의 몇 배인가"로 정한다 → 어느 컴퓨터든 화면에서 차지하는 비율이 같다.
        //  거기에 크기 단계(엘프 메뉴 > 크기: 작게 1.0 / 보통 1.25 / 크게 1.5)를 곱한다. 12/13 팀 의견으로 기본을 1.25로 키움.
        public const float BaseWidth = 1920f, BaseHeight = 1080f;
        public static readonly float[] SizeSteps = { 1.0f, 1.25f, 1.5f };
        public static readonly string[] SizeNames = { "작게", "보통", "크게" };

        /// <summary>모니터가 1920×1080의 몇 배인지 (가로·세로 중 작은 쪽). 1366×768 → 0.71, 2560×1440 → 1.33</summary>
        public static float ScreenFit
        {
            get
            {
                float w = Monitor.Width > 0 ? Monitor.Width : BaseWidth, h = Monitor.Height > 0 ? Monitor.Height : BaseHeight;
                return Mathf.Clamp(Mathf.Min(w / BaseWidth, h / BaseHeight), 0.6f, 3f);
            }
        }

        /// <summary>크기 단계 0 작게 · 1 보통 · 2 크게 (이 컴퓨터 설정에 저장)</summary>
        public static int SizeStep
        {
            get { return Mathf.Clamp(MaeulSettings.Data.sizeStep + 1, 0, SizeSteps.Length - 1); }
            set
            {
                int v = Mathf.Clamp(value, 0, SizeSteps.Length - 1) - 1;
                if (MaeulSettings.Data.sizeStep == v) return;
                MaeulSettings.Data.sizeStep = v;
                MaeulSettings.Save();
            }
        }

        /// <summary>마을 띠·엘프·문·접기 탭 배율 (그림 크기). 1920×1080 화면 + 보통이면 1.25</summary>
        public static float ArtScale { get { return ScreenFit * SizeSteps[SizeStep]; } }

        /// <summary>true = 빌드된 앱(진짜 바탕화면 위), false = 에디터 미리보기(게임 뷰 안의 작은 지도)</summary>
        public static bool DesktopMode
        {
            get { return !Application.isEditor && Win32.Supported; }
        }

        public static float ToWorldX(float px) { return (px - Monitor.Left) / PPU; }
        public static float ToWorldY(float py) { return (Monitor.Bottom - py) / PPU; }
        public static Vector2 ToWorld(float px, float py) { return new Vector2(ToWorldX(px), ToWorldY(py)); }

        public static Vector2 ToScreenPx(Vector2 world)
        {
            return new Vector2(world.x * PPU + Monitor.Left, Monitor.Bottom - world.y * PPU);
        }

        /// <summary>마을 길(작업 영역 바닥)의 월드 y</summary>
        public static float GroundY { get { return ToWorldY(WorkArea.Bottom); } }
    }
}
