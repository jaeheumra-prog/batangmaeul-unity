// ─────────────────────────────────────────────────────────────
// VillageTestCamera.cs  —  마을 시험 씬 카메라: 작업 영역 너비 전체가 Game 뷰에 들어오게
//  띠는 화면 맨 아래에 보인다. 띠만 크게 보고 싶으면 showWidth 를 0.5 쯤으로 줄이기.
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul.Village
{
    [RequireComponent(typeof(Camera))]
    public class VillageTestCamera : MonoBehaviour
    {
        [Range(0.2f, 1f)] public float showWidth = 1f;
        [Range(0f, 1f)] public float focusX = 0.5f;
        public Color background = new Color(0.25f, 0.29f, 0.47f, 1f);

        Camera cam;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
        }

        void LateUpdate()
        {
            PxRect w = MaeulSpace.WorkArea;
            float width = w.Width / MaeulSpace.PPU * showWidth;
            float size = width / (2f * Mathf.Max(0.1f, cam.aspect));
            float cx = MaeulSpace.ToWorldX(w.Left) + (w.Width / MaeulSpace.PPU - width) * focusX + width / 2f;
            float bottom = MaeulSpace.GroundY - 0.48f;      // 가짜 작업 표시줄까지 보이게
            cam.orthographicSize = size;
            transform.position = new Vector3(cx, bottom + size, -10f);
        }
    }
}
