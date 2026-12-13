// ─────────────────────────────────────────────────────────────
// MaeulPanel.cs  —  나무 액자 창 공통 틀 (12/13 채영: 팀 게시판·엘프 꾸미기·쪽지 쓰기)
//
//  창 공통 규칙 (화면 100% 기준 px, 코드에서는 × MaeulGui.K)
//   · 폭 320, 높이는 내용에 맞춤 (내용 끝 → 창 아래 10). 빈 공간을 남기지 않는다
//   · 머리 줄: 왼쪽 ‹(첫 화면이 아닐 때) + 제목(굵게, 나무색), 오른쪽 × 닫기. 아래 점선
//     ‹·× 는 작은 ui_button(22×20) 위에 아이콘. 내용은 위에서 40부터
//   · 안쪽 좌우 여백 14, 묶음 사이 8, 묶음 머리글 줄 16(굵게, 나무색)
//   · 아래 버튼 줄: 오른쪽 끝에 [취소][하기], 폭 76. 하기는 초록, 채울 칸이 비면 회색(ui_button_off)
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul
{
    public static class MaeulPanel
    {
        public const float Width = 320f;
        public const float Pad = 14f;          // 안쪽 좌우 여백
        public const float Gap = 8f;           // 묶음 사이
        public const float SectionH = 16f;     // 묶음 머리글 줄
        public const float ContentTop = 40f;   // 머리 줄 + 점선 아래
        public const float BottomPad = 10f;    // 내용 끝 → 창 아래
        public const float ButtonW = 76f, ButtonH = 26f, SmallButtonW = 22f, SmallButtonH = 20f;

        static float K { get { return MaeulGui.K; } }

        static GUIStyle title, section, muted, mutedRight, center, bold, smallButton;

        /// <summary>창 제목(굵게 나무색) / 묶음 머리글 / 흐린 글자 / 가운데 글자 / 굵은 짙은 글자</summary>
        public static GUIStyle Title { get { Styles(); return title; } }
        public static GUIStyle Section { get { Styles(); return section; } }
        public static GUIStyle Muted { get { Styles(); return muted; } }
        public static GUIStyle MutedRight { get { Styles(); return mutedRight; } }
        public static GUIStyle Center { get { Styles(); return center; } }
        public static GUIStyle Bold { get { Styles(); return bold; } }

        static void Styles()
        {
            if (title != null && title.font == MaeulGui.Header.font) return;
            section = new GUIStyle(MaeulGui.Header) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
            section.padding = new RectOffset(0, 0, 0, 0);
            section.margin = new RectOffset(0, 0, 0, 0);
            title = new GUIStyle(section);
            muted = new GUIStyle(MaeulGui.Label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, richText = false, clipping = TextClipping.Overflow };
            muted.padding = new RectOffset(0, 0, 0, 0);
            muted.normal.textColor = MaeulGui.MutedInk;
            mutedRight = new GUIStyle(muted) { alignment = TextAnchor.MiddleRight };
            center = new GUIStyle(MaeulGui.Label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = false, clipping = TextClipping.Overflow };
            center.padding = new RectOffset(0, 0, 0, 0);
            smallButton = new GUIStyle(MaeulGui.Button) { fixedHeight = 0f, padding = new RectOffset(0, 0, 0, 0) };
            bold = new GUIStyle(center);
            if (MaeulGui.BoldFont != null) bold.font = MaeulGui.BoldFont; else bold.fontStyle = FontStyle.Bold;
        }

        /// <summary>창 자리: 가로 가운데가 centerX, 아래가 bottomY (화면 안으로 6px). 높이는 100% 기준 px</summary>
        public static Rect Place(float height, float centerX, float bottomY)
        {
            float w = Width * K, h = Mathf.Round(height * K), edge = 6f * K;
            float x = Mathf.Clamp(centerX - w / 2f, edge, Mathf.Max(edge, Screen.width - w - edge));
            float y = Mathf.Clamp(bottomY - h, edge, Mathf.Max(edge, Screen.height - h - edge));
            return new Rect(Mathf.Round(x), Mathf.Round(y), w, h);
        }

        /// <summary>창 틀 + 머리 줄. back/close = 그 버튼이 눌렸는지. 내용을 그릴 왼쪽 x를 돌려준다</summary>
        public static void Frame(Rect panel, string text, Texture2D icon, bool showBack, out bool back, out bool close)
        {
            Styles();
            GUI.Box(panel, GUIContent.none, MaeulGui.Window);
            float k = K;
            float x = panel.x + Pad * k, top = panel.y + 12f * k;
            back = false;
            if (showBack)
            {
                back = SmallButton(new Rect(x, top, SmallButtonW * k, SmallButtonH * k), MaeulGui.IconBack, "‹");
                x += (SmallButtonW + 6f) * k;
            }
            if (icon != null)
            {
                float s = 24f * k;
                GUI.DrawTexture(new Rect(x, Mathf.Round(top + SmallButtonH * k / 2f - s / 2f), s, s), icon);
                x += s + 4f * k;
            }
            GUI.Label(new Rect(x, top, panel.xMax - x - 40f * k, SmallButtonH * k), text, title);
            close = SmallButton(new Rect(panel.xMax - (Pad + SmallButtonW) * k, top, SmallButtonW * k, SmallButtonH * k), MaeulGui.IconClose, "×");
            MaeulGui.Divider(new Rect(panel.x + Pad * k, panel.y + 34f * k, panel.width - Pad * 2f * k, 4f * k));

            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { e.Use(); if (showBack) back = true; else close = true; }
        }

        /// <summary>작은 버튼(22×20) 위에 아이콘 (아이콘 그림이 없으면 글자)</summary>
        public static bool SmallButton(Rect r, Texture2D icon, string fallback)
        {
            Styles();
            bool hit = GUI.Button(r, icon != null ? GUIContent.none : new GUIContent(fallback), smallButton);
            if (icon != null)
            {
                float w = icon.width, h = icon.height;
                GUI.DrawTexture(new Rect(Mathf.Round(r.center.x - w / 2f), Mathf.Round(r.center.y - h / 2f), w, h), icon);
            }
            return hit;
        }

        /// <summary>묶음 머리글 한 줄 (굵게, 나무색). 다음 줄 y(머리글 아래 2px)를 돌려준다</summary>
        public static float SectionLabel(Rect panel, float y, string text)
        {
            Styles();
            GUI.Label(new Rect(panel.x + Pad * K, y, panel.width - Pad * 2f * K, SectionH * K), text, section);
            return y + (SectionH + 2f) * K;
        }

        /// <summary>아래 버튼 줄: 오른쪽 끝 [취소][하기]. 0 = 아무것도, 1 = 취소, 2 = 하기</summary>
        public static int ButtonRow(Rect panel, float y, string cancel, string ok, bool okEnabled)
        {
            float k = K, w = ButtonW * k, h = ButtonH * k, gap = 6f * k;
            Rect okRect = new Rect(panel.xMax - Pad * k - w, y, w, h);
            Rect cancelRect = new Rect(okRect.x - gap - w, y, w, h);
            int hit = 0;
            if (cancel != null && GUI.Button(cancelRect, cancel, NoFixed(MaeulGui.Button))) hit = 1;
            if (okEnabled) { if (GUI.Button(okRect, ok, NoFixed(MaeulGui.ButtonOn))) hit = 2; }
            else GUI.Label(okRect, ok, NoFixed(MaeulGui.ButtonOff));
            return hit;
        }

        /// <summary>D-1·오늘 같은 꼬리표 (흰 조각에 색을 입힘). 높이 16</summary>
        public static void ChipLabel(Rect r, string text, Color tint)
        {
            Color c = GUI.color;
            GUI.color = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a);
            GUI.Box(r, GUIContent.none, MaeulGui.Chip);
            GUI.color = c;
            GUI.Label(r, text, Center);
        }

        /// <summary>꼬리표 폭: 글자 + 좌우 8, 최소 40</summary>
        public static float ChipWidth(string text)
        {
            return Mathf.Max(40f * K, Center.CalcSize(new GUIContent(text)).x + 16f * K);
        }

        static readonly System.Collections.Generic.Dictionary<GUIStyle, GUIStyle> noFixed = new System.Collections.Generic.Dictionary<GUIStyle, GUIStyle>();

        /// <summary>fixedHeight를 뺀 복사본 (버튼을 원하는 높이로 그릴 때)</summary>
        public static GUIStyle NoFixed(GUIStyle s)
        {
            GUIStyle done;
            if (noFixed.TryGetValue(s, out done) && done != null && done.font == s.font) return done;
            done = new GUIStyle(s) { fixedHeight = 0f };
            noFixed[s] = done;
            return done;
        }

        /// <summary>Sprite 한 장을 IMGUI로 (tint = 곱할 색, 모자·옷 흰 레이어에 색 입힐 때)</summary>
        public static void DrawSprite(Rect r, Sprite s, Color tint)
        {
            if (s == null || s.texture == null) return;
            Texture2D t = s.texture;
            Rect tr = s.textureRect;
            Rect uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
            Color c = GUI.color;
            GUI.color = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a * tint.a);
            GUI.DrawTextureWithTexCoords(r, t, uv);
            GUI.color = c;
        }

        /// <summary>엘프 한 프레임 (몸 + 옷 + 모자). 그림 칸(128×128 2배 그림)이 r에 꽉 차게. cloth = null이면 옷 레이어 안 그림</summary>
        public static void DrawElf(Rect r, ElfArtSet art, string clipName, float time, Color hat, Color? cloth)
        {
            if (art == null) return;
            ElfArtSet.Clip clip = art.Resolve(clipName);
            if (clip == null || clip.Length == 0) return;
            int f = Mathf.FloorToInt(time * Mathf.Max(1f, clip.fps));
            f = clip.loop ? f % clip.Length : Mathf.Min(f, clip.Length - 1);
            DrawSprite(r, Pick(clip.body, f), Color.white);
            if (cloth.HasValue) DrawSprite(r, Pick(clip.cloth, f), cloth.Value);
            DrawSprite(r, Pick(clip.hat, f), hat);
        }

        static Sprite Pick(Sprite[] list, int f)
        {
            if (list == null || list.Length == 0) return null;
            return ElfArtSet.Crisp(list[Mathf.Clamp(f, 0, list.Length - 1)]);
        }
    }
}
