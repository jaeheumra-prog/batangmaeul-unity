// ─────────────────────────────────────────────────────────────
// VillageLogin.cs  —  로그인 · 마을 고르기 화면 (12/15 지연 시안으로 바꿈)
//
//  · 화면은 시안(2560×1440, 그림 1칸 = 2px) 좌표 그대로 그린다 → GUI.matrix로 창 크기에 맞춤
//    1280×720 창이면 딱 0.5배라 픽셀이 깨지지 않는다 (0.5 · 1 · 2배처럼 똑 떨어지는 배율만 씀)
//  · 배경: 마을 밤 풍경 그림 한 장(login_bg, 시안 도구로 만든 것). 마을에 들어간 뒤 다시 로그인할 때는 바탕화면 위에 창만
//  · 흰 패널 + 남색 탭 "옆집 엘프" + 오른쪽 위 모서리에 앉은 엘프
//  · 글꼴 갈무리11 (12/15 지연 수정: Neo둥근모 → 갈무리11). 24px(12px의 2배), 탭 제목·라벨·버튼은 Bold, 탭 제목만 Bold 48px
//  · 로그인: 아이디·비밀번호 칸(입력 중이면 보라 테두리), [가입하고 로그인](흰색) [로그인](노랑), 틀리면 빨간 한 줄. Enter = 로그인
//  · 마을 고르기: 내 마을(3개까지 보이고 더 있으면 휠로) + 내가 만든 마을엔 [코드 복사] / 초대 코드로 참가 / 새 마을 만들기(집 수 슬라이더)
//  · 그림: Resources/Login (login_*.png). 글꼴: 앱과 같은 갈무리11 (UiArtSet). 그림이 없어도 글자는 나온다
//  · 업데이트 안내(시안: "새 버전이 나왔어요" + 0.1.8 → 0.1.9 이름표) · 관리자 배포 창도 같은 모양으로
// ─────────────────────────────────────────────────────────────
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BatangMaeul.Shared;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BatangMaeul
{
    public class VillageLogin : MonoBehaviour
    {
        readonly VillageApi api = new VillageApi();
        Action<ServerTeamLink> enter;
        string username = "", password = "", villageName = "", invite = "", message = "";
        bool messageIsError;
        int size = 5;
        JArray teams;
        bool busy, expired, entered;
        Vector2 villageScroll;
        ServerTeamLink link;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        WindowsUpdate update;
        float downloadProgress;
        bool downloading;
        string updateError = "";
        public bool CanPublish { get; private set; }
        bool releasePanel;
        JToken release;
        float nextReleasePoll;
        const string ReleasePath = "/admin/windows-release";
        const int MinHouses = 2, MaxHouses = 6;

        public void Init(Action<ServerTeamLink> start)
        {
            enter = start;
            username = PlayerPrefs.GetString("village.user", "");
            api.LoginExpired += () => { expired = true; CanPublish = false; releasePanel = false; focusPending = true; };
#if !ELF_MEETING_LAB
            if (!Application.isEditor) CheckForUpdate();
#endif
        }

        async void CheckForUpdate()
        {
            try { update = await WindowsUpdate.Check(Application.version, lifetime.Token); }
            catch (Exception ex) { Debug.LogWarning("업데이트 확인을 건너뜁니다. " + ex.GetType().Name); }
        }

        void OnDestroy()
        {
            lifetime.Cancel();
            lifetime.Dispose();
            Font.textureRebuilt -= OnFontRebuilt;
        }

        async void InstallUpdate()
        {
            if (downloading || update == null) return;
            downloading = true;
            updateError = "";
            downloadProgress = 0;
            var token = lifetime.Token;
            try
            {
                string cache = Path.Combine(Application.temporaryCachePath, "Updates");
                string file = await update.Download(cache, new Progress<float>(v => downloadProgress = v), token);
                token.ThrowIfCancellationRequested();
                var installer = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                    FileName = file, UseShellExecute = true, WorkingDirectory = cache
                });
                if (installer == null) throw new IOException("설치 프로그램을 열 수 없습니다.");
                installer.Dispose();
                Application.Quit();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("업데이트 설치 중단: " + ex.GetType().Name);
                updateError = "설치를 시작하지 못했어요. 다시 시도하거나 현재 버전을 사용해 주세요.";
                downloading = false;
            }
        }

        async void Run(Func<Task> action)
        {
            if (busy) return;
            busy = true;
            message = "";
            messageIsError = false;
            try { await action(); }
            catch (Exception e) { Fail(e.Message); }
            finally { busy = false; }
        }

        void Fail(string text) { message = text ?? ""; messageIsError = true; }
        void Info(string text) { message = text ?? ""; messageIsError = false; }

        async Task Login(bool signup)
        {
            var credentials = new { username = username.Trim(), password };
            if (credentials.username.Length == 0 || string.IsNullOrEmpty(password))
            {
                Fail(credentials.username.Length == 0
                    ? (string.IsNullOrEmpty(password) ? "아이디와 비밀번호를 입력해 주세요." : "아이디를 입력해 주세요.")
                    : "비밀번호를 입력해 주세요.");
                return;
            }
            // 12/15 아이디 = 마을 이름표에 뜨는 이름 → 가입할 때 8글자까지 (쪽지·택배 이름 칸을 넘지 않게)
            if (signup && credentials.username.Length > TeamText.MaxNameLength)
            {
                Fail("아이디는 " + TeamText.MaxNameLength + "글자까지 쓸 수 있어요.");
                return;
            }
            if (signup) await api.Json("POST", "/auth/register", credentials);
            var auth = await api.Json("POST", "/auth/login", new { credentials.username, credentials.password, renewable = true });
            api.SetSession(auth);
            CanPublish = (bool?)auth["is_admin"] == true;
            password = "";
            expired = false;
            PlayerPrefs.SetString("village.user", credentials.username);
            if (!entered) teams = (JArray)await api.Json("GET", "/teams");
        }

        async Task Enter(int id, string code)
        {
            if (!link) link = gameObject.AddComponent<ServerTeamLink>();
            await link.Connect(api, id, code);
            if (!string.IsNullOrEmpty(code)) GUIUtility.systemCopyBuffer = code;
            entered = true;
            enter(link);
        }

        public void OpenReleasePanel()
        {
            if (!CanPublish || busy) return;
            releasePanel = true;
            release = null;
            Run(() => ReadRelease("GET"));
        }

        async Task ReadRelease(string method)
        {
            try { release = await api.Json(method, ReleasePath); }
            finally { nextReleasePoll = Time.realtimeSinceStartup + 5; }
        }

        bool ReleasePending { get { return (string)release?["status"] == "queued" || (string)release?["status"] == "building"; } }

        void Update()
        {
            if (releasePanel && !busy && !expired && ReleasePending && Time.realtimeSinceStartup >= nextReleasePoll)
                Run(() => ReadRelease("GET"));
        }

        // ═════════════ 화면 (시안 좌표 2560×1440) ═════════════

        const float DW = 2560f, DH = 1440f;      // 시안 캔버스
        const float PW = 880f;                   // 패널 폭
        const float RowH = 56f, RowStep = 68f;   // 버튼·입력칸 높이, 마을 줄 간격
        const string UserField = "LoginUser", PassField = "LoginPass";

        static readonly Color Navy = new Color32(42, 36, 80, 255);
        static readonly Color Hint = new Color32(128, 122, 158, 255);
        static readonly Color ErrorInk = new Color32(200, 64, 72, 255);
        static readonly Color HoverInk = new Color32(106, 76, 150, 255);
        static readonly Color GoldInk = new Color32(96, 58, 8, 255);

        bool focusPending = true;
        Font font, bold;
        Texture2D bg, elf, knob;
        GUIStyle panelStyle, tabStyle, tabText, text, textRight, hint, hintCenter, hintWrap, errorText, errorWrap,
                 button, buttonLeft, buttonOn, input, divider, track, fill, nametag, nametagText;
        bool stylesReady;

        static Texture2D Tex(string name) { return Resources.Load<Texture2D>("Login/" + name); }

        static GUIStyle Nine(Texture2D t, int left, int right, int top, int bottom)
        {
            GUIStyle s = new GUIStyle();
            s.normal.background = t;
            s.border = new RectOffset(left, right, top, bottom);
            return s;
        }

        /// <summary>글자 모양: 갈무리11 24px (strong = Bold), size는 12의 배수만 (픽셀이 안 뭉개지게)</summary>
        GUIStyle Ink(Color color, TextAnchor anchor, bool wrap, bool strong = false, int size = 24)
        {
            GUIStyle s = new GUIStyle();
            s.font = strong ? bold : font;
            s.fontSize = size;
            s.alignment = anchor;
            s.wordWrap = wrap;
            s.richText = false;
            s.clipping = wrap ? TextClipping.Clip : TextClipping.Overflow;
            s.normal.textColor = color;
            return s;
        }

        void Styles()
        {
            if (stylesReady) return;
            stylesReady = true;
            UiArtSet art = UiArtSet.Current;
            font = art != null ? art.font : null;
            bold = art != null && art.boldFont != null ? art.boldFont : font;
            if (font != null) { Font.textureRebuilt += OnFontRebuilt; Crisp(font); Crisp(bold); }
            bg = Tex("login_bg");
            elf = Tex("login_elf");
            knob = Tex("login_slider_knob");

            panelStyle = Nine(Tex("login_panel"), 16, 16, 16, 16);
            tabStyle = Nine(Tex("login_tab"), 12, 12, 12, 0);
            tabText = Ink(Color.white, TextAnchor.MiddleCenter, false, true, 48);
            text = Ink(Navy, TextAnchor.MiddleLeft, false, true);
            textRight = Ink(Navy, TextAnchor.MiddleRight, false, true);
            hint = Ink(Hint, TextAnchor.MiddleLeft, false);
            hintCenter = Ink(Hint, TextAnchor.MiddleCenter, false);
            hintWrap = Ink(Hint, TextAnchor.UpperLeft, true);
            errorText = Ink(ErrorInk, TextAnchor.MiddleLeft, false);
            errorWrap = Ink(ErrorInk, TextAnchor.UpperLeft, true);

            button = Ink(Navy, TextAnchor.MiddleCenter, false, true);
            button.normal.background = Tex("login_button");
            button.hover.background = button.active.background = button.focused.background = Tex("login_button_hover");
            button.hover.textColor = button.active.textColor = button.focused.textColor = HoverInk;
            button.border = new RectOffset(12, 12, 12, 12);
            button.contentOffset = new Vector2(0f, -2f);
            buttonLeft = new GUIStyle(button) { alignment = TextAnchor.MiddleLeft };
            buttonLeft.padding = new RectOffset(24, 24, 0, 0);
            buttonOn = new GUIStyle(button);
            buttonOn.normal.background = buttonOn.hover.background = buttonOn.active.background = buttonOn.focused.background = Tex("login_button_on");
            buttonOn.normal.textColor = buttonOn.hover.textColor = buttonOn.active.textColor = buttonOn.focused.textColor = GoldInk;

            input = Ink(Navy, TextAnchor.MiddleLeft, false);
            input.normal.background = input.hover.background = Tex("login_input");
            input.focused.background = input.onFocused.background = Tex("login_input_focus");
            input.hover.textColor = input.focused.textColor = input.onFocused.textColor = Navy;
            input.border = new RectOffset(12, 12, 12, 12);
            input.padding = new RectOffset(20, 20, 0, 0);
            input.clipping = TextClipping.Clip;

            divider = Nine(Tex("login_divider"), 2, 2, 0, 0);
            nametag = Nine(Tex("login_nametag"), 12, 12, 12, 12);
            nametagText = Ink(Color.white, TextAnchor.MiddleCenter, false);
            track = Nine(Tex("login_slider_track"), 8, 8, 8, 8);
            fill = Nine(Tex("login_slider_fill"), 4, 4, 8, 8);
        }

        void OnFontRebuilt(Font f) { if (f == font || f == bold) Crisp(f); }

        static void Crisp(Font f)
        {
            if (f != null && f.material != null && f.material.mainTexture != null) f.material.mainTexture.filterMode = FilterMode.Point;
        }

        /// <summary>시안 → 화면 배율. 픽셀이 안 깨지게 0.5 · 1 · 2처럼 똑 떨어지는 값만 (창이 아주 작으면 그대로 줄임)</summary>
        static float DesignScale()
        {
            float b = Mathf.Min(Screen.width / DW, Screen.height / DH);
            if (b >= 1f) return Mathf.Floor(b);
            return b >= 0.5f ? 0.5f : b;
        }

        void OnGUI()
        {
            bool showUpdate = update != null && !busy;
            if (!showUpdate && entered && !expired && !releasePanel) return;
            Styles();
            if (releasePanel) GUI.depth = -50;

            // 처음 로그인·마을 고르기: 창 전체에 마을 밤 풍경. 마을에 들어간 뒤(다시 로그인·관리자 창)는 바탕화면 위에 창만
            if (!entered && bg != null) GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), bg, ScaleMode.ScaleAndCrop);

            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldCursor = GUI.skin.settings.cursorColor;
            Color oldSelection = GUI.skin.settings.selectionColor;
            float s = DesignScale();
            float ox = Mathf.Round((Screen.width - DW * s) / 2f), oy = Mathf.Round((Screen.height - DH * s) / 2f);
            GUI.matrix = oldMatrix * Matrix4x4.TRS(new Vector3(ox, oy, 0f), Quaternion.identity, new Vector3(s, s, 1f));
            GUI.skin.settings.cursorColor = HoverInk;
            GUI.skin.settings.selectionColor = new Color(0.85f, 0.78f, 0.95f, 1f);
            try
            {
                if (showUpdate) DrawUpdate();
                else if (releasePanel) DrawRelease();
                else if (teams == null || expired) DrawLogin();
                else DrawVillages();
            }
            finally
            {
                GUI.enabled = true;
                GUI.matrix = oldMatrix;
                GUI.skin.settings.cursorColor = oldCursor;
                GUI.skin.settings.selectionColor = oldSelection;
            }
        }

        // ───────────── 공통 조각 ─────────────

        /// <summary>흰 패널 + 남색 탭 제목 + 모서리에 앉은 엘프. 안쪽 칸(좌우 56, 위 48 띄움)을 돌려줌</summary>
        Rect Panel(float top, float height, string title)
        {
            float x = (DW - PW) / 2f;
            GUI.Box(new Rect(x, top, PW, height), GUIContent.none, panelStyle);
            Rect tab = new Rect((DW - 360f) / 2f, top - 72f + 4f, 360f, 72f);
            GUI.Box(tab, GUIContent.none, tabStyle);
            GUI.Label(new Rect(tab.x, tab.y - 2f, tab.width, tab.height), title, tabText);
            if (elf != null) GUI.DrawTexture(new Rect(x + PW - 150f, top - 128f + 20f, 128f, 128f), elf);
            return new Rect(x + 56f, top + 48f, PW - 112f, height - 48f);
        }

        /// <summary>묶음 머리글: 굵은 글자 + 옆에 흐린 설명 (시안: 4px 내려서, 사이 12)</summary>
        void Heading(float x, float y, string title, string sub)
        {
            float w = text.CalcSize(new GUIContent(title)).x;
            GUI.Label(new Rect(x, y + 4f, w + 4f, 40f), title, text);
            if (!string.IsNullOrEmpty(sub)) GUI.Label(new Rect(x + w + 12f, y + 4f, 600f, 40f), sub, hint);
        }

        string Field(Rect r, string name, string value, int max, string placeholder, bool secret = false)
        {
            GUI.SetNextControlName(name);
            string v = secret ? GUI.PasswordField(r, value ?? "", '•', max, input) : GUI.TextField(r, value ?? "", max, input);
            if (string.IsNullOrEmpty(v) && !string.IsNullOrEmpty(placeholder) && GUI.GetNameOfFocusedControl() != name)
                GUI.Label(new Rect(r.x + 20f, r.y - 2f, r.width - 40f, r.height), placeholder, hint);
            return v;
        }

        bool Button(Rect r, string label, bool primary = false, bool left = false)
        {
            return GUI.Button(r, label, primary ? buttonOn : left ? buttonLeft : button);
        }

        void Divider(float x, float y, float w)
        {
            GUI.Box(new Rect(x, y, w, 4f), GUIContent.none, divider);
        }

        /// <summary>연결 중… / 안내(흐림) / 오류(빨강) 한 줄</summary>
        void StatusLine(Rect r)
        {
            if (busy) GUI.Label(r, "연결 중…", hint);
            else if (message.Length > 0) GUI.Label(r, message, messageIsError ? errorText : hint);
        }

        /// <summary>집 수 슬라이더: 홈 + 노란 채움 + 손잡이. 눌러서 끌면 바뀜 (정수 칸)</summary>
        int Slider(Rect bar, int value, int min, int max)
        {
            float t = (value - min) / (float)(max - min);
            float fw = Mathf.Max(16f, Mathf.Floor((bar.width - 4f) * t / 2f) * 2f);
            GUI.Box(bar, GUIContent.none, track);
            GUI.Box(new Rect(bar.x + 2f, bar.y, fw, bar.height), GUIContent.none, fill);
            if (knob != null) GUI.DrawTexture(new Rect(bar.x + 2f + fw - 13f, bar.y + 12f - 17f, 26f, 34f), knob);

            Rect hit = new Rect(bar.x - 16f, bar.y - 16f, bar.width + 32f, bar.height + 32f);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (GUI.enabled && e.button == 0 && hit.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        value = SliderValue(bar, e.mousePosition.x, min, max);
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) { value = SliderValue(bar, e.mousePosition.x, min, max); e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                    break;
            }
            return value;
        }

        static int SliderValue(Rect bar, float mouseX, int min, int max)
        {
            float t = Mathf.Clamp01((mouseX - bar.x - 2f) / Mathf.Max(1f, bar.width - 4f));
            return Mathf.Clamp(Mathf.RoundToInt(min + t * (max - min)), min, max);
        }

        bool EnterPressed()
        {
            Event e = Event.current;
            return e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
        }

        // ───────────── 로그인 ─────────────

        void DrawLogin()
        {
            Rect c = Panel(330f, 520f, "옆집 엘프");
            float x = c.x, w = c.width, y = c.y;
            GUI.Label(new Rect(x, y - 4f, w, 40f), expired ? "다시 로그인해 주세요" : "바탕화면 마을에 들어가기", hintCenter);
            y += 64f;
            Heading(x, y, "아이디", expired ? "" : "새로 가입할 때는 " + TeamText.MaxNameLength + "글자까지");
            y += 44f;
            GUI.enabled = !busy && !expired;
            username = Field(new Rect(x, y, w, RowH), UserField, username, 50, "");
            y += 80f;
            GUI.enabled = !busy;
            Heading(x, y, "비밀번호", "");
            y += 44f;
            password = Field(new Rect(x, y, w, RowH), PassField, password, 64, "", true);
            y += 72f;
            StatusLine(new Rect(x, y - 4f, w, 40f));
            y += 48f;

            // 처음 한 번: 아이디가 비었으면 아이디 칸, 있으면 비밀번호 칸에 글자 커서
            if (focusPending && Event.current.type == EventType.Repaint)
            {
                focusPending = false;
                GUI.FocusControl(username.Length == 0 && !expired ? UserField : PassField);
            }

            float bw = Mathf.Floor((w - 16f) / 4f) * 2f;
            if (expired)
            {
                if (Button(new Rect(x, y, w, RowH), "로그인", true)) Run(() => Login(false));
            }
            else
            {
                if (Button(new Rect(x, y, bw, RowH), "가입하고 로그인")) Run(() => Login(true));
                if (Button(new Rect(x + w - bw, y, bw, RowH), "로그인", true)) Run(() => Login(false));
            }
            if (!busy && EnterPressed())
            {
                Event.current.Use();
                Run(() => Login(false));
            }
        }

        // ───────────── 마을 고르기 ─────────────

        void DrawVillages()
        {
            int count = teams.Count;
            int shown = Mathf.Clamp(count, 1, 3);
            float rowsH = shown * RowStep;
            bool status = busy || message.Length > 0;
            float height = 816f - 3f * RowStep + rowsH + (status ? 48f : 0f);
            float top = Mathf.Max(96f, Mathf.Round(236f + (816f - height) / 2f));
            Rect c = Panel(top, height, "옆집 엘프");
            float x = c.x, w = c.width, y = c.y;
            GUI.enabled = !busy;

            // 내 마을 (+ 관리자 버튼 / 4개 이상이면 휠 안내)
            Heading(x, y, "내 마을", "눌러서 들어가기");
            if (CanPublish)
            {
                if (Button(new Rect(x + w - 160f, y - 6f, 160f, 48f), "관리자")) { OpenReleasePanel(); return; }
            }
            else if (count > 3) GUI.Label(new Rect(x, y, w, 40f), "휠로 더 보기 · " + count + "개", MiddleRightHint);
            y += 52f;

            Rect area = new Rect(x, y, w, rowsH);
            if (count == 0)
                GUI.Label(new Rect(x, y, w, RowH), "아직 마을이 없어요 · 아래에서 참가하거나 만들어요", hint);
            else if (count > 3)
            {
                villageScroll = GUI.BeginScrollView(area, villageScroll, new Rect(0f, 0f, w, count * RowStep - (RowStep - RowH)), GUIStyle.none, GUIStyle.none);
                DrawVillageRows(w);
                GUI.EndScrollView();
            }
            else
            {
                GUI.BeginGroup(area);
                DrawVillageRows(w);
                GUI.EndGroup();
            }
            y += rowsH + 8f;
            Divider(x, y, w);
            y += 28f;

            // 초대 코드로 참가
            Heading(x, y, "초대 코드로 참가", "");
            y += 48f;
            invite = Field(new Rect(x, y, w - 176f, RowH), "LoginInvite", invite, 24, "받은 초대 코드 붙여넣기");
            if (Button(new Rect(x + w - 160f, y, 160f, RowH), "참가"))
            {
                string code = invite.Trim();
                if (code.Length == 0) Fail("받은 초대 코드를 붙여 넣어 주세요.");
                else Run(async () => {
                    var row = await api.Json("POST", "/teams/join", new { invite_code = code });
                    await Enter((int)row["team_id"], code);
                });
            }
            y += 84f;
            Divider(x, y, w);
            y += 28f;

            // 새 마을 만들기
            Heading(x, y, "새 마을 만들기", "");
            y += 52f;
            villageName = Field(new Rect(x, y, w, RowH), "LoginVillage", villageName, 50, "마을 이름");
            y += 84f;
            GUI.Label(new Rect(x, y, 120f, 40f), "집 수", text);
            size = Slider(new Rect(x + 120f, y + 8f, w - 200f, 24f), Mathf.Clamp(size, MinHouses, MaxHouses), MinHouses, MaxHouses);
            GUI.Label(new Rect(x, y, w, 40f), size + "채", textRight);
            y += 72f;
            if (Button(new Rect(x, y, w, RowH), "마을 만들기 · 초대 코드 복사", true))
            {
                string name = villageName.Trim();
                int houses = size;
                if (name.Length == 0) Fail("마을 이름을 적어 주세요.");
                else Run(async () => {
                    var row = await api.Json("POST", "/teams", new { team_name = name, size = houses });
                    await Enter((int)row["team_id"], (string)row["invite_code"]);
                });
            }
            y += RowH + 16f;
            if (status) StatusLine(new Rect(x, y, w, 40f));
        }

        GUIStyle middleRightHint;
        GUIStyle MiddleRightHint
        {
            get
            {
                if (middleRightHint == null) middleRightHint = Ink(Hint, TextAnchor.MiddleRight, false);
                return middleRightHint;
            }
        }

        /// <summary>마을 한 줄 = 넓은 [마을 이름](들어가기) + 내가 만든 마을이면 [코드 복사](초대 코드 새로 받아 복사)</summary>
        void DrawVillageRows(float w)
        {
            const float copyW = 196f;
            for (int i = 0; i < teams.Count; i++)
            {
                JToken team = teams[i];
                int id = (int)team["team_id"];
                bool owner = (bool?)team["is_owner"] == true;
                float y = i * RowStep;
                if (Button(new Rect(0f, y, owner ? w - copyW - 16f : w, RowH), (string)team["team_name"], false, true))
                    Run(() => Enter(id, ""));
                if (owner && Button(new Rect(w - copyW, y, copyW, RowH), "코드 복사"))
                    Run(async () => {
                        var row = await api.Json("POST", "/teams/" + id + "/invite");
                        GUIUtility.systemCopyBuffer = (string)row["invite_code"];
                        Info("새 초대 코드를 복사했어요. 팀원에게 붙여 넣어 주세요.");
                    });
            }
        }

        // ───────────── 업데이트 안내 ─────────────

        /// <summary>시안 mock_update: 굵게 "새 버전이 나왔어요" + 오른쪽 남색 이름표 "0.1.8 → 0.1.9" / 설명 한 줄 / [나중에] [업데이트]</summary>
        void DrawUpdate()
        {
            bool error = updateError.Length > 0;
            Rect c = Panel(500f, error ? 328f : 280f, "옆집 엘프");
            float x = c.x, w = c.width, y = c.y;
            GUI.Label(new Rect(x, y + 4f, w, 40f), "새 버전이 나왔어요", text);
            string chip = Application.version + " → " + update.VersionText;
            float cw = Mathf.Floor(nametagText.CalcSize(new GUIContent(chip)).x / 2f) * 2f + 40f;
            GUI.Box(new Rect(x + w - cw, y, cw, 40f), GUIContent.none, nametag);
            GUI.Label(new Rect(x + w - cw, y - 2f, cw, 40f), chip, nametagText);
            y += 64f;
            string sub = downloading ? "설치 파일 받는 중 · " + Mathf.RoundToInt(downloadProgress * 100) + "%"
                                     : "업데이트하면 앱이 닫히고 설치 화면이 열려요.";
            GUI.Label(new Rect(x, y - 6f, w, 40f), sub, hint);
            y += 60f;
            if (error) { GUI.Label(new Rect(x, y - 14f, w, 40f), updateError, errorText); y += 48f; }
            float bw = Mathf.Floor((w - 16f) / 4f) * 2f;
            GUI.enabled = !downloading;
            if (Button(new Rect(x, y, bw, RowH), "나중에")) update = null;
            if (Button(new Rect(x + w - bw, y, bw, RowH), "업데이트", true)) InstallUpdate();
            GUI.enabled = true;
        }

        // ───────────── 관리자 · GitHub 업데이트 배포 ─────────────

        static string ReleaseText(string status, string version, string detail)
        {
            switch (status)
            {
                case "queued": return "빌드 PC 대기 중";
                case "building": return "빌드 및 패키징 중 " + version;
                case "published": return "배포 완료 " + version;
                case "unchanged": return "이미 최신 버전입니다. " + version;
                case "failed": return "배포 실패 · " + detail;
                case "idle": return "배포 요청 없음";
                default: return "상태 확인 중";
            }
        }

        void DrawRelease()
        {
            string version = (string)release?["version"];
            string status = (string)release?["status"];
            string commit = (string)release?["source_commit"];
            bool canCheck = status == "published" || status == "unchanged";
            Rect c = Panel(300f, 620f, "관리자");
            float x = c.x, w = c.width, y = c.y;
            Heading(x, y, "GitHub 업데이트 배포", "");
            y += 52f;
            GUI.Label(new Rect(x, y, w, 80f), "main의 최신 커밋을 Windows 앱으로 빌드해 팀원에게 배포합니다.", hintWrap);
            y += 88f;
            GUI.Label(new Rect(x, y, w, 40f), ReleaseText(status, version, (string)release?["detail"]), text);
            y += 48f;
            if (commit != null && commit.Length == 40) GUI.Label(new Rect(x, y, w, 40f), "커밋 " + commit.Substring(0, 8), hint);
            y += 56f;

            float bw = Mathf.Floor((w - 16f) / 4f) * 2f;
            GUI.enabled = !busy && release != null && !ReleasePending;
            if (Button(new Rect(x, y, w, RowH), "main 업데이트 배포", true)) Run(() => ReadRelease("POST"));
            y += RowStep;
            GUI.enabled = !busy;
            if (Button(new Rect(x, y, bw, RowH), "상태 새로고침")) Run(() => ReadRelease("GET"));
            if (canCheck && Button(new Rect(x + w - bw, y, bw, RowH), "이 PC 업데이트 확인"))
                Run(async () => {
                    update = await WindowsUpdate.Check(Application.version, lifetime.Token);
                    if (update == null) Info("설치된 앱이 최신 버전이에요.");
                });
            y += RowStep;
            if (Button(new Rect(x, y, w, RowH), "닫기")) { releasePanel = false; message = ""; }
            y += RowH + 12f;
            StatusLine(new Rect(x, y, w, 40f));
        }
    }
}
