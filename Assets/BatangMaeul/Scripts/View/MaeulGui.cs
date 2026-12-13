// ─────────────────────────────────────────────────────────────
// MaeulGui.cs  —  패널·말풍선·버튼·이름표·메뉴 스타일 (IMGUI)
//
//  투명 창에서는 "불투명한 픽셀"만 클릭이 된다.
//  그래서 패널·말풍선 배경은 거의 불투명하게(0.9 이상) 칠해야 버튼이 눌린다.
//
//  UI 그림(Resources/UiArtSet, 채영 UI 2차)이 연결돼 있으면 에셋팀 그림(9-slice)과 갈무리11 12px로 그린다.
//   · 창(Window, 메뉴)·버튼(Button)·말풍선(Bubble)·입력 칸(InputBox): 크림·흰 바탕 + 짙은 밤색 글자
//   · 켜짐·하겠다는 답(ButtonOn): 초록 + 흰 글자 / 이름표(Tag): 밤색 알약 + 흰 글자
//   · 그림은 2배 크기라서 배율 150% 미만에서는 반으로 줄여(점 그대로) 쓴다 → 화면에서 그림 1칸 = 1px.
//     150% 이상이면 2배 그대로 쓰고, 글자·간격도 2배(K = 2)로 맞춘다.
//  연결이 없으면 예전처럼 단색 상자 + 맑은 고딕으로 그린다.
//
//  정렬 규칙 (채영 UI 전달 메모, 화면 100% 기준 px, 코드에서는 × K)
//   · 말풍선: 좌우 12, 위아래 8, 글자 줄 16 → 글자만 32, 버튼 한 줄 붙으면 62. 화면 끝에서 6 안으로, 꼬리는 대상 위
//   · 버튼 줄: 모두 같은 폭(가장 긴 글자 + 24, 최소 56), 사이 6, 가운데
//   · 이름표: 높이 20, 좌우 8, 상태 점 5 + 간격 5
// ─────────────────────────────────────────────────────────────
using System.Collections.Generic;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul
{
    public static class MaeulGui
    {
        public static GUIStyle Window, Label, Small, Button, ButtonOn, Bubble, Tag, Header;
        /// <summary>글자 입력 칸 (쪽지·공지·'어디까지 했어?'). 한글 글꼴이 들어 있음</summary>
        public static GUIStyle InputBox;
        /// <summary>마을 접기 탭 (그림이 없을 때 쓰는 버튼 모양)</summary>
        public static GUIStyle Tab;

        // ── 메뉴 줄·말풍선 안쪽 (UI 2차) ──
        /// <summary>메뉴 항목 글자 (왼쪽 맞춤) / 켜진 항목 글자 (흰색) / 묶음 머리글 (굵게, 나무색)</summary>
        public static GUIStyle MenuItem, MenuItemOn, MenuHeader;
        /// <summary>메뉴 줄 배경: 마우스 올림(노랑) / 켜짐(초록)</summary>
        public static GUIStyle RowHover, RowOn;
        /// <summary>말풍선 안 버튼 (기본 / 하겠다는 답 = 초록)</summary>
        public static GUIStyle BubbleButton, BubbleButtonOn;
        /// <summary>말풍선 안 글자 (배경 없음, 가운데) / 이름표 안 글자 (배경 없음, 흰색)</summary>
        public static GUIStyle BubbleText, TagText;

        /// <summary>접기 탭 화살표·말풍선 꼬리·상태 점·하위 메뉴 ▶·구분선·접기 탭·메뉴 아이콘 (UI 그림이 없으면 null)</summary>
        public static Texture2D ArrowUp, ArrowDown, BubbleTail, StatusDot, SubmenuArrow, DividerTex, FoldTabTex;
        public static Texture2D IconBook, IconPencil, IconTalk;

        // ── 12/13 팀 게시판·엘프 꾸미기 추가분 ──
        /// <summary>누를 수 없는 버튼 (내용이 비었을 때, 회색 글자) / 압정 쪽지 카드 / D-1·오늘 꼬리표(흰색 → GUI.color로 색) / 달력 오늘 빨간 테두리</summary>
        public static GUIStyle ButtonOff, Card, Chip, DayToday;
        /// <summary>창 닫기 × / 뒤로 ‹ / 공지 확인 체크 / 달력 아이콘 / 달력 일정 점(흰색) / 색 동그라미(흰색) / 고른 색 테두리</summary>
        public static Texture2D IconClose, IconBack, IconCheck, IconCalendar, DayDot, Swatch, SwatchRing;
        /// <summary>흐린 글자 색 (지난 날·도움말·글쓴이)</summary>
        public static Color MutedInk = new Color(0.59f, 0.55f, 0.53f, 1f);

        /// <summary>UI 그림을 쓰는 중이면 true</summary>
        public static bool UsingArt { get; private set; }
        /// <summary>픽셀 글꼴(갈무리11)을 쓰는 중이면 true</summary>
        public static bool UsingPixelFont { get; private set; }
        /// <summary>화면 px 배율: 보통 1, UI 그림을 2배 그대로 쓰는 큰 배율 화면이면 2. 간격 숫자에 곱해서 쓴다</summary>
        public static int K { get; private set; }

        /// <summary>맑은 고딕 (작은 글자처럼 픽셀 글꼴로 쓰기 어려운 곳에)</summary>
        public static Font SystemFont { get; private set; }

        /// <summary>갈무리11 굵게 (픽셀 글꼴을 쓸 때만, 아니면 null)</summary>
        public static Font BoldFont { get; private set; }

        /// <summary>픽셀 글꼴이면 12의 배수(× K)로 맞춘 글자 크기 (13→12, 22→24). 아니면 그대로.
        /// 갈무리11은 12px 격자로 그려진 글꼴이라 13·14·15px로 쓰면 글자가 깨져 보인다</summary>
        public static int FontPx(int wanted)
        {
            if (!UsingPixelFont) return wanted;
            int unit = UiArtSet.FontPx;
            return Mathf.Max(1, Mathf.RoundToInt(wanted / (float)unit)) * unit * K;
        }

        /// <summary>직접 만든 스타일을 픽셀 글꼴 규칙에 맞춤: 크기는 12의 배수, 굵게는 굵은 글꼴 파일로 (가짜 굵게는 번져 보임)</summary>
        public static void Pixelize(GUIStyle style)
        {
            if (style == null || !UsingPixelFont) return;
            style.fontSize = FontPx(style.fontSize > 0 ? style.fontSize : UiArtSet.FontPx);
            if (style.fontStyle == FontStyle.Bold || style.fontStyle == FontStyle.BoldAndItalic)
            {
                if (BoldFont != null) style.font = BoldFont;
                style.fontStyle = FontStyle.Normal;
            }
        }

        static bool ready;
        static float tailOverlap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ready = false; UsingArt = false; UsingPixelFont = false; K = 1; BoldFont = null;
            ArrowUp = ArrowDown = BubbleTail = StatusDot = SubmenuArrow = DividerTex = FoldTabTex = null;
            IconBook = IconPencil = IconTalk = null;
            IconClose = IconBack = IconCheck = IconCalendar = DayDot = Swatch = SwatchRing = null;
        }

        /// <summary>OnGUI 안에서만 부를 것</summary>
        public static void Ensure()
        {
            if (ready) return;
            ready = true;
            K = 1;

            Font font = null;
            try { font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Arial" }, 14); }
            catch (System.Exception) { font = null; }

            SystemFont = font;
            GUISkin skin = GUI.skin;
            Color text = new Color(0.92f, 0.93f, 0.96f, 1f);

            Window = new GUIStyle(skin.window);
            Window.font = font;
            Window.fontSize = 13;
            Window.fontStyle = FontStyle.Bold;
            Window.alignment = TextAnchor.UpperLeft;
            // 제목 글자 위치는 기본 스킨 값을 기준으로 살짝만 넓힌다 (제목과 내용이 겹치지 않게)
            int top = skin.window.padding.top;
            Window.padding = new RectOffset(12, 12, top + 8, 10);
            Window.contentOffset = new Vector2(4f, skin.window.contentOffset.y - 8f);
            Paint(Window, new Color(0.09f, 0.10f, 0.13f, 0.96f), text);
            Window.onNormal.background = Window.normal.background;
            Window.onNormal.textColor = text;

            Header = new GUIStyle(skin.label);
            Header.font = font;
            Header.fontSize = 12;
            Header.fontStyle = FontStyle.Bold;
            Header.normal.textColor = new Color(0.55f, 0.85f, 0.62f, 1f);

            Label = new GUIStyle(skin.label);
            Label.font = font;
            Label.fontSize = 13;
            Label.wordWrap = true;
            Label.richText = true;
            Label.normal.textColor = text;

            Small = new GUIStyle(Label);
            Small.fontSize = 11;
            Small.normal.textColor = new Color(0.68f, 0.71f, 0.78f, 1f);

            Button = new GUIStyle(skin.button);
            Button.font = font;
            Button.fontSize = 12;
            Button.fixedHeight = 28f;
            Paint(Button, new Color(0.20f, 0.22f, 0.28f, 1f), text);
            Button.hover.background = Solid(new Color(0.27f, 0.30f, 0.38f, 1f));
            Button.hover.textColor = text;
            Button.active.background = Solid(new Color(0.33f, 0.37f, 0.47f, 1f));
            Button.active.textColor = text;

            ButtonOn = new GUIStyle(Button);
            Paint(ButtonOn, new Color(0.22f, 0.50f, 0.32f, 1f), Color.white);
            ButtonOn.hover.background = Solid(new Color(0.26f, 0.58f, 0.37f, 1f));
            ButtonOn.hover.textColor = Color.white;

            Bubble = new GUIStyle(skin.box);
            Bubble.font = font;
            Bubble.fontSize = 13;
            Bubble.alignment = TextAnchor.MiddleCenter;
            Bubble.padding = new RectOffset(9, 9, 5, 5);
            Paint(Bubble, new Color(1f, 0.99f, 0.95f, 0.97f), new Color(0.15f, 0.14f, 0.12f, 1f));

            Tag = new GUIStyle(skin.box);
            Tag.font = font;
            Tag.fontSize = 11;
            Tag.alignment = TextAnchor.MiddleCenter;
            Tag.padding = new RectOffset(6, 6, 2, 2);
            Paint(Tag, new Color(0.08f, 0.09f, 0.12f, 0.85f), text);

            InputBox = new GUIStyle(skin.textField);
            InputBox.font = font;
            InputBox.fontSize = 13;
            InputBox.wordWrap = true;

            Tab = new GUIStyle(Button);

            // 메뉴 줄·말풍선 안쪽 (그림이 없을 때의 모양)
            MenuItem = new GUIStyle(Label) { wordWrap = false, alignment = TextAnchor.MiddleLeft, richText = false };
            MenuItem.padding = new RectOffset(0, 0, 0, 0);
            MenuItem.fontSize = 12;
            MenuItemOn = new GUIStyle(MenuItem);
            MenuItemOn.normal.textColor = Color.white;
            MenuHeader = new GUIStyle(Header) { alignment = TextAnchor.MiddleLeft };
            MenuHeader.padding = new RectOffset(0, 0, 0, 0);
            RowHover = new GUIStyle(skin.box);
            RowHover.normal.background = Solid(new Color(0.27f, 0.30f, 0.38f, 1f));
            RowOn = new GUIStyle(skin.box);
            RowOn.normal.background = Solid(new Color(0.22f, 0.50f, 0.32f, 1f));
            BubbleButton = new GUIStyle(Button) { fixedHeight = 0f };
            BubbleButtonOn = new GUIStyle(ButtonOn) { fixedHeight = 0f };
            BubbleText = new GUIStyle(Bubble) { wordWrap = false };
            BubbleText.normal.background = null;
            BubbleText.padding = new RectOffset(0, 0, 0, 0);
            TagText = new GUIStyle(Tag) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            TagText.normal.background = null;
            TagText.padding = new RectOffset(0, 0, 0, 0);

            // 12/13 그림이 없을 때의 모양 (그림이 있으면 ApplyArt가 바꿈)
            ButtonOff = new GUIStyle(Button);
            ButtonOff.normal.textColor = ButtonOff.hover.textColor = ButtonOff.active.textColor = new Color(0.6f, 0.6f, 0.62f, 1f);
            ButtonOff.hover.background = ButtonOff.active.background = ButtonOff.normal.background;
            Card = new GUIStyle(Bubble) { alignment = TextAnchor.UpperLeft };
            Chip = new GUIStyle(skin.box) { alignment = TextAnchor.MiddleCenter, font = font, fontSize = 11 };
            Chip.normal.background = Solid(Color.white);
            Chip.normal.textColor = new Color(0.24f, 0.15f, 0.10f, 1f);
            Chip.padding = new RectOffset(0, 0, 0, 0);
            DayToday = new GUIStyle(skin.box);

            UiArtSet art = UiArtSet.Current;
            if (art != null) ApplyArt(art);
            if (art != null && art.useFont && art.font != null) ApplyFont(art.font, art.boldFont);

            // 칸이 글자보다 작아도 글자가 잘리지 않게 (가운데 맞춤 그대로 넘쳐서 그림)
            GUIStyle[] noClip = { Button, ButtonOn, Bubble, Tag, Tab, BubbleButton, BubbleButtonOn, BubbleText, TagText, MenuItem, MenuItemOn, MenuHeader, ButtonOff, Chip };
            foreach (GUIStyle st in noClip) if (st != null) st.clipping = TextClipping.Overflow;
        }

        // ───────────── 에셋팀 UI 그림 (UI 2차) ─────────────
        static void ApplyArt(UiArtSet art)
        {
            bool half = UiArtSet.PixelScale == 1;          // 100%·125% 화면: 그림 1칸 = 1px
            K = half ? 1 : 2;
            Color ink = new Color(0.24f, 0.15f, 0.10f, 1f);     // 짙은 밤색 글자
            Color wood = new Color(0.56f, 0.30f, 0.15f, 1f);    // 묶음 머리글 (나무색)
            Color muted = new Color(0.47f, 0.37f, 0.30f, 1f);
            Color white = Color.white;
            int applied = 0;

            if (Skin(Window, art.Get("ui_panel"), half, ink))
            {
                applied++;
                Window.onNormal.background = Window.normal.background;
                Window.onNormal.textColor = ink;
                // 제목은 눈 장식 아래(위에서 12px), 내용은 34px부터. IMGUI 창 제목 = padding.top + contentOffset.y 자리
                Window.padding = new RectOffset(14 * K, 14 * K, 34 * K, 10 * K);
                Window.contentOffset = new Vector2(0f, -22f * K);
                // 흰·크림 창 위에 올라가는 글자들은 짙게
                Label.normal.textColor = ink;
                Small.normal.textColor = muted;
                Header.normal.textColor = wood;
                MenuItem.normal.textColor = ink;
                MenuHeader.normal.textColor = wood;
            }

            if (Skin(Button, art.Get("ui_button"), half, ink))
            {
                applied++;
                SkinState(Button.hover, art.Get("ui_button_hover"), half, ink);
                SkinState(Button.active, art.Get("ui_button_on"), half, white);
                Button.fixedHeight = 26f * K;
                Button.padding = new RectOffset(10 * K, 10 * K, 4 * K, 4 * K);
            }
            if (Skin(ButtonOn, art.Get("ui_button_on"), half, white))
            {
                applied++;
                SkinState(ButtonOn.hover, art.Get("ui_button_on"), half, white);
                SkinState(ButtonOn.active, art.Get("ui_button_on"), half, white);
                ButtonOn.fixedHeight = Button.fixedHeight;
                ButtonOn.padding = Button.padding;
            }
            if (Skin(Bubble, art.Get("ui_bubble"), half, ink))
            {
                applied++;
                Bubble.padding = new RectOffset(12 * K, 12 * K, 8 * K, 8 * K);
            }
            if (Skin(Tag, art.Get("ui_nameplate"), half, white))
            {
                applied++;
                Tag.padding = new RectOffset(8 * K, 8 * K, 0, 0);
                Tag.fixedHeight = 20f * K;
            }
            if (Skin(InputBox, art.Get("ui_input"), half, ink))
            {
                applied++;
                SkinState(InputBox.focused, art.Get("ui_input"), half, ink);
                SkinState(InputBox.hover, art.Get("ui_input"), half, ink);
                InputBox.padding = new RectOffset(8 * K, 8 * K, 5 * K, 5 * K);
            }
            Skin(RowHover, art.Get("ui_button_hover"), half, ink);
            Skin(RowOn, art.Get("ui_button_on"), half, white);

            BubbleButton = new GUIStyle(Button) { fixedHeight = 0f };
            BubbleButtonOn = new GUIStyle(ButtonOn) { fixedHeight = 0f };
            BubbleText = new GUIStyle(Bubble) { wordWrap = false };
            BubbleText.normal.background = null;
            BubbleText.padding = new RectOffset(0, 0, 0, 0);
            TagText = new GUIStyle(Tag) { alignment = TextAnchor.MiddleLeft, wordWrap = false, fixedHeight = 0f };
            TagText.normal.background = null;
            TagText.padding = new RectOffset(0, 0, 0, 0);
            MenuItemOn.normal.textColor = white;
            Tab = new GUIStyle(Button);

            // 접기 탭 조각은 줄이지 않고 원래(2배) 크기로 → 탭이 80×24 (배율 150% 이상이면 그리는 쪽에서 ×K)
            ArrowUp = Pick(art.Get("ui_fold_arrow_up"), false);
            ArrowDown = Pick(art.Get("ui_fold_arrow_down"), false);
            BubbleTail = Pick(art.Get("ui_bubble_tail"), half);
            StatusDot = Pick(art.Get("ui_status_dot"), false);
            SubmenuArrow = Pick(art.Get("ui_submenu_arrow"), half);
            DividerTex = Pick(art.Get("ui_divider"), half);
            FoldTabTex = Pick(art.Get("ui_fold_tab"), false);
            IconBook = Pick(art.Get("ui_menu_icon_book"), half);
            IconPencil = Pick(art.Get("ui_menu_icon_pencil"), half);
            IconTalk = Pick(art.Get("ui_menu_icon_talk"), half);

            // 12/13 팀 게시판·엘프 꾸미기 조각 (채영)
            ButtonOff = new GUIStyle(Button);
            Color offInk = new Color(150f / 255f, 140f / 255f, 136f / 255f, 1f);
            if (Skin(ButtonOff, art.Get("ui_button_off"), half, offInk))
            {
                SkinState(ButtonOff.hover, art.Get("ui_button_off"), half, offInk);
                SkinState(ButtonOff.active, art.Get("ui_button_off"), half, offInk);
            }
            Card = new GUIStyle(Bubble) { alignment = TextAnchor.UpperLeft };
            Skin(Card, art.Get("ui_card"), half, ink);
            Chip = new GUIStyle(Tag) { alignment = TextAnchor.MiddleCenter, fixedHeight = 0f };
            Chip.padding = new RectOffset(0, 0, 0, 0);
            Skin(Chip, art.Get("ui_chip"), half, ink);
            DayToday = new GUIStyle(GUIStyle.none);
            Skin(DayToday, art.Get("ui_day_today"), half, ink);
            IconClose = Pick(art.Get("ui_icon_close"), half);
            IconBack = Pick(art.Get("ui_icon_back"), half);
            IconCheck = Pick(art.Get("ui_icon_check"), half);
            IconCalendar = Pick(art.Get("ui_menu_icon_calendar"), half);
            DayDot = Pick(art.Get("ui_day_dot"), half);
            Swatch = Pick(art.Get("ui_swatch"), half);
            SwatchRing = Pick(art.Get("ui_swatch_ring"), half);
            MutedInk = new Color(0.59f, 0.55f, 0.53f, 1f);

            tailOverlap = half ? art.bubbleTailOverlap / 2f : art.bubbleTailOverlap;
            UsingArt = applied > 0;
        }

        // ───────────── 에셋팀 글꼴 (갈무리11, 12px × K) ─────────────
        static void ApplyFont(Font regular, Font bold)
        {
            int px = UiArtSet.FontPx * K;
            GUIStyle[] all = { Window, Label, Small, Button, ButtonOn, Bubble, Tag, Header, InputBox, Tab,
                MenuItem, MenuItemOn, MenuHeader, BubbleButton, BubbleButtonOn, BubbleText, TagText, ButtonOff, Card, Chip };
            foreach (GUIStyle st in all)
            {
                if (st == null) continue;
                st.font = regular;
                st.fontSize = px;
                st.fontStyle = FontStyle.Normal;
            }
            Font strong = bold != null ? bold : regular;
            BoldFont = strong;
            Header.font = strong;
            MenuHeader.font = strong;
            Window.font = strong;
            Crisp(regular);
            Crisp(bold);
            UsingPixelFont = true;
        }

        static void Crisp(Font f)
        {
            if (f != null && f.material != null && f.material.mainTexture != null) f.material.mainTexture.filterMode = FilterMode.Point;
        }

        static bool Skin(GUIStyle style, UiArtSet.Piece piece, bool half, Color textColor)
        {
            if (style == null || piece == null || piece.texture == null) return false;
            SkinState(style.normal, piece, half, textColor);
            int d = half ? 2 : 1;
            style.border = new RectOffset(piece.left / d, piece.right / d, piece.top / d, piece.bottom / d);
            return true;
        }

        static void SkinState(GUIStyleState state, UiArtSet.Piece piece, bool half, Color textColor)
        {
            if (state == null) return;
            if (piece != null && piece.texture != null) state.background = Pick(piece, half);
            state.textColor = textColor;
        }

        static Texture2D Pick(UiArtSet.Piece piece, bool half)
        {
            if (piece == null || piece.texture == null) return null;
            if (piece.texture.filterMode != FilterMode.Point) piece.texture.filterMode = FilterMode.Point;
            return half ? Half(piece.texture) : piece.texture;
        }

        // 2배 그림을 반으로 (점 하나 건너 하나). 읽기 허용이 꺼져 있으면 원래 그림 그대로
        static readonly Dictionary<Texture2D, Texture2D> halves = new Dictionary<Texture2D, Texture2D>();

        static Texture2D Half(Texture2D src)
        {
            Texture2D done;
            if (halves.TryGetValue(src, out done) && done != null) return done;
            if (!src.isReadable || src.width < 2 || src.height < 2) return src;
            int w = src.width / 2, h = src.height / 2;
            Color32[] from = src.GetPixels32();
            Color32[] to = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    to[y * w + x] = from[(y * 2) * src.width + x * 2];
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(to);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            halves[src] = t;
            return t;
        }

        // ───────────── 말풍선 ─────────────

        /// <summary>말풍선 꼬리가 몸통 아래로 튀어나오는 높이 (꼬리 그림이 없으면 0)</summary>
        public static float TailSpace { get { return BubbleTail != null ? Mathf.Max(0f, BubbleTail.height - tailOverlap) : 0f; } }

        /// <summary>몸통 자리: 꼬리 끝이 tailTip(대상 위 4px)에 오게. 몸통은 화면 끝에서 6px 안으로 밀고 꼬리는 그대로</summary>
        public static Rect BubbleBody(Vector2 tailTip, float w, float h)
        {
            float edge = 6f * K;
            float x = Mathf.Clamp(tailTip.x - w / 2f, edge, Mathf.Max(edge, Screen.width - w - edge));
            float y = Mathf.Clamp(tailTip.y - TailSpace - h, edge, Mathf.Max(edge, Screen.height - h - edge));
            return new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(w), Mathf.Round(h));
        }

        static void DrawTail(Rect body, float tipX)
        {
            if (BubbleTail == null) return;
            float w = BubbleTail.width, h = BubbleTail.height;
            float margin = 8f * K;
            float x = Mathf.Clamp(tipX - w / 2f, body.x + margin, Mathf.Max(body.x + margin, body.xMax - w - margin));
            GUI.DrawTexture(new Rect(Mathf.Round(x), body.yMax - tailOverlap, w, h), BubbleTail);
        }

        /// <summary>말풍선 + 꼬리(아래 가운데). 이미 자리를 정한 rect에 그린다</summary>
        public static void BubbleLabel(Rect r, string text)
        {
            GUI.Label(r, text, Bubble);
            DrawTail(r, r.center.x);
        }

        /// <summary>글자만 있는 말풍선. 꼬리 끝이 tailTip. 몸통 자리를 돌려준다</summary>
        public static Rect Say(Vector2 tailTip, string text)
        {
            Vector2 size = Bubble.CalcSize(new GUIContent(text));
            size.y = Mathf.Max(size.y, UsingArt ? 32f * K : size.y);
            Rect body = BubbleBody(tailTip, size.x, size.y);
            GUI.Label(body, text, Bubble);
            DrawTail(body, tailTip.x);
            return body;
        }

        /// <summary>버튼이 한 줄 붙은 질문 말풍선. 눌린 버튼 번호를 돌려준다 (없으면 -1). positive[i] = 하겠다는 답(초록)</summary>
        public static int Ask(Vector2 tailTip, string title, string[] buttons, bool[] positive, out Rect body)
        {
            float pad = 12f * K, gap = 6f * K, line = 16f * K, bh = 24f * K, v = 8f * K;
            float bw = 56f * K;
            for (int i = 0; i < buttons.Length; i++)
                bw = Mathf.Max(bw, BubbleText.CalcSize(new GUIContent(buttons[i])).x + 24f * K);
            float rowW = bw * buttons.Length + gap * Mathf.Max(0, buttons.Length - 1);
            float titleW = BubbleText.CalcSize(new GUIContent(title)).x;
            float w = Mathf.Max(rowW, titleW) + pad * 2f;
            float h = v + line + 6f * K + bh + v;                  // 8 + 16 + 6 + 24 + 8 = 62
            body = BubbleBody(tailTip, w, h);
            GUI.Box(body, GUIContent.none, Bubble);
            DrawTail(body, tailTip.x);
            GUI.Label(new Rect(body.x, body.y + v, body.width, line), title, BubbleText);

            int hit = -1;
            float x0 = Mathf.Round(body.x + (body.width - rowW) / 2f), y = body.y + v + line + 6f * K;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = positive != null && i < positive.Length && positive[i];
                if (GUI.Button(new Rect(x0 + i * (bw + gap), y, bw, bh), buttons[i], on ? BubbleButtonOn : BubbleButton)) hit = i;
            }
            return hit;
        }

        /// <summary>한 줄 입력이 붙은 질문 말풍선 ('어디까지 했어?'). Enter를 누르면 enter = true</summary>
        public static string AskText(Vector2 tailTip, string title, string text, string controlName, float minWidth,
            string placeholder, out bool enter, out Rect body)
        {
            float pad = 12f * K, line = 16f * K, bh = 26f * K, v = 8f * K;
            float titleW = BubbleText.CalcSize(new GUIContent(title)).x;
            float w = Mathf.Max(minWidth * K, titleW + pad * 2f);
            float h = v + line + 6f * K + bh + v;
            body = BubbleBody(tailTip, w, h);
            GUI.Box(body, GUIContent.none, Bubble);
            DrawTail(body, tailTip.x);
            GUI.Label(new Rect(body.x, body.y + v, body.width, line), title, BubbleText);

            Event e = Event.current;
            enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                    && GUI.GetNameOfFocusedControl() == controlName;
            Rect field = new Rect(body.x + pad, body.y + v + line + 6f * K, body.width - pad * 2f, bh);
            GUI.SetNextControlName(controlName);
            text = GUI.TextField(field, text ?? "", TeamLimits.MaxTextLength, InputBox);
            if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(Input.compositionString) && !string.IsNullOrEmpty(placeholder))
            {
                Color c = GUI.color;
                GUI.color = new Color(c.r, c.g, c.b, c.a * 0.45f);
                GUI.Label(new Rect(field.x + InputBox.padding.left, field.y, field.width, field.height), placeholder, MenuItem);
                GUI.color = c;
            }
            if (enter) e.Use();
            return text;
        }

        // ───────────── 이름표 ─────────────

        /// <summary>이름표: 아래 가운데가 bottomCenter. dot 색이 있으면 앞에 상태 점(5px + 간격 5px). 이름표 자리를 돌려준다</summary>
        public static Rect Nameplate(Vector2 bottomCenter, string text, Color? dot)
        {
            Vector2 ts = TagText.CalcSize(new GUIContent(text));
            float side = UsingArt ? 8f * K : 6f;
            float dotSize = 5f * K, dotGap = 5f * K;
            float h = UsingArt ? 20f * K : Mathf.Max(ts.y + 4f, 16f);
            float w = side + (dot.HasValue ? dotSize + dotGap : 0f) + ts.x + side;
            Rect r = new Rect(Mathf.Round(bottomCenter.x - w / 2f), Mathf.Round(bottomCenter.y - h), Mathf.Round(w), h);
            GUI.Box(r, GUIContent.none, Tag);
            float x = r.x + side;
            if (dot.HasValue)
            {
                Color c = GUI.color;
                GUI.color = dot.Value;
                GUI.DrawTexture(new Rect(x, Mathf.Round(r.y + (h - dotSize) / 2f), dotSize, dotSize), Texture2D.whiteTexture);
                GUI.color = c;
                x += dotSize + dotGap;
            }
            GUI.Label(new Rect(x, r.y, ts.x + 2f, h), text, TagText);
            return r;
        }

        /// <summary>상태 점 색: 불이 켜진 상태는 집 불빛 색, 자리 비움(꺼짐)은 회색</summary>
        public static Color StatusColor(string statusCode)
        {
            StatusStyle s = StatusStyle.Get(statusCode);
            return s.HasLight ? s.Light : new Color(0.62f, 0.64f, 0.70f, 1f);
        }

        // ───────────── 메뉴 조각 ─────────────

        /// <summary>메뉴 묶음 사이 점선 (그림이 없으면 얇은 선)</summary>
        public static void Divider(Rect r)
        {
            if (DividerTex == null)
            {
                Color c = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(r.x, Mathf.Round(r.center.y), r.width, 1f), Texture2D.whiteTexture);
                GUI.color = c;
                return;
            }
            float tw = DividerTex.width, th = DividerTex.height;
            float y = Mathf.Round(r.center.y - th / 2f);
            for (float x = r.x; x + tw <= r.xMax + 0.5f; x += tw) GUI.DrawTexture(new Rect(x, y, tw, th), DividerTex);
        }

        static void Paint(GUIStyle style, Color bg, Color fg)
        {
            style.normal.background = Solid(bg);
            style.normal.textColor = fg;
        }

        public static Texture2D Solid(Color c)
        {
            Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }
    }
}
