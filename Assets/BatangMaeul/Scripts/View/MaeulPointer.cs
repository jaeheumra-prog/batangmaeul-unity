// ─────────────────────────────────────────────────────────────
// MaeulPointer.cs  —  마우스 위치(월드 좌표)와 왼쪽·오른쪽 버튼을 읽는다
//
//  · 빌드(바탕화면 모드): 윈도우에서 직접 읽는다. 우리 창이 앞에 없어도 된다.
//  · 에디터(미리보기): 게임 뷰 안의 마우스를 읽는다.
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul
{
    public static class MaeulPointer
    {
        public static bool Read(out bool left, out bool right, out Vector2 world)
        {
            left = false;
            right = false;
            world = Vector2.zero;

            if (MaeulSpace.DesktopMode)
            {
                int x, y;
                using (Win32.PhysicalPixels())
                {
                    if (!Win32.CursorPos(out x, out y)) return false;
                }
                world = MaeulSpace.ToWorld(x, y);
                left = Win32.IsLeftMouseDown();
                right = Win32.IsRightMouseDown();
                return true;
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 sp = Input.mousePosition;
                Vector3 w = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, 10f));
                world = new Vector2(w.x, w.y);
                left = Input.GetMouseButton(0);
                right = Input.GetMouseButton(1);
                return true;
            }
#endif
            return false;
        }

        /// <summary>월드 좌표 → IMGUI 좌표 (왼쪽 위가 0,0)</summary>
        public static bool ToGui(Vector3 world, out Vector2 gui)
        {
            gui = Vector2.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0f) return false;
            gui = new Vector2(sp.x, Screen.height - sp.y);
            return true;
        }
    }
}
