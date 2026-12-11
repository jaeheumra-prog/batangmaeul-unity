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

        /// <summary>화면 배율 (100% = 1, 150% = 1.5). 엘프 크기에 씀.</summary>
        public static float UiScale = 1f;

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
