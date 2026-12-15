// ─────────────────────────────────────────────────────────────
// MaeulPanel.cs  —  나무 액자 창 공통 틀 (12/13 채영: 팀 게시판·엘프 꾸미기·쪽지 쓰기)
//
//  창 공통 규칙 (화면 100% 기준 px, 코드에서는 × MaeulGui.K)
//   · 폭 320, 높이는 내용에 맞춤 (내용 끝 → 창 아래 10). 빈 공간을 남기지 않는다
//   · 머리 줄: 왼쪽 ‹(첫 화면이 아닐 때) + 제목(굵게, 나무색), 오른쪽 × 닫기. 아래 점선
//     ‹·× 는 작은 ui_button(22×20) 위에 아이콘. 내용은 위에서 40부터
//   · 안쪽 좌우 여백 14, 묶음 사이 8, 묶음 머리글 줄 16(굵게, 나무색)
//   · 아래 버튼 줄: 오른쪽 끝에 [취소][하기], 폭 76. 하기는 초록, 채울 칸이 비면 회색(ui_button_off)
//   · 12/15 화면이 넉넉하면 창 전체를 조금 키워 그린다 (BeginScaled/EndScaled, 게시판·쪽지·꾸미기 창)
//     12/15 오후: 너무 크다고 해서 한 단계씩 줄임 → 1080p 100% 모니터 1.25배, 1440p 1.5배, 노트북(150%)은 그대로
//     안쪽 코드는 지금처럼 100% 기준 × K로 그리면 됨
//   · 12/15 창 머리 줄(제목 줄)을 잡고 끌면 창이 움직인다. 창마다 옮긴 만큼을 기억 (게시판 화면을 바꿔도 그 자리)
//     BeginScaled("board") 처럼 이름을 주면 그 창의 자리를 쓰고, Place가 화면 밖으로 안 나가게 막음
// ─────────────────────────────────────────────────────────────
using System.Collections.Generic;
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

        /// <summary>12/15 지금 그리는 창의 배율 (BeginScaled ~ EndScaled 사이에서만 1이 아님)</summary>
        public static float Scale { get; private set; } = 1f;
        /// <summary>가장 긴 창(회의 잡기) 높이, 100% 기준 px. 이 창이 화면 55% 안에 들어가는 가장 큰 배율을 고른다</summary>
        const float TallestPanel = 470f;
        static readonly float[] ScaleSteps = { 1.5f, 1.25f };
        const float MaxHeightShare = 0.55f, MaxWidthShare = 0.3f;

        public static float PickScale()
        {
            float h = TallestPanel * K, w = Width * K;
            foreach (float s in ScaleSteps)
                if (h * s <= Screen.height * MaxHeightShare && w * s <= Screen.width * MaxWidthShare) return s;
            return 1f;
        }

        /// <summary>12/15 지금 그리는 창 이름 (옮긴 자리 기억용). BeginScaled에서 정하고 EndScaled에서 비움</summary>
        public static string DragKey { get; private set; }
        static readonly Dictionary<string, Vector2> dragOffsets = new Dictionary<string, Vector2>();
        static Vector2 dragLast;

        /// <summary>옮긴 자리를 잊음 (처음 자리로)</summary>
        public static void ResetPlace(string key) { if (key != null) dragOffsets.Remove(key); }

        /// <summary>창 그리기 시작: GUI를 배율만큼 키운다. 돌려받은 값을 EndScaled에 꼭 넘길 것 (try/finally).
        /// dragKey를 주면 그 창은 머리 줄을 끌어서 옮길 수 있다</summary>
        public static Matrix4x4 BeginScaled(string dragKey = null)
        {
            DragKey = dragKey;
            Matrix4x4 old = GUI.matrix;
            Scale = PickScale();
            if (Scale != 1f) GUI.matrix = old * Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            return old;
        }

        public static void EndScaled(Matrix4x4 old)
        {
            GUI.matrix = old;
            Scale = 1f;
            DragKey = null;
        }

        /// <summary>머리 줄을 잡고 끌기 (버튼보다 나중에 불러야 ‹ × 를 누르는 건 버튼이 먼저 가져감)</summary>
        static void HandleDrag(Rect header)
        {
            if (DragKey == null) return;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && header.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        dragLast = e.mousePosition;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        Vector2 off;
                        dragOffsets.TryGetValue(DragKey, out off);
                        dragOffsets[DragKey] = off + (e.mousePosition - dragLast);
                        dragLast = e.mousePosition;
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                    break;
            }
        }

        static GUIStyle title, section, muted, mutedRight, center, bold, smallButton, miniOn;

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
            miniOn = new GUIStyle(MaeulGui.ButtonOn) { fixedHeight = 0f, padding = new RectOffset(0, 0, 0, 0) };
            bold = new GUIStyle(center);
            if (MaeulGui.BoldFont != null) bold.font = MaeulGui.BoldFont; else bold.fontStyle = FontStyle.Bold;
        }

        /// <summary>창 자리: 가로 가운데가 centerX, 아래가 bottomY (화면 px, 화면 안으로 6px). 높이는 100% 기준 px.
        /// 12/15 BeginScaled 안이면 배율로 나눈 좌표(GUI 좌표)를 돌려준다</summary>
        public static Rect Place(float height, float centerX, float bottomY)
        {
            float sw = Screen.width / Scale, sh = Screen.height / Scale;
            centerX /= Scale; bottomY /= Scale;
            float w = Width * K, h = Mathf.Round(height * K), edge = 6f * K;
            float x = Mathf.Clamp(centerX - w / 2f, edge, Mathf.Max(edge, sw - w - edge));
            float y = Mathf.Clamp(bottomY - h, edge, Mathf.Max(edge, sh - h - edge));
            // 12/15 끌어서 옮긴 만큼 (화면 밖으로는 못 나감, 막힌 만큼은 기억하지 않음 → 되돌릴 때 바로 따라옴)
            Vector2 off;
            if (DragKey != null && dragOffsets.TryGetValue(DragKey, out off))
            {
                float mx = Mathf.Clamp(x + off.x, edge, Mathf.Max(edge, sw - w - edge));
                float my = Mathf.Clamp(y + off.y, edge, Mathf.Max(edge, sh - h - edge));
                dragOffsets[DragKey] = new Vector2(mx - x, my - y);
                x = mx; y = my;
            }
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
            HandleDrag(new Rect(panel.x, panel.y, panel.width, 34f * k));   // 12/15 머리 줄을 끌어서 창 옮기기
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

        /// <summary>12/15 글자 작은 버튼 (높이 18 정도: 고치기·지우기·모두 보기). positive = 초록</summary>
        public static bool Mini(Rect r, string text, bool positive = false)
        {
            Styles();
            return GUI.Button(r, text, positive ? miniOn : smallButton);
        }

        /// <summary>Mini 버튼 폭: 글자 + 좌우 6</summary>
        public static float MiniWidth(string text)
        {
            return Mathf.Ceil(Center.CalcSize(new GUIContent(text)).x + 12f * K);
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

        /// <summary>12/15 글자가 칸보다 길면 뒤를 줄이고 "…" (쪽지·택배 이름 칸 넘침 방지)</summary>
        public static string Fit(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text) || style.CalcSize(new GUIContent(text)).x <= width) return text;
            for (int n = text.Length - 1; n > 0; n--)
            {
                string cut = text.Substring(0, n) + "…";
                if (style.CalcSize(new GUIContent(cut)).x <= width) return cut;
            }
            return "…";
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
