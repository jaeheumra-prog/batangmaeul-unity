// ─────────────────────────────────────────────────────────────
// ElfMenu.cs  —  엘프 메뉴와 질문 말풍선 (UI 2차, 채영 디자인)
//
//  오른쪽 클릭 메뉴 (묶음 머리글 + 아이콘 + 하위 메뉴)
//   [컴퓨터 밖에서 할 일]  (책) 독서 ▶ / (연필) 오프라인 작업 ▶ / (말풍선) 대면 회의 ▶  → 30분 · 1시간 · 2시간
//   [과제 모드]           켜짐(초록) 또는 꺼짐 / 막을 앱 고르기…
//   [자동 상태]           작업 앱 고르기…
//   [엘프]               꾸미기… / 크기 ▶ 작게·보통·크게 / 숨기기 / 컴퓨터 켜면 같이 켜기(켜져 있으면 초록)
//                        (12/13: 꾸미기 = 엘프 종류·색 고르는 창, 처음 켤 때도 한 번 뜸. 크기 = 마을·엘프·문·접기 탭 크기)
//   ([시험]              에디터·시험 패널이 켜져 있을 때만: 시험 패널, 가짜 파일 놓기)
//   앱 끄기 → "정말 끌까?" [응][아니]
//   마우스 올림 = ui_button_hover(노랑), 켜진 항목 = ui_button_on(초록). 줄 26px, 머리글 20px, 구분선 8px
//
//  왼쪽 클릭: "지금 뭐 하러 가?" [독서 30분] [오프라인 작업] [대면 회의]
//  저절로 뜨는 말풍선 (ElfQuestion)
//   · 컴퓨터 밖 상태가 끝나고 엘프가 나오면 "어디까지 했어?" 입력 한 줄
//   · 처음 켰을 때 "컴퓨터 켜면 나도 같이 켜질까?" [응][아니] (빌드에서만)
//  닫기: 바깥을 누르거나(앱이 포커스를 잃음) Esc, 메뉴는 20초 동안 안 만져도 닫힘
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul
{
    public class ElfMenu : MonoBehaviour
    {
        public ElfController elf;
        public DesktopElf desktopElf;
        public MyStatusLink status;
        public FocusGuard guard;
        public WorkDetector work;
        public Behaviour debugPanel;

        [Tooltip("메뉴를 안 만지면 이 시간(초) 뒤 닫힘")]
        public float autoCloseSeconds = 20f;

        enum Page { None, Menu, Apps, WorkApps }
        enum Kind { Header, Item, Divider }

        struct Row
        {
            public Kind kind;
            public string label, action;
            public Texture2D icon;
            public bool sub, on, muted;
        }

        const int WindowId = 40321;
        static readonly int[] Minutes = { 30, 60, 120 };
        static readonly HashSet<string> SystemApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "ApplicationFrameHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost",
            "SearchApp", "TextInputHost", "SystemSettings", "LockApp", "Taskmgr", "dwm"
        };

        Page page;
        float lastTouch;
        bool subscribed;
        VillageLogin login;
        Vector2 scroll, lastMouse;
        Rect listRect = new Rect(0f, 0f, 300f, 10f);
        readonly List<string> apps = new List<string>(24);
        readonly List<Row> rows = new List<Row>(20);
        readonly List<Rect> rowRects = new List<Rect>(20);
        int subRow = -1;            // 하위 메뉴가 열린 줄
        Rect menuRect, subRect;

        bool Testing { get { return Application.isEditor || Debug.isDebugBuild || (debugPanel != null && debugPanel.enabled); } }

        void Start()
        {
            login = GetComponent<VillageLogin>();
            if (elf != null) { elf.RightClicked += OnRightClick; elf.Clicked += OnLeftClick; subscribed = true; }
        }

        void OnDestroy()
        {
            if (subscribed && elf != null) { elf.RightClicked -= OnRightClick; elf.Clicked -= OnLeftClick; }
        }

        // ───────────── 열고 닫기 ─────────────

        bool ElfFree { get { return desktopElf == null || desktopElf.CanTalk; } }

        void OnRightClick()
        {
            if (page != Page.None) { Close(); return; }
            if (!ElfFree) { ElfSpeech.Say("지금은 바빠! 조금 있다가"); return; }
            Open(Page.Menu);
        }

        void OnLeftClick()
        {
            if (page != Page.None) { Close(); return; }
            if (ElfQuestion.IsOpen("pick")) { ElfQuestion.Close("pick"); return; }
            if (ElfQuestion.Active != null) return;                  // 다른 질문에 먼저 답하기
            if (!ElfFree) { ElfSpeech.Say("지금은 바빠! 조금 있다가"); return; }
            ElfQuestion q = ElfQuestion.Ask("pick", "지금 뭐 하러 가?", new[] { "독서 30분", "오프라인 작업", "대면 회의" }, null, i =>
            {
                string kind = i == 0 ? StatusCode.Read : i == 1 ? StatusCode.Offline : StatusCode.Meet;
                int minutes = i == 0 ? 30 : MyStatusLink.DefaultMinutes(kind);
                if (status != null) status.StartOff(kind, minutes);
            });
            q.CollapseAfter = 15f;                                    // 빠른 선택은 「?」로 남기지 않고 15초 뒤 사라짐
            q.OnCollapse = () => ElfQuestion.Close("pick");
        }

        void Open(Page p)
        {
            page = p;
            subRow = -1;
            scroll = Vector2.zero;
            lastTouch = Time.realtimeSinceStartup;
        }

        void Close()
        {
            page = Page.None;
            subRow = -1;
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            if (page == Page.Menu) Close();     // 바깥을 누름 → 메뉴 닫기 (앱 목록 창은 그대로)
            ElfQuestion.Dismiss();
        }

        void Update()
        {
            if (elf == null) return;
            float now = Time.realtimeSinceStartup;
            ElfQuestion.Tick();

            if (page != Page.None && (!elf.OnDesktop || !elf.Visible || elf.Dragging)) Close();
            if (page != Page.None && now - lastTouch > autoCloseSeconds) Close();

            // 메뉴나 머리 위 질문이 떠 있는 동안 엘프를 세워 둔다 (잡아서 옮기는 중이면 놓을 때까지 기다림)
            // 12/15 파일을 놓고 "누구한테 보낼까?"를 고르는 동안도 멈춤 (고르거나 취소하면 다시 걸어 다님)
            bool picking = MaeulLinks.Village != null && MaeulLinks.Village.PickingParcel;
            bool want = (page != Page.None || ElfQuestion.ShowingAtElf || picking) && !elf.Dragging;
            if (want && !elf.Frozen) elf.Freeze(true);
            else if (!want && elf.Frozen) elf.Freeze(false);

            if (status != null && ElfQuestion.IsOpen("where") && !status.PendingAsk) ElfQuestion.Close("where");

            if (page != Page.None || !elf.Visible || !ElfFree) return;
            if (status != null && status.PendingAsk && !ElfQuestion.IsOpen("where")) AskWhere();
            else if (!MaeulSettings.Data.lookAsked && now > 3f && ElfLookWindow.CanOpen)
            {
                // 12/13: 처음 켤 때 엘프 꾸미기 창을 한 번 보여 준다 (저장·취소 어느 쪽이든 다시 안 뜸)
                MaeulSettings.Data.lookAsked = true;
                MaeulSettings.Save();
                ElfLookWindow.Open();
            }
            else if (ElfLookWindow.IsOpen) { }
            else if (AutoStart.Supported && !MaeulSettings.Data.autoStartAsked && now > 8f && !ElfQuestion.IsOpen("autostart")) AskAutoStart();
        }

        void AskWhere()
        {
            ElfQuestion q = ElfQuestion.AskText("where", status.AskQuestion, "한 줄이면 충분해", text => status.AnswerAsk(text));
            q.OnDismiss = () => status.SkipAsk();          // 바깥을 누르면 조용히 건너뜀
        }

        void AskAutoStart()
        {
            ElfQuestion.Ask("autostart", "컴퓨터 켜면 나도 같이 켜질까?", new[] { "응", "아니" }, new[] { true, false },
                i => AnswerAutoStart(i == 0));
            // 바깥을 누르면 다음에 켤 때 다시 물음 (autoStartAsked 그대로)
        }

        void AnswerAutoStart(bool on)
        {
            MaeulSettings.Data.autoStartAsked = true;
            MaeulSettings.Save();
            bool ok = AutoStart.Set(on);
            if (on) ElfSpeech.Say(ok ? "다음부터 같이 나올게" : "등록을 못 했어 ㅠ");
            else ElfSpeech.Say("알겠어! 메뉴에서 바꿀 수 있어");
        }

        // ───────────── 그리기 ─────────────

        void OnGUI()
        {
            if (elf == null) return;
            MaeulGui.Ensure();
            GUI.depth = -10;   // 이름표·말풍선 위에

            Event e = Event.current;
            Vector2 tip = Vector2.zero, side = Vector2.zero;
            bool hasElf = elf.Visible && elf.GuiHead(out tip) && elf.GuiHeadSide(out side);

            if (page == Page.None)
            {
                ElfQuestion.Draw(hasElf, tip, side);
                return;
            }
            if (!hasElf) return;

            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { e.Use(); Close(); return; }
            if (e.type == EventType.MouseDown || e.type == EventType.KeyDown) lastTouch = Time.realtimeSinceStartup;
            if (e.mousePosition != lastMouse) { lastMouse = e.mousePosition; if (menuRect.Contains(lastMouse) || subRect.Contains(lastMouse)) lastTouch = Time.realtimeSinceStartup; }

            if (page == Page.Menu) { DrawMenu(tip); return; }

            float w = 300f * MaeulGui.K;
            listRect.width = w;
            listRect.x = Mathf.Clamp(tip.x - w / 2f, 6f, Mathf.Max(6f, Screen.width - w - 6f));
            listRect.y = Mathf.Clamp(tip.y - listRect.height, 6f, Mathf.Max(6f, Screen.height - listRect.height - 6f));
            string title = page == Page.Apps ? "과제 모드 때 내려 둘 앱" : "작업으로 칠 앱";
            listRect = GUILayout.Window(WindowId, listRect, DrawAppsWindow, title, MaeulGui.Window, GUILayout.Width(w));
        }

        // ───────────── 오른쪽 클릭 메뉴 ─────────────

        void BuildRows()
        {
            rows.Clear();
            Header("컴퓨터 밖에서 할 일");
            Item("독서", "off:" + StatusCode.Read, MaeulGui.IconBook, true);
            Item("오프라인 작업", "off:" + StatusCode.Offline, MaeulGui.IconPencil, true);
            Item("대면 회의", "off:" + StatusCode.Meet, MaeulGui.IconTalk, true);
            Divider();

            DesktopState s = DesktopState.Current;
            Header("과제 모드");
            string focus = s.FocusMode ? (s.FocusSnoozed ? "켜짐 · 5분 봐주는 중" : "켜짐") : "꺼짐";
            Item(focus, "focus", null, false, s.FocusMode);
            Item("막을 앱 고르기…", "apps", null, false);
            Divider();

            Header("자동 상태");
            Item("작업 앱 고르기…", "workapps", null, false);
            Divider();

            Header("엘프");
            Item("꾸미기…", "look", null, false);
            Item("크기 · " + MaeulSpace.SizeNames[MaeulSpace.SizeStep], "size", null, true);
            Item("숨기기", "hide", null, false);
            if (AutoStart.Supported) Item("컴퓨터 켜면 같이 켜기", "autostart", null, false, AutoStart.IsOn());
            else Item("컴퓨터 켜면 같이 켜기 (빌드에서)", "", null, false, false, true);
            Divider();

            if (Testing && (debugPanel != null || desktopElf != null || TogetherClock.Instance != null))
            {
                Header("시험");
                if (debugPanel != null) Item(debugPanel.enabled ? "시험 패널 숨기기" : "시험 패널 보기", "debug", null, false, debugPanel.enabled);
                if (Application.isEditor && desktopElf != null) Item("가짜 파일 놓기 (2MB)", "testdrop", null, false);
                TogetherClock clock = TogetherClock.Instance;
                if (clock != null) Item("함께한 시간 빠르게 (60배)", "fasttime", null, false, clock.speed > 1f);
                Divider();
            }
            if (login && login.CanPublish) Item("관리자 · GitHub 업데이트", "release", null, false);
            Item("앱 끄기", "quit", null, false);
        }

        void Header(string label) { rows.Add(new Row { kind = Kind.Header, label = label }); }
        void Divider() { rows.Add(new Row { kind = Kind.Divider }); }
        void Item(string label, string action, Texture2D icon, bool sub, bool on = false, bool muted = false)
        {
            rows.Add(new Row { kind = Kind.Item, label = label, action = action, icon = icon, sub = sub, on = on, muted = muted });
        }

        void DrawMenu(Vector2 tip)
        {
            int K = MaeulGui.K;
            BuildRows();

            // 폭: 가장 긴 글자에 맞추되 214px 이상
            float w = 214f * K;
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                if (r.kind == Kind.Item) w = Mathf.Max(w, 44f * K + MaeulGui.MenuItem.CalcSize(new GUIContent(r.label)).x + (r.sub ? 30f : 18f) * K);
                else if (r.kind == Kind.Header) w = Mathf.Max(w, 28f * K + MaeulGui.MenuHeader.CalcSize(new GUIContent(r.label)).x);
            }
            float h = 13f * K + 10f * K;
            for (int i = 0; i < rows.Count; i++) h += RowHeight(rows[i].kind) * K;
            w = Mathf.Round(w); h = Mathf.Round(h);

            // 자리: 엘프 오른쪽 옆, 화면 안으로. 오른쪽이 모자라면 왼쪽
            float gap = 6f * K;
            float x = tip.x + 28f * K;
            if (x + w > Screen.width - gap) x = tip.x - 28f * K - w;
            x = Mathf.Clamp(x, gap, Mathf.Max(gap, Screen.width - w - gap));
            float y = Mathf.Clamp(tip.y - 40f * K, gap, Mathf.Max(gap, Screen.height - h - gap));
            menuRect = new Rect(Mathf.Round(x), Mathf.Round(y), w, h);

            Event e = Event.current;
            Vector2 mouse = e.mousePosition;
            GUI.Box(menuRect, GUIContent.none, MaeulGui.Window);

            rowRects.Clear();
            float cy = menuRect.y + 13f * K;
            int hover = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                float rh = RowHeight(rows[i].kind) * K;
                Rect rr = new Rect(menuRect.x, cy, menuRect.width, rh);
                rowRects.Add(rr);
                if (rows[i].kind == Kind.Item && !rows[i].muted && rr.Contains(mouse)) hover = i;
                cy += rh;
            }
            bool overSub = subRow >= 0 && subRect.Contains(mouse);
            if (!overSub && hover >= 0 && e.type == EventType.Repaint) subRow = rows[hover].sub ? hover : -1;

            string clicked = null;
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                Rect rr = rowRects[i];
                if (r.kind == Kind.Header)
                {
                    GUI.Label(new Rect(rr.x + 14f * K, rr.y, rr.width - 28f * K, rr.height), r.label, MaeulGui.MenuHeader);
                    continue;
                }
                if (r.kind == Kind.Divider)
                {
                    MaeulGui.Divider(new Rect(rr.x + 14f * K, rr.y, rr.width - 28f * K, rr.height));
                    continue;
                }
                Rect bg = new Rect(rr.x + 8f * K, rr.y + 1f * K, rr.width - 16f * K, rr.height - 2f * K);
                bool hot = i == hover || i == subRow;
                if (e.type == EventType.Repaint)
                {
                    if (r.on) MaeulGui.RowOn.Draw(bg, false, false, false, false);
                    else if (hot) MaeulGui.RowHover.Draw(bg, false, false, false, false);
                }
                if (r.icon != null)
                {
                    float s = 24f * K;
                    GUI.DrawTexture(new Rect(rr.x + 14f * K, Mathf.Round(rr.y + (rr.height - s) / 2f), s, s), r.icon);
                }
                Color c = GUI.color;
                if (r.muted) GUI.color = new Color(c.r, c.g, c.b, c.a * 0.5f);
                GUI.Label(new Rect(rr.x + 44f * K, rr.y, rr.width - 58f * K, rr.height), r.label, r.on ? MaeulGui.MenuItemOn : MaeulGui.MenuItem);
                GUI.color = c;
                if (r.sub) DrawSubArrow(rr, r.on);
                if (!r.muted && GUI.Button(bg, GUIContent.none, GUIStyle.none))
                {
                    if (r.sub) subRow = i;
                    else clicked = r.action;
                }
            }

            int picked = -1;
            bool sizeSub = subRow >= 0 && subRow < rows.Count && rows[subRow].action == "size";
            if (subRow >= 0 && subRow < rows.Count && rows[subRow].sub)
                picked = sizeSub ? DrawSub(rowRects[subRow], mouse, MaeulSpace.SizeNames, MaeulSpace.SizeStep)
                                 : DrawSub(rowRects[subRow], mouse, MinuteLabels(), -1);
            else subRect = new Rect();

            if (picked >= 0 && sizeSub)
            {
                // 12/13: 마을·엘프 크기. 메뉴는 열어 둔 채로 바로 바뀌는 걸 보여 준다
                MaeulSpace.SizeStep = picked;
                DesktopState.AddLog("마을·엘프 크기: " + MaeulSpace.SizeNames[picked]);
            }
            else if (picked >= 0)
            {
                int minutes = picked < Minutes.Length ? Minutes[picked] : 1;
                string kind = rows[subRow].action.Substring(4);
                Close();
                if (status != null) status.StartOff(kind, minutes);
                return;
            }
            if (clicked != null) Do(clicked);
        }

        static float RowHeight(Kind k) { return k == Kind.Header ? 20f : k == Kind.Divider ? 8f : 26f; }

        void DrawSubArrow(Rect row, bool on)
        {
            int K = MaeulGui.K;
            Texture2D a = MaeulGui.SubmenuArrow;
            if (a != null)
            {
                float aw = a.width, ah = a.height;
                GUI.DrawTexture(new Rect(row.xMax - 14f * K - aw, Mathf.Round(row.y + (row.height - ah) / 2f), aw, ah), a);
            }
            else GUI.Label(new Rect(row.xMax - 26f * K, row.y, 14f * K, row.height), "▶", on ? MaeulGui.MenuItemOn : MaeulGui.MenuItem);
        }

        string[] MinuteLabels()
        {
            int count = Minutes.Length + (Testing ? 1 : 0);
            string[] labels = new string[count];
            for (int i = 0; i < count; i++) labels[i] = SubLabel(i);
            return labels;
        }

        /// <summary>하위 메뉴 (30분 · 1시간 · 2시간, 또는 크기 작게 · 보통 · 크게). 첫 줄이 부모 줄과 같은 높이, 부모와 8px 겹침.
        /// 고른 줄 번호를 돌려준다 (없으면 -1). onIndex 줄은 초록(지금 값)</summary>
        int DrawSub(Rect parentRow, Vector2 mouse, string[] labels, int onIndex)
        {
            int K = MaeulGui.K;
            int count = labels.Length;
            float w = 86f * K;
            for (int i = 0; i < count; i++) w = Mathf.Max(w, 32f * K + MaeulGui.MenuItem.CalcSize(new GUIContent(labels[i])).x);
            float h = 13f * K + count * 26f * K + 10f * K;
            float x = menuRect.xMax - 8f * K;
            if (x + w > Screen.width - 6f * K) x = menuRect.x + 8f * K - w;
            float y = Mathf.Clamp(parentRow.y - 13f * K, 6f * K, Mathf.Max(6f * K, Screen.height - h - 6f * K));
            subRect = new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(w), Mathf.Round(h));
            GUI.Box(subRect, GUIContent.none, MaeulGui.Window);

            int picked = -1;
            Event e = Event.current;
            for (int i = 0; i < count; i++)
            {
                Rect rr = new Rect(subRect.x, subRect.y + 13f * K + i * 26f * K, subRect.width, 26f * K);
                Rect bg = new Rect(rr.x + 8f * K, rr.y + 1f * K, rr.width - 16f * K, rr.height - 2f * K);
                bool on = i == onIndex;
                if (e.type == EventType.Repaint)
                {
                    if (on) MaeulGui.RowOn.Draw(bg, false, false, false, false);
                    else if (rr.Contains(mouse)) MaeulGui.RowHover.Draw(bg, false, false, false, false);
                }
                GUI.Label(new Rect(rr.x + 16f * K, rr.y, rr.width - 24f * K, rr.height), labels[i], on ? MaeulGui.MenuItemOn : MaeulGui.MenuItem);
                if (GUI.Button(bg, GUIContent.none, GUIStyle.none)) picked = i;
            }
            return picked;
        }

        static string SubLabel(int i)
        {
            if (i >= Minutes.Length) return "1분 (시험)";
            int m = Minutes[i];
            return m < 60 ? m + "분" : (m / 60) + "시간";
        }

        void Do(string action)
        {
            switch (action)
            {
                case "focus": ToggleFocus(); break;
                case "apps": Open(Page.Apps); break;
                case "workapps": Open(Page.WorkApps); break;
                case "release": Close(); login.OpenReleasePanel(); break;
                case "look": Close(); ElfLookWindow.Open(); break;
                case "hide":
                    Close();
                    if (desktopElf != null) desktopElf.HideByUser();
                    break;
                case "autostart":
                    AutoStart.Set(!AutoStart.IsOn());
                    if (!MaeulSettings.Data.autoStartAsked) { MaeulSettings.Data.autoStartAsked = true; MaeulSettings.Save(); ElfQuestion.Close("autostart"); }
                    break;
                case "debug":
                    if (debugPanel != null) debugPanel.enabled = !debugPanel.enabled;
                    break;
                case "fasttime":
                    TogetherClock c = TogetherClock.Instance;
                    if (c != null) c.speed = c.speed > 1f ? 1f : 60f;
                    break;
                case "testdrop":
                    Close();
                    if (desktopElf != null) desktopElf.TestDrop();
                    break;
                case "quit":
                    Close();
                    ElfQuestion q = ElfQuestion.Ask("quit", "정말 끌까?", new[] { "응", "아니" }, new[] { true, false }, i => { if (i == 0) Quit(); });
                    q.CollapseAfter = 15f;
                    q.OnCollapse = () => ElfQuestion.Close("quit");
                    break;
            }
        }

        void ToggleFocus()
        {
            DesktopState s = DesktopState.Current;
            bool on = !s.FocusMode;
            s.SetFocusMode(on);
            if (on && guard != null && guard.CurrentList().Length == 0)
            {
                ElfSpeech.Say("어떤 앱을 내릴지 먼저 골라 줘");
                Open(Page.Apps);
                return;
            }
            ElfSpeech.Say(on ? "과제 모드 시작! 같이 집중하자" : "과제 모드 끝! 수고했어");
        }

        static void Quit()
        {
            DesktopState.AddLog("앱 끄기");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ───────────── 앱 고르기 창 ─────────────

        void DrawAppsWindow(int id)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDown || e.type == EventType.KeyDown) lastTouch = Time.realtimeSinceStartup;
            bool workMode = page == Page.WorkApps;

            GUILayout.Label(workMode
                ? "여기서 고른 앱이 앞에 있으면 '쉬는 중'이 아니라 '작업 중'이 돼요."
                : "초록(막음)인 것이 앞에 오면 엘프가 창을 내려 줘요. 누르면 막음/안 막음이 바뀌어요.", MaeulGui.Small);
            CollectApps(workMode);
            float rowH = MaeulGui.Button.fixedHeight > 0f ? MaeulGui.Button.fixedHeight + 4f : 30f;
            int lines = apps.Count + (workMode ? 4 : FocusDefaults.Entries.Length + 2);
            float h = Mathf.Min(260f * MaeulGui.K, lines * rowH + 8f);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Max(40f, h)));
            if (workMode)
            {
                // 12/15: 기본 작업 앱 (뺄 수 없음) + 아래에서 고른 앱을 더함
                GUILayout.Label("기본 작업 앱 · 늘 작업 중으로 봐요 (뺄 수 없음)", MaeulGui.Header);
                GUILayout.Label(WorkDefaults.LabelLine(), MaeulGui.Small);
                GUILayout.Label("더할 앱 · 지금 켜져 있는 앱을 누르면 작업 앱이 돼요", MaeulGui.Header);
            }
            if (!workMode)
            {
                // 12/13: 기본 목록 (유튜브 탭·게임·런처) — 처음엔 전부 막음. 한 줄 = 실행 파일 여러 개를 같이 켜고 끔
                GUILayout.Label("기본 목록 · 유튜브와 게임", MaeulGui.Header);
                foreach (FocusDefaults.Entry entry in FocusDefaults.Entries)
                {
                    bool blocked = MaeulSettings.IsEntryBlocked(entry);
                    if (GUILayout.Button((blocked ? "막음 · " : "") + entry.Label, blocked ? MaeulGui.ButtonOn : MaeulGui.Button))
                        MaeulSettings.SetEntryBlocked(entry, !blocked);
                }
                GUILayout.Label("지금 켜져 있는 다른 앱", MaeulGui.Header);
            }
            if (apps.Count == 0) GUILayout.Label("고를 앱이 없어요", MaeulGui.Small);
            for (int i = 0; i < apps.Count; i++)
            {
                string app = apps[i];
                if (workMode && work != null && work.IsDefaultWorkApp(app)) continue;   // 위 '기본 작업 앱'에 이미 있음
                bool on = workMode ? MaeulSettings.IsWork(app) : MaeulSettings.IsBlocked(app);
                string mark = on ? (workMode ? "작업 · " : "막음 · ") : "";
                if (GUILayout.Button(mark + app, on ? MaeulGui.ButtonOn : MaeulGui.Button))
                {
                    if (workMode) MaeulSettings.SetWork(app, !on);
                    else MaeulSettings.SetBlocked(app, !on);
                }
            }
            GUILayout.EndScrollView();
            GUILayout.Label("목록에 없으면 그 앱을 켜 두고 다시 열어 보세요. 앱 이름은 이 컴퓨터에만 저장되고 팀원에게 보내지 않아요.", MaeulGui.Small);
            GUILayout.BeginHorizontal();
            bool done = GUILayout.Button("다 골랐어", MaeulGui.ButtonOn);
            bool back = GUILayout.Button("메뉴로", MaeulGui.Button);
            GUILayout.EndHorizontal();
            if (done) Close();
            else if (back) Open(Page.Menu);
        }

        void CollectApps(bool workMode)
        {
            apps.Clear();
            List<string> saved = workMode ? MaeulSettings.Data.workApps : MaeulSettings.Data.blockedApps;
            for (int i = 0; i < saved.Count; i++) AddApp(saved[i]);
            DesktopState s = DesktopState.Current;
            uint own = Win32.CurrentProcessId();
            for (int i = 0; i < s.Windows.Count; i++)
            {
                WindowInfo w = s.Windows[i];
                if (w.ProcessId == own) continue;
                if (SystemApps.Contains(w.ProcessName)) continue;
                if (!workMode && work != null && work.IsWorkApp(w.ProcessName)) continue;   // 작업 앱은 막지 않기
                if (workMode && MaeulSettings.IsBlocked(w.ProcessName)) continue;          // 막는 앱은 작업 앱으로 안 침
                AddApp(w.ProcessName);
            }
            apps.Sort(StringComparer.OrdinalIgnoreCase);
        }

        void AddApp(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            // 12/13: 막을 앱 창에서는 기본 목록에 있는 것(게임·유튜브 탭)은 위 '기본 목록' 줄로 따로 보여 줌
            if (page == Page.Apps && (FocusDefaults.IsTitleKey(name) || FocusDefaults.EntryOf(name) != null)) return;
            for (int i = 0; i < apps.Count; i++)
                if (string.Equals(apps[i], name, StringComparison.OrdinalIgnoreCase)) return;
            apps.Add(name);
        }
    }
}
