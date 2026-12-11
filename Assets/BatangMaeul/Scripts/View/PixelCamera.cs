// ─────────────────────────────────────────────────────────────
// PixelCamera.cs  —  카메라가 "어디를 얼마나" 보여 줄지
//
//  · 빌드(바탕화면 모드): 우리 창이 덮고 있는 화면 부분을 1:1로 보여 준다
//    → 월드 좌표의 창 윗변 = 실제 화면의 창 윗변
//  · 에디터(미리보기): 모니터 전체를 게임 뷰 안에 작게 줄여서 보여 준다 (작은 지도)
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul
{
    [RequireComponent(typeof(Camera))]
    public class PixelCamera : MonoBehaviour
    {
        public Color previewBackground = new Color(0.11f, 0.12f, 0.15f, 1f);

        Camera cam;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            // 빌드에서는 배경이 완전히 투명해야 바탕화면이 비친다 (UniWindowController도 같은 걸 해 줌)
            cam.backgroundColor = MaeulSpace.DesktopMode ? new Color(0f, 0f, 0f, 0f) : previewBackground;
        }

        void LateUpdate()
        {
            DesktopState s = DesktopState.Current;

            if (MaeulSpace.DesktopMode && s.OwnHandle != System.IntPtr.Zero)
            {
                PxRect c;
                using (Win32.PhysicalPixels()) c = Win32.ClientRectOnScreen(s.OwnHandle);
                if (!c.IsEmpty)
                {
                    cam.orthographicSize = c.Height / (2f * MaeulSpace.PPU);
                    Vector2 center = MaeulSpace.ToWorld(c.CenterX, c.CenterY);
                    transform.position = new Vector3(center.x, center.y, -10f);
                    return;
                }
            }

            // 미리보기: 모니터 전체가 들어오게
            PxRect m = MaeulSpace.Monitor;
            float w = m.Width / MaeulSpace.PPU, h = m.Height / MaeulSpace.PPU;
            cam.orthographicSize = Mathf.Max(h * 0.5f, w * 0.5f / Mathf.Max(0.1f, cam.aspect)) * 1.04f;
            Vector2 mid = MaeulSpace.ToWorld(m.CenterX, m.CenterY);
            transform.position = new Vector3(mid.x, mid.y, -10f);
        }
    }
}
