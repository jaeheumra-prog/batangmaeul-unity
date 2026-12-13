// ─────────────────────────────────────────────────────────────
// VillageStrip.Board.cs  —  팀 게시판 창 + 쪽지 쓰기 창 (12/13 채영 시안 6~9)
//
//  마을 게시판을 누르면 창이 열린다. 첫 화면 → 공지 올리기 / 마감 추가 / 회의 잡기는 같은 창 안에서 화면만 바뀐다.
//   · 첫 화면: 할 일 버튼 3개(맨 위) / 공지는 가장 최근 한 장만 압정 쪽지로 (글쓴이 · 날짜, 확인 체크 + 확인 수)
//             / 다가오는 일정: 가까운 날짜 순 3개까지, 꼬리표 색 = 종류 (회의 보라, 마감 분홍), 글자 = 오늘 / D-n
//   · 공지 올리기: 칸 안 오른쪽 아래 남은 글자 수. 올리면 엘프가 확성기로 알림
//   · 마감 추가 · 회의 잡기: 같은 달력 (오늘 = 빨간 테두리, 고른 날 = 초록, 지난 날 = 흐리게 못 고름, 일정 있는 날 = 점)
//     회의는 시작 시각 [−] 16:00 [+] (30분씩), 길이 30분 / 1시간 / 1시간 반 / 2시간, 정한 내용을 한 줄로 다시 보여 줌
//   · ‹ 와 [취소]는 첫 화면으로, × 는 창 닫기. 쓰던 내용은 버린다. 하기 버튼은 채울 칸이 비면 회색
//  쪽지 쓰기: 팀원 집을 누르면 바로 열린다 (12/13 엽서는 없앰). 같은 나무 액자 틀
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul.Village
{
    public partial class VillageStrip
    {
        static readonly Color MeetingTint = new Color32(196, 160, 236, 255);
        static readonly Color DeadlineTint = new Color32(255, 150, 140, 255);
        static readonly Color SundayInk = new Color32(214, 64, 58, 255);
        static readonly Color SaturdayInk = new Color32(64, 104, 200, 255);
        static readonly int[] MeetingLengths = { 30, 60, 90, 120 };
        static readonly string[] MeetingLengthNames = { "30분", "1시간", "1시간 반", "2시간" };
        static readonly string[] WeekdayNames = { "일", "월", "화", "수", "목", "금", "토" };
        const string BoardInputName = "VillageBoardText";

        DateTime boardMonth;              // 달력에 보이는 달 (1일)
        int meetingStartMin = 16 * 60;    // 회의 시작 (자정부터 분)
        int meetingLength = 60;
        bool focusBoardInput;
        GUIStyle boardInput, boardArea, panelInk, panelInkCenter;

        float K { get { return MaeulGui.K; } }

        // ───────────── 열고 닫기 ─────────────

        void SetBoardForm(BoardForm form)
        {
            boardForm = form;
            boardDraft = "";
            boardDate = DateTime.Today;
            if (form == BoardForm.Deadline) boardDate = DateTime.Today.AddDays(1);
            if (form == BoardForm.Meeting)
            {
                DateTime now = DateTime.Now;
                DateTime next = now.Date.AddMinutes((Math.Floor(now.TimeOfDay.TotalMinutes / 30) + 1) * 30);
                boardDate = next.Date;
                meetingStartMin = (int)next.TimeOfDay.TotalMinutes;
                meetingLength = 60;
            }
            boardMonth = new DateTime(boardDate.Year, boardDate.Month, 1);
            focusBoardInput = form != BoardForm.None;
            GUI.FocusControl(null);
            SyncMailIme();
        }

        void CloseBoard()
        {
            boardOpen = false;
            SetBoardForm(BoardForm.None);
        }

        /// <summary>창 자리: 가로는 게시판(또는 집) 위, 아래는 마을 띠 위 40px</summary>
        Rect VillagePanel(Camera cam, float height, float worldX)
        {
            Vector3 top = cam.WorldToScreenPoint(new Vector3(worldX, TopY, 0f));
            return MaeulPanel.Place(height, top.x, Screen.height - top.y - 40f * K);
        }

        void EnsureBoardStyles()
        {
            if (boardInput != null && boardInput.font == MaeulGui.InputBox.font) return;
            boardInput = new GUIStyle(MaeulGui.InputBox) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            boardArea = new GUIStyle(MaeulGui.InputBox) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            panelInk = new GUIStyle(MaeulGui.Label) { wordWrap = false, richText = false, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            panelInk.padding = new RectOffset(0, 0, 0, 0);
            panelInkCenter = new GUIStyle(panelInk) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }

        void DrawBoardWindow(Camera cam)
        {
            EnsureBoardStyles();
            switch (boardForm)
            {
                case BoardForm.Notice: DrawNoticeForm(cam); break;
                case BoardForm.Deadline: DrawDeadlineForm(cam); break;
                case BoardForm.Meeting: DrawMeetingForm(cam); break;
                default: DrawBoardHome(cam); break;
            }
        }

        float BoardX { get { return board != null ? board.position.x : MaeulSpace.ToWorldX(MaeulSpace.WorkArea.CenterX); } }

        // ───────────── 첫 화면 ─────────────

        void DrawBoardHome(Camera cam)
        {
            Notice notice = LatestNotice();
            List<Schedule> upcoming = UpcomingSchedules(3);
            // 공지 글이 길면 줄을 늘림 (최대 3줄). 줄 높이는 글꼴이 정한 높이와 16 중 큰 쪽
            float textW = (MaeulPanel.Width - MaeulPanel.Pad * 2f - 24f) * K;
            float lineH = Mathf.Max(16f * K, boardWrap.CalcHeight(new GUIContent("가"), 1000f));
            int lines = notice == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(boardWrap.CalcHeight(new GUIContent(notice.Text), textW) / Mathf.Max(1f, boardWrap.CalcHeight(new GUIContent("가"), 1000f))), 1, 3);
            float cardH = 12f + (lineH / K) * lines + 16f;
            float height = MaeulPanel.ContentTop + 28f + MaeulPanel.Gap + MaeulPanel.SectionH + 2f + (notice != null ? cardH : 16f) +
                           MaeulPanel.Gap + MaeulPanel.SectionH + 2f + Mathf.Max(1, upcoming.Count) * 20f + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, "팀 게시판", MaeulGui.IconCalendar, false, out back, out close);
            if (close) { CloseBoard(); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = panel.y + MaeulPanel.ContentTop * K;

            // 할 일 3개 (같은 폭, 높이 28)
            float bw = Mathf.Floor((w - 12f * K) / 3f);
            if (IconButton(new Rect(x, y, bw, 28f * K), MaeulGui.IconPencil, "공지 올리기")) { SetBoardForm(BoardForm.Notice); return; }
            if (IconButton(new Rect(x + bw + 6f * K, y, bw, 28f * K), MaeulGui.IconCalendar, "마감 추가")) { SetBoardForm(BoardForm.Deadline); return; }
            if (IconButton(new Rect(x + (bw + 6f * K) * 2f, y, w - (bw + 6f * K) * 2f, 28f * K), MaeulGui.IconTalk, "회의 잡기")) { SetBoardForm(BoardForm.Meeting); return; }
            y += (28f + MaeulPanel.Gap) * K;

            // 공지 (가장 최근 한 장)
            y = MaeulPanel.SectionLabel(panel, y, "공지");
            if (notice != null)
            {
                DrawNoticeCard(new Rect(x, y, w, cardH * K), notice, lines, lineH);
                y += cardH * K;
            }
            else
            {
                GUI.Label(new Rect(x, y, w, 16f * K), "올라온 공지가 없어요", MaeulPanel.Muted);
                y += 16f * K;
            }
            y += MaeulPanel.Gap * K;

            // 다가오는 일정 (가까운 날짜 순 3개)
            y = MaeulPanel.SectionLabel(panel, y, "다가오는 일정");
            if (upcoming.Count == 0) GUI.Label(new Rect(x, y, w, 20f * K), "다가오는 일정이 없어요", MaeulPanel.Muted);
            foreach (Schedule s in upcoming)
            {
                DrawScheduleRow(new Rect(x, y, w, 20f * K), s);
                y += 20f * K;
            }
        }

        GUIStyle wrapStyle;
        GUIStyle boardWrap
        {
            get
            {
                if (wrapStyle == null || wrapStyle.font != MaeulGui.Label.font)
                {
                    wrapStyle = new GUIStyle(MaeulGui.Label) { wordWrap = true, richText = false, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip };
                    wrapStyle.padding = new RectOffset(0, 0, 0, 0);
                }
                return wrapStyle;
            }
        }

        /// <summary>아이콘(24) + 글자 버튼</summary>
        bool IconButton(Rect r, Texture2D icon, string text)
        {
            bool hit = GUI.Button(r, GUIContent.none, MaeulPanel.NoFixed(MaeulGui.Button));
            float s = icon != null ? 24f * K : 0f;
            float tw = panelInkCenter.CalcSize(new GUIContent(text)).x;
            float gap = icon != null ? 2f * K : 0f;
            float x0 = Mathf.Round(r.center.x - (s + gap + tw) / 2f);
            if (icon != null) GUI.DrawTexture(new Rect(x0, Mathf.Round(r.center.y - s / 2f), s, s), icon);
            GUI.Label(new Rect(x0 + s + gap, r.y, tw + 2f, r.height), text, panelInk);
            return hit;
        }

        void DrawNoticeCard(Rect r, Notice notice, int lines, float lineH)
        {
            GUI.Box(r, GUIContent.none, MaeulGui.Card);
            float pad = 12f * K;
            GUI.Label(new Rect(r.x + pad, r.y + 6f * K, r.width - pad * 2f, lineH * lines), notice.Text, boardWrap);
            string author = Team.GetMember(notice.AuthorId)?.Name ?? "팀원";
            float metaY = r.y + 6f * K + lineH * lines;
            GUI.Label(new Rect(r.x + pad, metaY, r.width / 2f, 16f * K), author + " · " + notice.CreatedAt.Month + "월 " + notice.CreatedAt.Day + "일", MaeulPanel.Muted);

            // 확인 체크 + 확인 수. 내가 아직 안 눌렀으면 흐린 체크 → 누르면 확인
            string count = "확인 " + notice.CheckedBy.Count + "/" + Team.Members.Count;
            float cw = MaeulPanel.Muted.CalcSize(new GUIContent(count)).x;
            float cs = MaeulGui.IconCheck != null ? MaeulGui.IconCheck.width : 14f * K;
            Rect countRect = new Rect(r.xMax - pad - cw, metaY, cw, 16f * K);
            Rect checkRect = new Rect(countRect.x - 3f * K - cs, Mathf.Round(metaY + 8f * K - cs / 2f), cs, cs);
            bool mine = notice.CheckedBy.Contains(Team.MyId);
            Color c = GUI.color;
            if (!mine) GUI.color = new Color(c.r, c.g, c.b, c.a * 0.35f);
            if (MaeulGui.IconCheck != null) GUI.DrawTexture(checkRect, MaeulGui.IconCheck);
            else GUI.Label(checkRect, "✓", panelInkCenter);
            GUI.color = c;
            GUI.Label(countRect, count, MaeulPanel.Muted);
            if (!mine && GUI.Button(Rect.MinMaxRect(checkRect.x, metaY, countRect.xMax, metaY + 16f * K), new GUIContent("", "확인했어요"), GUIStyle.none))
                Team.CheckNotice(notice.Id);
        }

        List<Schedule> UpcomingSchedules(int max)
        {
            List<Schedule> list = new List<Schedule>();
            DateTime today = DateTime.Today, now = DateTime.Now;
            foreach (Schedule s in Team.Schedules)
            {
                if (s.IsMeeting ? s.EndAt > now : s.StartAt.Date >= today) list.Add(s);
            }
            list.Sort((a, b) => a.StartAt.CompareTo(b.StartAt));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        static string DayTag(DateTime date)
        {
            int days = (date.Date - DateTime.Today).Days;
            return days <= 0 ? "오늘" : "D-" + days;
        }

        static string KoreanDay(DateTime d) { return d.Month + "월 " + d.Day + "일 (" + WeekdayNames[(int)d.DayOfWeek] + ")"; }

        void DrawScheduleRow(Rect r, Schedule s)
        {
            string tag = DayTag(s.StartAt);
            float cw = MaeulPanel.ChipWidth(tag);
            float ch = 16f * K;
            MaeulPanel.ChipLabel(new Rect(r.x, Mathf.Round(r.center.y - ch / 2f), cw, ch), tag, s.IsMeeting ? MeetingTint : DeadlineTint);
            string date = s.StartAt.Month + "/" + s.StartAt.Day + " (" + WeekdayNames[(int)s.StartAt.DayOfWeek] + ")";
            float dw = MaeulPanel.Muted.CalcSize(new GUIContent(date)).x;
            GUI.Label(new Rect(r.xMax - dw, r.y, dw, r.height), date, MaeulPanel.MutedRight);
            string title = s.IsMeeting ? s.Title + " " + s.StartAt.ToString("HH:mm") : s.Title;
            GUI.Label(new Rect(r.x + cw + 8f * K, r.y, r.width - cw - 16f * K - dw, r.height), title, panelInk);
        }

        // ───────────── 공지 올리기 ─────────────

        void DrawNoticeForm(Camera cam)
        {
            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 72f + 4f + 56f + 4f + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, "공지 올리기", null, true, out back, out close);
            if (close) { CloseBoard(); return; }
            if (back) { SetBoardForm(BoardForm.None); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = MaeulPanel.SectionLabel(panel, panel.y + MaeulPanel.ContentTop * K, "공지 내용");
            boardDraft = TextBoxWithCounter(new Rect(x, y, w, 72f * K), boardDraft, true);
            y += (72f + 4f) * K;

            // 올리면 엘프가 확성기로 알려 줌 (내 엘프 그림)
            MemberState me = Team.GetMember(Team.MyId);
            ElfArtSet art = me != null ? ElfArtSet.ForMember(me) : ElfArtSet.Current;
            if (art != null && me != null)
            {
                float cell = 64f * K;
                MaeulPanel.DrawElf(new Rect(panel.x + 6f * K, y + 56f * K - cell, cell, cell), art, "Megaphone", Time.realtimeSinceStartup,
                    me.HatColor, ElfKinds.TintsCloth(ElfKinds.Of(me)) ? (Color?)me.HatColor : null);
            }
            GUI.Label(new Rect(panel.x + 76f * K, y + 11f * K, w, 16f * K), "올리면 엘프가 확성기로", MaeulPanel.Muted);
            GUI.Label(new Rect(panel.x + 76f * K, y + 27f * K, w, 16f * K), "모두에게 알려 줘요.", MaeulPanel.Muted);
            y += (56f + 4f) * K;

            string text = boardDraft.Trim();
            bool ok = text.Length > 0 && boardDraft.Length <= TeamLimits.MaxTextLength;
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", "올리기", ok);
            if (hit == 1) { SetBoardForm(BoardForm.None); return; }
            if (hit == 2)
            {
                Team.PostNotice(text);
                Say("공지를 올렸어요");
                SetBoardForm(BoardForm.None);
            }
        }

        /// <summary>글자 칸 + 칸 안 오른쪽 아래 남은 글자 수 (17/100)</summary>
        string TextBoxWithCounter(Rect r, string text, bool multiLine)
        {
            GUI.SetNextControlName(BoardInputName);
            text = multiLine ? GUI.TextArea(r, text ?? "", boardArea) : GUI.TextField(r, text ?? "", boardInput);
            if (focusBoardInput && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(BoardInputName);
                focusBoardInput = false;
            }
            if (multiLine)
            {
                int length = text.Length;
                string counter = length + "/" + TeamLimits.MaxTextLength;
                GUIStyle st = MaeulPanel.MutedRight;
                Color c = GUI.color;
                if (length > TeamLimits.MaxTextLength) GUI.color = new Color(0.85f, 0.25f, 0.2f, c.a);
                GUI.Label(new Rect(r.x, r.yMax - 20f * K, r.width - 8f * K, 16f * K), counter, st);
                GUI.color = c;
            }
            return text;
        }

        // ───────────── 마감 추가 ─────────────

        void DrawDeadlineForm(Camera cam)
        {
            int weeks = CalendarWeeks(boardMonth);
            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 24f + MaeulPanel.Gap + MaeulPanel.SectionH + 2f +
                           CalendarHeight(weeks) + MaeulPanel.Gap + 16f + MaeulPanel.Gap + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, "마감 추가", null, true, out back, out close);
            if (close) { CloseBoard(); return; }
            if (back) { SetBoardForm(BoardForm.None); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = MaeulPanel.SectionLabel(panel, panel.y + MaeulPanel.ContentTop * K, "무엇을 마감해요?");
            boardDraft = TextBoxWithCounter(new Rect(x, y, w, 24f * K), boardDraft, false);
            y += (24f + MaeulPanel.Gap) * K;
            y = MaeulPanel.SectionLabel(panel, y, "언제까지?");
            y = DrawCalendar(panel, y) + MaeulPanel.Gap * K;

            string tag = DayTag(boardDate);
            float cw = MaeulPanel.ChipWidth(tag);
            MaeulPanel.ChipLabel(new Rect(x, y, cw, 16f * K), tag, DeadlineTint);
            GUI.Label(new Rect(x + cw + 8f * K, y, w - cw, 16f * K), KoreanDay(boardDate) + "까지", panelInk);
            y += (16f + MaeulPanel.Gap) * K;

            string title = boardDraft.Trim();
            bool ok = title.Length > 0 && boardDraft.Length <= TeamLimits.MaxTextLength && boardDate >= DateTime.Today;
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", "추가하기", ok);
            if (hit == 1) { SetBoardForm(BoardForm.None); return; }
            if (hit == 2)
            {
                Team.AddSchedule("deadline", title, boardDate.Date.AddHours(23).AddMinutes(59), 0);
                SetBoardForm(BoardForm.None);
            }
        }

        // ───────────── 회의 잡기 ─────────────

        void DrawMeetingForm(Camera cam)
        {
            int weeks = CalendarWeeks(boardMonth);
            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 24f + MaeulPanel.Gap + MaeulPanel.SectionH + 2f +
                           CalendarHeight(weeks) + MaeulPanel.Gap + 24f + MaeulPanel.Gap + 24f + MaeulPanel.Gap + 28f + MaeulPanel.Gap +
                           MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, "회의 잡기", null, true, out back, out close);
            if (close) { CloseBoard(); return; }
            if (back) { SetBoardForm(BoardForm.None); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = MaeulPanel.SectionLabel(panel, panel.y + MaeulPanel.ContentTop * K, "무슨 회의?");
            boardDraft = TextBoxWithCounter(new Rect(x, y, w, 24f * K), boardDraft, false);
            y += (24f + MaeulPanel.Gap) * K;
            y = MaeulPanel.SectionLabel(panel, y, "언제?");
            y = DrawCalendar(panel, y) + MaeulPanel.Gap * K;

            // 시작 [−] 16:00 [+] 30분씩
            float cx = x + 44f * K, rowH = 24f * K;
            GUI.Label(new Rect(x, y, 44f * K, rowH), "시작", MaeulPanel.Section);
            if (GUI.Button(new Rect(cx, y, 28f * K, rowH), "-", MaeulPanel.NoFixed(MaeulGui.Button)) && meetingStartMin >= 30) meetingStartMin -= 30;
            Rect timeBox = new Rect(cx + 34f * K, y, 62f * K, rowH);
            GUI.Box(timeBox, GUIContent.none, MaeulGui.InputBox);
            GUI.Label(timeBox, (meetingStartMin / 60).ToString("00") + ":" + (meetingStartMin % 60).ToString("00"), panelInkCenter);
            if (GUI.Button(new Rect(cx + 102f * K, y, 28f * K, rowH), "+", MaeulPanel.NoFixed(MaeulGui.Button)) && meetingStartMin <= 23 * 60) meetingStartMin += 30;
            GUI.Label(new Rect(cx + 138f * K, y, 80f * K, rowH), "30분씩", MaeulPanel.Muted);
            y += rowH + MaeulPanel.Gap * K;

            // 길이 (하나만, 초록)
            GUI.Label(new Rect(x, y, 44f * K, rowH), "길이", MaeulPanel.Section);
            float lw = Mathf.Floor((x + w - cx - 18f * K) / 4f);
            for (int i = 0; i < MeetingLengths.Length; i++)
            {
                bool on = meetingLength == MeetingLengths[i];
                if (GUI.Button(new Rect(cx + i * (lw + 6f * K), y, lw, rowH), MeetingLengthNames[i], MaeulPanel.NoFixed(on ? MaeulGui.ButtonOn : MaeulGui.Button)))
                    meetingLength = MeetingLengths[i];
            }
            y += rowH + MaeulPanel.Gap * K;

            // 정한 내용을 한 줄로 (압정 쪽지)
            DateTime start = boardDate.Date.AddMinutes(meetingStartMin);
            DateTime end = start.AddMinutes(meetingLength);
            bool future = start > DateTime.Now;
            Rect card = new Rect(x, y, w, 28f * K);
            GUI.Box(card, GUIContent.none, MaeulGui.Card);
            string line = KoreanDay(start) + " " + start.ToString("HH:mm") + " - " + end.ToString(end.Date == start.Date ? "HH:mm" : "M/d HH:mm");
            if (future)
            {
                GUI.Label(new Rect(card.x + 14f * K, card.y, card.width - 70f * K, card.height), line, panelInk);
                string tag = DayTag(start);
                float tw = MaeulPanel.ChipWidth(tag);
                MaeulPanel.ChipLabel(new Rect(card.xMax - 12f * K - tw, Mathf.Round(card.center.y - 8f * K), tw, 16f * K), tag, MeetingTint);
            }
            else GUI.Label(new Rect(card.x + 14f * K, card.y, card.width - 28f * K, card.height), "이미 지난 시각이에요. 시작을 늦춰 주세요", MaeulPanel.Muted);
            y += (28f + MaeulPanel.Gap) * K;

            string title = boardDraft.Trim();
            bool ok = future && title.Length > 0 && boardDraft.Length <= TeamLimits.MaxTextLength;
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", "회의 잡기", ok);
            if (hit == 1) { SetBoardForm(BoardForm.None); return; }
            if (hit == 2)
            {
                Team.AddSchedule("meeting", title, start, meetingLength);
                SetBoardForm(BoardForm.None);
            }
        }

        // ───────────── 달력 (마감 추가·회의 잡기 같이 씀) ─────────────

        static int CalendarWeeks(DateTime month)
        {
            int offset = (int)month.DayOfWeek;
            return (offset + DateTime.DaysInMonth(month.Year, month.Month) + 6) / 7;
        }

        /// <summary>머리 20 + 2 + 요일 16 + 2 + 날짜 줄 (20 + 간격 2)</summary>
        static float CalendarHeight(int weeks) { return 20f + 2f + 16f + 2f + weeks * 22f - 2f; }

        /// <summary>달력을 그리고 다음 y를 돌려준다. 고른 날은 boardDate</summary>
        float DrawCalendar(Rect panel, float y)
        {
            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            DateTime today = DateTime.Today;
            DateTime thisMonth = new DateTime(today.Year, today.Month, 1);

            // ‹ 2026년 12월 ›  (지난 달로는 못 감)
            bool canBack = boardMonth > thisMonth;
            Color c0 = GUI.color;
            if (!canBack) GUI.color = new Color(c0.r, c0.g, c0.b, c0.a * 0.4f);
            if (MaeulPanel.SmallButton(new Rect(x + 2f * K, y, MaeulPanel.SmallButtonW * K, MaeulPanel.SmallButtonH * K), MaeulGui.IconBack, "‹") && canBack)
                boardMonth = boardMonth.AddMonths(-1);
            GUI.color = c0;
            if (NextButton(new Rect(x + w - (2f + MaeulPanel.SmallButtonW) * K, y, MaeulPanel.SmallButtonW * K, MaeulPanel.SmallButtonH * K)))
                boardMonth = boardMonth.AddMonths(1);
            GUI.Label(new Rect(x, y, w, 20f * K), boardMonth.Year + "년 " + boardMonth.Month + "월", MaeulPanel.Bold);
            y += 22f * K;

            float cw = w / 7f;
            for (int i = 0; i < 7; i++)
            {
                Color ink = i == 0 ? SundayInk : i == 6 ? SaturdayInk : MaeulGui.MutedInk;
                DrawInk(new Rect(x + i * cw, y, cw, 16f * K), WeekdayNames[i], ink);
            }
            y += 18f * K;

            // 그날 일정 종류 (점): 마감 분홍, 회의 보라
            int days = DateTime.DaysInMonth(boardMonth.Year, boardMonth.Month);
            int offset = (int)boardMonth.DayOfWeek;
            bool[] hasDeadline = new bool[days + 1], hasMeeting = new bool[days + 1];
            foreach (Schedule s in Team.Schedules)
            {
                if (s.StartAt.Year != boardMonth.Year || s.StartAt.Month != boardMonth.Month) continue;
                if (s.IsMeeting) hasMeeting[s.StartAt.Day] = true; else hasDeadline[s.StartAt.Day] = true;
            }

            for (int d = 1; d <= days; d++)
            {
                int index = offset + d - 1, row = index / 7, col = index % 7;
                Rect cell = new Rect(x + col * cw, y + row * 22f * K, cw, 20f * K);
                Rect box = new Rect(Mathf.Round(cell.center.x - 18f * K), cell.y, 36f * K, 20f * K);
                DateTime date = boardMonth.AddDays(d - 1);
                bool past = date < today, selected = date == boardDate.Date, isToday = date == today;
                if (selected) GUI.Box(box, GUIContent.none, MaeulPanel.NoFixed(MaeulGui.ButtonOn));
                else if (isToday) GUI.Box(box, GUIContent.none, MaeulGui.DayToday);
                Color ink = selected ? Color.white : past ? new Color(0.72f, 0.69f, 0.67f) :
                    col == 0 ? SundayInk : col == 6 ? SaturdayInk : panelInk.normal.textColor;
                DrawInk(new Rect(cell.x, cell.y - 1f * K, cell.width, cell.height), d.ToString(), ink);

                int dots = (hasDeadline[d] ? 1 : 0) + (hasMeeting[d] ? 1 : 0);
                if (dots > 0)
                {
                    float ds = MaeulGui.DayDot != null ? MaeulGui.DayDot.width : 4f * K;
                    float dx = Mathf.Round(cell.center.x - (dots * ds + (dots - 1) * 1f * K) / 2f);
                    float dy = cell.y + 16f * K;
                    if (hasDeadline[d]) { Dot(new Rect(dx, dy, ds, ds), DeadlineTint); dx += ds + 1f * K; }
                    if (hasMeeting[d]) Dot(new Rect(dx, dy, ds, ds), MeetingTint);
                }
                if (!past && GUI.Button(box, GUIContent.none, GUIStyle.none)) boardDate = date;
            }
            return y + (CalendarWeeks(boardMonth) * 22f - 2f) * K;
        }

        void DrawInk(Rect r, string text, Color ink)
        {
            Color old = panelInkCenter.normal.textColor;
            panelInkCenter.normal.textColor = ink;
            GUI.Label(r, text, panelInkCenter);
            panelInkCenter.normal.textColor = old;
        }

        static void Dot(Rect r, Color tint)
        {
            Color c = GUI.color;
            GUI.color = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a);
            GUI.DrawTexture(r, MaeulGui.DayDot != null ? MaeulGui.DayDot : Texture2D.whiteTexture);
            GUI.color = c;
        }

        /// <summary>› 버튼: ‹ 아이콘을 좌우로 뒤집어 그림</summary>
        bool NextButton(Rect r)
        {
            Texture2D icon = MaeulGui.IconBack;
            if (icon == null) return MaeulPanel.SmallButton(r, null, "›");
            bool hit = GUI.Button(r, GUIContent.none, MaeulPanel.NoFixed(MaeulGui.Button));
            float w = icon.width, h = icon.height;
            GUI.DrawTextureWithTexCoords(new Rect(Mathf.Round(r.center.x - w / 2f), Mathf.Round(r.center.y - h / 2f), w, h), icon, new Rect(1f, 0f, -1f, 1f));
            return hit;
        }

        // ───────────── 쪽지 쓰기 (팀원 집을 누르면 바로) ─────────────

        void DrawHouseClicks(Camera camera)
        {
            foreach (House house in houses.Values)
            {
                if (house.Member.IsMe) continue;
                if (GUI.Button(HouseScreenRect(camera, house), new GUIContent("", house.Member.Name + "에게 쪽지"), GUIStyle.none))
                    OpenMailComposer(house.Member.Id, "note");
            }
        }

        readonly List<MemberState> mailNames = new List<MemberState>(6);

        void DrawMailComposer(Camera cam)
        {
            EnsureBoardStyles();
            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 24f + MaeulPanel.Gap + MaeulPanel.SectionH + 2f + 72f +
                           MaeulPanel.Gap + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            float wx = houses.TryGetValue(mailDraft.RecipientId, out House target) ? target.Root.position.x : BoardX;
            Rect panel = VillagePanel(cam, height, wx);
            bool back, close;
            MaeulPanel.Frame(panel, "쪽지 쓰기", MaeulGui.IconPencil, false, out back, out close);
            if (close) { CloseMailComposer(); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = MaeulPanel.SectionLabel(panel, panel.y + MaeulPanel.ContentTop * K, "받는 사람");
            mailNames.Clear();
            foreach (MemberState m in Team.Members) if (!m.IsMe && houses.ContainsKey(m.Id)) mailNames.Add(m);
            float nw = mailNames.Count == 0 ? 0f : Mathf.Min(76f * K, Mathf.Floor((w - (mailNames.Count - 1) * 6f * K) / mailNames.Count));
            for (int i = 0; i < mailNames.Count; i++)
            {
                bool on = mailNames[i].Id == mailDraft.RecipientId;
                if (GUI.Button(new Rect(x + i * (nw + 6f * K), y, nw, 24f * K), mailNames[i].Name, MaeulPanel.NoFixed(on ? MaeulGui.ButtonOn : MaeulGui.Button)))
                    mailDraft.RecipientId = mailNames[i].Id;
            }
            y += (24f + MaeulPanel.Gap) * K;

            y = MaeulPanel.SectionLabel(panel, y, "쪽지 내용");
            if (focusMailInput) { focusBoardInput = true; focusMailInput = false; }
            mailDraft.Text = TextBoxWithCounter(new Rect(x, y, w, 72f * K), mailDraft.Text, true);
            y += (72f + MaeulPanel.Gap) * K;

            bool hasRecipient = houses.ContainsKey(mailDraft.RecipientId);
            bool ok = hasRecipient && !string.IsNullOrWhiteSpace(mailDraft.Text) && mailDraft.Text.Length <= TeamLimits.MaxTextLength;
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", "보내기", ok);
            if (hit == 1 || (hit == 2 && TryStartMailDelivery(mailDraft.RecipientId, "note", mailDraft.Text.Trim())))
                CloseMailComposer();
        }
    }
}
