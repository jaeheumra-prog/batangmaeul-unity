// ─────────────────────────────────────────────────────────────
// MaeulGizmos.cs  —  확인용 선 그리기 (카메라에 붙음, 빌트인 파이프라인 전용)
//
//  · 초록 선 = 발판 (창 윗변 중 밟을 수 있는 부분)   ← 실제 창 윗변과 딱 맞는지 보는 게 1주차 핵심
//  · 주황 선 = 마을 길 (작업 표시줄 바로 위)
//  · 에디터 미리보기에서만: 회색 = 모니터, 파랑 = 작업 영역, 흰색 = 창 테두리
//  선은 반투명이라 투명 창에서 클릭을 막지 않는다.
// ─────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEngine.Rendering;

namespace BatangMaeul
{
    [RequireComponent(typeof(Camera))]
    public class MaeulGizmos : MonoBehaviour
    {
        public bool showPlatforms = true;
        public bool showWindowOutlines = true;   // 에디터 미리보기에서만

        static Material mat;

        static bool noShader;

        static bool EnsureMaterial()
        {
            if (mat != null) return true;
            if (noShader) return false;
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) shader = Shader.Find("Sprites/Default");   // 빌드에서 못 찾을 때 대비
            if (shader == null) { noShader = true; DesktopState.AddLog("선 그리기용 셰이더를 못 찾아서 발판 선을 끔"); return false; }
            mat = new Material(shader);
            mat.hideFlags = HideFlags.HideAndDontSave;
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_ZTest", (float)CompareFunction.Always);
            return true;
        }

        void OnPostRender()
        {
            bool preview = !MaeulSpace.DesktopMode;
            if (!showPlatforms && !(preview && showWindowOutlines)) return;

            if (!EnsureMaterial()) return;
            mat.SetPass(0);
            GL.PushMatrix();

            DesktopState s = DesktopState.Current;
            float px = 1f / MaeulSpace.PPU;                       // 1픽셀 = 0.01 유닛
            float thick = 3f * MaeulSpace.UiScale * px;

            if (preview && showWindowOutlines)
            {
                GL.Begin(GL.LINES);
                Outline(s.Monitor, new Color(0.6f, 0.6f, 0.65f, 0.9f));
                Outline(s.WorkArea, new Color(0.35f, 0.55f, 1f, 0.9f));
                for (int i = 0; i < s.Windows.Count; i++)
                {
                    WindowInfo w = s.Windows[i];
                    Outline(w.Rect, w.IsForeground ? new Color(1f, 0.9f, 0.4f, 0.9f) : new Color(1f, 1f, 1f, 0.35f));
                }
                GL.End();
            }

            if (showPlatforms)
            {
                // 투명 창에서는 알파 0.45 → 화면에 남는 알파가 약 0.2라 클릭이 통과됨
                Color green = new Color(0.35f, 1f, 0.45f, preview ? 0.95f : 0.45f);
                Color orange = new Color(1f, 0.62f, 0.2f, preview ? 0.95f : 0.45f);
                if (preview) thick *= 4f;   // 작은 지도라 굵게

                GL.Begin(GL.QUADS);
                for (int i = 0; i < s.Windows.Count; i++)
                {
                    WindowInfo w = s.Windows[i];
                    float y = MaeulSpace.ToWorldY(w.Rect.Top);
                    for (int k = 0; k < w.TopSegments.Count; k++)
                    {
                        PxSpan seg = w.TopSegments[k];
                        Quad(MaeulSpace.ToWorldX(seg.X0), MaeulSpace.ToWorldX(seg.X1), y, y + thick, green);
                    }
                }
                float gy = MaeulSpace.ToWorldY(s.WorkArea.Bottom);
                Quad(MaeulSpace.ToWorldX(s.WorkArea.Left), MaeulSpace.ToWorldX(s.WorkArea.Right), gy, gy + thick, orange);
                GL.End();
            }

            GL.PopMatrix();
        }

        static void Quad(float x0, float x1, float y0, float y1, Color c)
        {
            GL.Color(c);
            GL.Vertex3(x0, y0, 0f);
            GL.Vertex3(x1, y0, 0f);
            GL.Vertex3(x1, y1, 0f);
            GL.Vertex3(x0, y1, 0f);
        }

        static void Outline(PxRect r, Color c)
        {
            if (r.IsEmpty) return;
            float x0 = MaeulSpace.ToWorldX(r.Left), x1 = MaeulSpace.ToWorldX(r.Right);
            float y0 = MaeulSpace.ToWorldY(r.Bottom), y1 = MaeulSpace.ToWorldY(r.Top);
            GL.Color(c);
            GL.Vertex3(x0, y0, 0f); GL.Vertex3(x1, y0, 0f);
            GL.Vertex3(x1, y0, 0f); GL.Vertex3(x1, y1, 0f);
            GL.Vertex3(x1, y1, 0f); GL.Vertex3(x0, y1, 0f);
            GL.Vertex3(x0, y1, 0f); GL.Vertex3(x0, y0, 0f);
        }
    }
}
