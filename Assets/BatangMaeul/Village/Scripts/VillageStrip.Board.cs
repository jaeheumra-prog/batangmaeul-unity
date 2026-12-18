// ─────────────────────────────────────────────────────────────
// VillageStrip.Board.cs  —  팀 게시판 창 + 쪽지 쓰기 창 (12/13 채영 시안 6~9, 12/15 수정)
//
//  마을 게시판을 누르면 창이 열린다. 첫 화면 → 공지 올리기 / 마감 추가 / 회의 잡기는 같은 창 안에서 화면만 바뀐다.
//   · 첫 화면: 할 일 버튼 3개(맨 위) / 공지: 최근 2장 (12/15 여러 개 · 더 있으면 [모두 보기]) / 다가오는 일정 3개
//   · 공지 쪽지: 글쓴이 · 날짜, 확인 체크 + 확인 수. 12/15 내가 올린 공지에는 [고치기][지우기] (지우기는 한 번 더 물음)
//   · 다가오는 일정: 내가 잡은 일정은 줄을 누르면 고치기 (마감·회의 창이 채워진 채로 열림, 왼쪽 아래 [지우기])
//   · 공지 올리기: 칸 안 오른쪽 아래 남은 글자 수. 올리면 엘프가 확성기로 알림
//   · 마감 추가 · 회의 잡기: 같은 달력 (오늘 = 빨간 테두리, 고른 날 = 초록, 지난 날 = 흐리게 못 고름, 일정 있는 날 = 점)
//     12/15 회의 시작은 자유롭게: [−] 16:05 [+] 5분씩, 시각 칸에 직접 입력(14:20), [지금] = 바로 시작
//     길이 30분 / 1시간 / 1시간 반 / 2시간, 정한 내용 한 줄, 회의방 링크 줄 ([넣기]/[바꾸기] → 회의방 링크 창)
//   · ‹ 와 [취소]는 첫 화면으로, × 는 창 닫기. 쓰던 내용은 버린다. 하기 버튼은 채울 칸이 비면 회색
//  쪽지 쓰기: 팀원 집을 누르면 바로 열린다 (12/13 엽서는 없앰). 같은 나무 액자 틀
//  12/15 창 크기: MaeulPanel.BeginScaled (넉넉한 화면에서 1.5배·2배)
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
        const string MeetingTimeName = "VillageMeetingTime";
        const int HomeNotices = 2;      // 12/15 첫 화면에 보이는 공지 수 (나머지는 '모두 보기')
        const int NoticesPerPage = 3;   // '모두 보기' 한 쪽에 보이는 공지 수
        const int MeetingStep = 5;      // 12/15 회의 시작 [−][+] 단위 (분)

        DateTime boardMonth;              // 달력에 보이는 달 (1일)
        int meetingStartMin = 16 * 60;    // 회의 시작 (자정부터 분)
        int meetingLength = 60;
        bool focusBoardInput;
        GUIStyle boardInput, boardArea, panelInk, panelInkCenter, timeInput;

        // 12/15 고치기·지우기
        int editingNoticeId = -1, editingScheduleId = -1, confirmNoticeId = -1, noticePage;
        bool confirmScheduleDelete;
        string meetingTimeText = "16:00", meetingUrlDraft = "";
        BoardForm linkReturnForm = BoardForm.None;

        float K { get { return MaeulGui.K; } }

        // ───────────── 열고 닫기 ─────────────

        void SetBoardForm(BoardForm form)
        {
            boardForm = form;
            boardDraft = "";
            editingNoticeId = -1;
            editingScheduleId = -1;
            confirmNoticeId = -1;
            confirmScheduleDelete = false;
            boardDate = DateTime.Today;
            if (form == BoardForm.Deadline) boardDate = DateTime.Today.AddDays(1);
            if (form == BoardForm.Meeting)
            {
                // 12/15 시작은 5분 단위로 자유롭게. 처음 값 = 지금 바로 다음 5분
                DateTime now = DateTime.Now;
                DateTime next = now.Date.AddMinutes((Math.Floor(now.TimeOfDay.TotalMinutes / MeetingStep) + 1) * MeetingStep);
                boardDate = next.Date;
                meetingStartMin = (int)next.TimeOfDay.TotalMinutes;
                meetingLength = 60;
            }
            if (form == BoardForm.NoticeList) noticePage = 0;
            meetingTimeText = TimeText(meetingStartMin);
            boardMonth = new DateTime(boardDate.Year, boardDate.Month, 1);
            focusBoardInput = form == BoardForm.Notice || form == BoardForm.Deadline || form == BoardForm.Meeting || form == BoardForm.MeetingLink;
            GUI.FocusControl(null);
            SyncMailIme();
        }

        void CloseBoard()
        {
            boardOpen = false;
            SetBoardForm(BoardForm.None);
        }

        /// <summary>12/15 내 공지를 고치는 창 (내용이 채워진 채로)</summary>
        void OpenNoticeEdit(Notice n)
        {
            SetBoardForm(BoardForm.Notice);
            editingNoticeId = n.Id;
            boardDraft = n.Text ?? "";
        }

        /// <summary>12/15 내 마감·회의를 고치는 창 (내용이 채워진 채로, 왼쪽 아래 [지우기])</summary>
        void OpenScheduleEdit(Schedule s)
        {
            SetBoardForm(s.IsMeeting ? BoardForm.Meeting : BoardForm.Deadline);
            editingScheduleId = s.Id;
            boardDraft = s.Title ?? "";
            boardDate = s.StartAt.Date;
            boardMonth = new DateTime(boardDate.Year, boardDate.Month, 1);
            if (s.IsMeeting)
            {
                meetingStartMin = (int)s.StartAt.TimeOfDay.TotalMinutes;
                meetingLength = Math.Max(1, s.DurationMin);
                meetingTimeText = TimeText(meetingStartMin);
            }
        }

        /// <summary>12/15 회의방 링크 창. 닫으면 back 화면으로 (회의 잡기에서 왔으면 쓰던 내용 그대로)</summary>
        void OpenMeetingLink(BoardForm back)
        {
            boardOpenBeforeLink = boardOpen;   // 광장에서 바로 열었으면 false → 닫을 때 창도 닫음
            boardOpen = true;
            boardForm = BoardForm.MeetingLink;
            linkReturnForm = back;
            meetingUrlDraft = Team.MeetingUrl ?? "";
            focusBoardInput = true;
            GUI.FocusControl(null);
            SyncMailIme();
        }

        void CloseMeetingLink()
        {
            boardForm = linkReturnForm;
            linkReturnForm = BoardForm.None;
            GUI.FocusControl(null);
            if (boardForm == BoardForm.None && !boardOpen) return;
            SyncMailIme();
        }

        Schedule FindSchedule(int id)
        {
            foreach (Schedule s in Team.Schedules) if (s.Id == id) return s;
            return null;
        }

        Notice FindNotice(int id)
        {
            foreach (Notice n in Team.Notices) if (n.Id == id) return n;
            return null;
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
            timeInput = new GUIStyle(MaeulGui.InputBox) { wordWrap = false, alignment = TextAnchor.MiddleCenter };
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
                case BoardForm.NoticeList: DrawNoticeList(cam); break;
                case BoardForm.MeetingLink: DrawMeetingLinkForm(cam); break;
                default: DrawBoardHome(cam); break;
            }
        }

        float BoardX { get { return board != null ? board.position.x : MaeulSpace.ToWorldX(MaeulSpace.WorkArea.CenterX); } }

        // ───────────── 첫 화면 ─────────────

        /// <summary>공지 전부, 최근 것부터</summary>
        List<Notice> SortedNotices()
        {
            List<Notice> list = new List<Notice>(Team.Notices);
            list.Sort(CompareNotices);
            return list;
        }

        float NoticeTextWidth { get { return (MaeulPanel.Width - MaeulPanel.Pad * 2f - 24f) * K; } }
        float NoticeLineH { get { return Mathf.Max(16f * K, boardWrap.CalcHeight(new GUIContent("가"), 1000f)); } }

        // 12/16 긴 공지: 접힌 채로는 3줄 + [더 보기 ▾], 누르면 전체 + [접기 ▴] (한 번에 하나만 펼침)
        const int NoticeFoldLines = 3;
        int expandedNoticeId = -1;

        /// <summary>글 전체가 몇 줄인지</summary>
        int NoticeFullLines(Notice n)
        {
            float one = Mathf.Max(1f, boardWrap.CalcHeight(new GUIContent("가"), 1000f));
            return Mathf.Max(1, Mathf.RoundToInt(boardWrap.CalcHeight(new GUIContent(n.Text ?? ""), NoticeTextWidth) / one));
        }

        bool NoticeFoldable(Notice n) { return NoticeFullLines(n) > NoticeFoldLines; }

        /// <summary>지금 보이는 글 줄 수 (접혀 있으면 3줄까지)</summary>
        int NoticeLines(Notice n)
        {
            int full = NoticeFullLines(n);
            return n.Id == expandedNoticeId ? full : Mathf.Min(full, NoticeFoldLines);
        }

        /// <summary>공지 쪽지 높이 (100% 기준 px): 위 6 + 글 줄 (+ 더 보기 줄 16) + 정보 줄 16 + 아래 6</summary>
        float NoticeCardH(Notice n) { return 12f + (NoticeLineH / K) * NoticeLines(n) + (NoticeFoldable(n) ? 16f : 0f) + 16f; }

        void DrawBoardHome(Camera cam)
        {
            List<Notice> notices = SortedNotices();
            List<Schedule> upcoming = UpcomingSchedules(3);
            int shown = Math.Min(HomeNotices, notices.Count);
            float cardsH = 0f;
            for (int i = 0; i < shown; i++) cardsH += NoticeCardH(notices[i]) + (i > 0 ? 6f : 0f);
            float height = MaeulPanel.ContentTop + 28f + MaeulPanel.Gap + MaeulPanel.SectionH + 2f + (shown > 0 ? cardsH : 16f) +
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

            // 공지 (최근 2장, 12/15 여러 개). 더 있으면 머리글 오른쪽 [모두 보기 n]
            float headY = y;
            y = MaeulPanel.SectionLabel(panel, y, "공지");
            if (notices.Count > HomeNotices)
            {
                string all = "모두 보기 " + notices.Count;
                float mw = MaeulPanel.MiniWidth(all);
                if (MaeulPanel.Mini(new Rect(x + w - mw, headY - 1f * K, mw, 18f * K), all)) { SetBoardForm(BoardForm.NoticeList); return; }
            }
            if (shown == 0)
            {
                GUI.Label(new Rect(x, y, w, 16f * K), "올라온 공지가 없어요", MaeulPanel.Muted);
                y += 16f * K;
            }
            for (int i = 0; i < shown; i++)
            {
                if (i > 0) y += 6f * K;
                float ch = NoticeCardH(notices[i]) * K;
                if (DrawNoticeCard(new Rect(x, y, w, ch), notices[i])) return;
                y += ch;
            }
            y += MaeulPanel.Gap * K;

            // 다가오는 일정 (가까운 날짜 순 3개). 12/15 내가 잡은 일정은 줄을 누르면 고치기
            y = MaeulPanel.SectionLabel(panel, y, "다가오는 일정");
            if (upcoming.Count == 0) GUI.Label(new Rect(x, y, w, 20f * K), "다가오는 일정이 없어요", MaeulPanel.Muted);
            foreach (Schedule s in upcoming)
            {
                if (DrawScheduleRow(new Rect(x, y, w, 20f * K), s)) return;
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

        /// <summary>공지 쪽지 한 장. 화면을 바꿨으면(고치기) true → 그리기를 멈춘다</summary>
        bool DrawNoticeCard(Rect r, Notice notice)
        {
            GUI.Box(r, GUIContent.none, MaeulGui.Card);
            float pad = 12f * K, lineH = NoticeLineH;
            int lines = NoticeLines(notice);
            Rect textRect = new Rect(r.x + pad, r.y + 6f * K, r.width - pad * 2f, lineH * lines);
            GUI.Label(textRect, notice.Text, boardWrap);
            float metaY = r.y + 6f * K + lineH * lines;
            // 12/16 3줄 넘는 공지: 글이나 [더 보기]를 누르면 전체 / 다시 누르면 접기
            if (NoticeFoldable(notice))
            {
                bool open = notice.Id == expandedNoticeId;
                string more = open ? "접기 ▴" : "… 더 보기 ▾";
                Rect moreRect = new Rect(r.x + pad, metaY, r.width - pad * 2f, 16f * K);
                GUI.Label(moreRect, more, MaeulPanel.MutedRight);
                if (GUI.Button(Rect.MinMaxRect(textRect.xMin, textRect.yMin, textRect.xMax, moreRect.yMax),
                        new GUIContent("", open ? "접기" : "전체 보기"), GUIStyle.none))
                    expandedNoticeId = open ? -1 : notice.Id;
                metaY += 16f * K;
            }
            float left = r.x + pad, right = r.xMax - pad;
            bool mineNotice = notice.AuthorId == Team.MyId;
            float bh = 18f * K, by = Mathf.Round(metaY + 8f * K - bh / 2f);

            // 12/15 지우기 확인 줄
            if (confirmNoticeId == notice.Id)
            {
                GUI.Label(new Rect(left, metaY, r.width / 2f, 16f * K), "이 공지를 지울까요?", panelInk);
                float nw = MaeulPanel.MiniWidth("아니요"), dw = MaeulPanel.MiniWidth("지우기");
                if (MaeulPanel.Mini(new Rect(right - nw, by, nw, bh), "아니요")) confirmNoticeId = -1;
                if (MaeulPanel.Mini(new Rect(right - nw - 4f * K - dw, by, dw, bh), "지우기", true))
                {
                    Team.DeleteNotice(notice.Id);
                    confirmNoticeId = -1;
                    Say("공지를 지웠어요");
                }
                return false;
            }

            // 확인 체크 + 확인 수. 내가 아직 안 눌렀으면 흐린 체크 → 누르면 확인
            string count = "확인 " + notice.CheckedBy.Count + "/" + Team.Members.Count;
            float cw = MaeulPanel.Muted.CalcSize(new GUIContent(count)).x;
            float cs = MaeulGui.IconCheck != null ? MaeulGui.IconCheck.width : 14f * K;
            Rect countRect = new Rect(right - cw, metaY, cw, 16f * K);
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

            // 12/15 내가 올린 공지: [고치기][지우기]
            float metaRight = checkRect.x - 6f * K;
            if (mineNotice)
            {
                float dw = MaeulPanel.MiniWidth("지우기"), ew = MaeulPanel.MiniWidth("고치기");
                if (MaeulPanel.Mini(new Rect(metaRight - dw, by, dw, bh), "지우기")) confirmNoticeId = notice.Id;
                if (MaeulPanel.Mini(new Rect(metaRight - dw - 4f * K - ew, by, ew, bh), "고치기")) { OpenNoticeEdit(notice); return true; }
                metaRight -= dw + ew + 10f * K;
            }

            // 글쓴이 · 날짜 (이름이 길면 줄임표)
            string date = " · " + notice.CreatedAt.Month + "/" + notice.CreatedAt.Day;
            float dateW = MaeulPanel.Muted.CalcSize(new GUIContent(date)).x;
            string author = MaeulPanel.Fit(Team.GetMember(notice.AuthorId)?.Name ?? "팀원", MaeulPanel.Muted, Mathf.Max(20f * K, metaRight - left - dateW));
            GUI.Label(new Rect(left, metaY, Mathf.Max(0f, metaRight - left), 16f * K), author + date, MaeulPanel.Muted);
            return false;
        }

        // ───────────── 12/15 공지 모두 보기 ─────────────

        void DrawNoticeList(Camera cam)
        {
            List<Notice> notices = SortedNotices();
            int pages = Math.Max(1, (notices.Count + NoticesPerPage - 1) / NoticesPerPage);
            noticePage = Mathf.Clamp(noticePage, 0, pages - 1);
            int first = noticePage * NoticesPerPage, last = Math.Min(notices.Count, first + NoticesPerPage);
            float cardsH = 0f;
            for (int i = first; i < last; i++) cardsH += NoticeCardH(notices[i]) + (i > first ? 6f : 0f);
            float height = MaeulPanel.ContentTop + (last > first ? cardsH : 16f) + MaeulPanel.Gap + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, "공지 " + notices.Count + "개", null, true, out back, out close);
            if (close) { CloseBoard(); return; }
            if (back) { SetBoardForm(BoardForm.None); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = panel.y + MaeulPanel.ContentTop * K;
            if (last <= first) { GUI.Label(new Rect(x, y, w, 16f * K), "올라온 공지가 없어요", MaeulPanel.Muted); y += 16f * K; }
            for (int i = first; i < last; i++)
            {
                if (i > first) y += 6f * K;
                float ch = NoticeCardH(notices[i]) * K;
                if (DrawNoticeCard(new Rect(x, y, w, ch), notices[i])) return;
                y += ch;
            }
            y += MaeulPanel.Gap * K;

            // 쪽 넘기기 ‹ 1/3 ›
            float bh = MaeulPanel.ButtonH * K, bw = 40f * K;
            string label = (noticePage + 1) + " / " + pages;
            float lw = 56f * K, cx = panel.center.x;
            Color c0 = GUI.color;
            if (noticePage == 0) GUI.color = new Color(c0.r, c0.g, c0.b, c0.a * 0.4f);
            if (GUI.Button(new Rect(cx - lw / 2f - bw, y, bw, bh), "‹", MaeulPanel.NoFixed(MaeulGui.Button)) && noticePage > 0) { noticePage--; confirmNoticeId = -1; }
            GUI.color = noticePage >= pages - 1 ? new Color(c0.r, c0.g, c0.b, c0.a * 0.4f) : c0;
            if (GUI.Button(new Rect(cx + lw / 2f, y, bw, bh), "›", MaeulPanel.NoFixed(MaeulGui.Button)) && noticePage < pages - 1) { noticePage++; confirmNoticeId = -1; }
            GUI.color = c0;
            GUI.Label(new Rect(cx - lw / 2f, y, lw, bh), label, panelInkCenter);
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

        static string TimeText(int minutes) { return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00"); }

        /// <summary>12/15 "14:20" · "9:05" · "1420" → 자정부터 분</summary>
        static bool TryParseTime(string text, out int minutes)
        {
            minutes = 0;
            if (string.IsNullOrEmpty(text)) return false;
            text = text.Trim().Replace("：", ":").Replace(".", ":").Replace(" ", "");
            int h, m;
            int colon = text.IndexOf(':');
            if (colon >= 0)
            {
                if (!int.TryParse(text.Substring(0, colon), out h) || !int.TryParse(text.Substring(colon + 1), out m)) return false;
            }
            else
            {
                int v;
                if (text.Length < 3 || text.Length > 4 || !int.TryParse(text, out v)) return false;
                h = v / 100; m = v % 100;
            }
            if (h < 0 || h > 23 || m < 0 || m > 59) return false;
            minutes = h * 60 + m;
            return true;
        }

        /// <summary>일정 한 줄. 12/15 내가 잡은 일정이면 줄을 눌러 고치기 (화면을 바꿨으면 true)</summary>
        bool DrawScheduleRow(Rect r, Schedule s)
        {
            bool mine = s.AuthorId == Team.MyId;
            if (mine && r.Contains(Event.current.mousePosition) && MaeulGui.RowHover != null)
                GUI.Box(new Rect(r.x - 4f * K, r.y, r.width + 8f * K, r.height), GUIContent.none, MaeulGui.RowHover);
            string tag = DayTag(s.StartAt);
            float cw = MaeulPanel.ChipWidth(tag);
            float ch = 16f * K;
            MaeulPanel.ChipLabel(new Rect(r.x, Mathf.Round(r.center.y - ch / 2f), cw, ch), tag, s.IsMeeting ? MeetingTint : DeadlineTint);
            string date = s.StartAt.Month + "/" + s.StartAt.Day + " (" + WeekdayNames[(int)s.StartAt.DayOfWeek] + ")";
            float dw = MaeulPanel.Muted.CalcSize(new GUIContent(date)).x;
            GUI.Label(new Rect(r.xMax - dw, r.y, dw, r.height), date, MaeulPanel.MutedRight);
            float ew = 0f;
            if (mine)
            {
                const string edit = "고치기 ›";
                ew = MaeulPanel.Muted.CalcSize(new GUIContent(edit)).x + 8f * K;
                GUI.Label(new Rect(r.xMax - dw - ew, r.y, ew - 6f * K, r.height), edit, MaeulPanel.MutedRight);
            }
            string title = s.IsMeeting ? s.Title + " " + s.StartAt.ToString("HH:mm") : s.Title;
            GUI.Label(new Rect(r.x + cw + 8f * K, r.y, r.width - cw - 16f * K - dw - ew, r.height), title, panelInk);
            if (mine && GUI.Button(r, new GUIContent("", "눌러서 고치기"), GUIStyle.none)) { OpenScheduleEdit(s); return true; }
            return false;
        }

        // ───────────── 공지 올리기 / 고치기 ─────────────

        void DrawNoticeForm(Camera cam)
        {
            bool editing = editingNoticeId >= 0;
            Notice original = editing ? FindNotice(editingNoticeId) : null;
            if (editing && original == null) { SetBoardForm(BoardForm.None); return; }   // 그새 지워짐

            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 72f + 4f + 56f + 4f + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, editing ? "공지 고치기" : "공지 올리기", null, true, out back, out close);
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
            GUI.Label(new Rect(panel.x + 76f * K, y + 11f * K, w, 16f * K), editing ? "고치면 게시판 공지가" : "올리면 엘프가 확성기로", MaeulPanel.Muted);
            GUI.Label(new Rect(panel.x + 76f * K, y + 27f * K, w, 16f * K), editing ? "바로 바뀌어요." : "모두에게 알려 줘요.", MaeulPanel.Muted);
            y += (56f + 4f) * K;

            string text = boardDraft.Trim();
            bool ok = text.Length > 0 && boardDraft.Length <= TeamLimits.MaxTextLength && (!editing || text != original.Text);
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", editing ? "고치기" : "올리기", ok);
            if (hit == 1) { SetBoardForm(BoardForm.None); return; }
            if (hit == 2)
            {
                if (editing) { Team.EditNotice(original.Id, text); Say("공지를 고쳤어요"); }
                else { Team.PostNotice(text); Say("공지를 올렸어요"); }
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

        /// <summary>12/15 고치는 중이면 아래 버튼 줄 왼쪽에 [지우기] → [정말 지우기]. 지웠으면 true</summary>
        bool ScheduleDeleteButton(Rect panel, float y, Schedule s)
        {
            if (s == null) return false;
            string label = confirmScheduleDelete ? "정말 지우기" : "지우기";
            float bw = Mathf.Max(MaeulPanel.ButtonW * K, MaeulPanel.MiniWidth(label) + 8f * K);
            Rect r = new Rect(panel.x + MaeulPanel.Pad * K, y, bw, MaeulPanel.ButtonH * K);
            if (!GUI.Button(r, label, MaeulPanel.NoFixed(confirmScheduleDelete ? MaeulGui.ButtonOn : MaeulGui.Button))) return false;
            if (!confirmScheduleDelete) { confirmScheduleDelete = true; return false; }
            Team.DeleteSchedule(s.Id);
            Say((s.IsMeeting ? "회의를" : "마감을") + " 지웠어요");
            nextMeetingCheck = 0f;
            nextDeadlineCheck = 0f;
            SetBoardForm(BoardForm.None);
            return true;
        }

        // ───────────── 마감 추가 / 고치기 ─────────────

        void DrawDeadlineForm(Camera cam)
        {
            bool editing = editingScheduleId >= 0;
            Schedule original = editing ? FindSchedule(editingScheduleId) : null;
            if (editing && original == null) { SetBoardForm(BoardForm.None); return; }

            int weeks = CalendarWeeks(boardMonth);
            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 24f + MaeulPanel.Gap + MaeulPanel.SectionH + 2f +
                           CalendarHeight(weeks) + MaeulPanel.Gap + 16f + MaeulPanel.Gap + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, editing ? "마감 고치기" : "마감 추가", null, true, out back, out close);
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
            if (editing && ScheduleDeleteButton(panel, y, original)) return;
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", editing ? "고치기" : "추가하기", ok);
            if (hit == 1) { SetBoardForm(BoardForm.None); return; }
            if (hit == 2)
            {
                DateTime due = boardDate.Date.AddHours(23).AddMinutes(59);
                if (editing) { Team.EditSchedule(original.Id, title, due, 0); Say("마감을 고쳤어요"); }
                else Team.AddSchedule("deadline", title, due, 0);
                nextDeadlineCheck = 0f;
                SetBoardForm(BoardForm.None);
            }
        }

        // ───────────── 회의 잡기 / 고치기 ─────────────

        void DrawMeetingForm(Camera cam)
        {
            bool editing = editingScheduleId >= 0;
            Schedule original = editing ? FindSchedule(editingScheduleId) : null;
            if (editing && original == null) { SetBoardForm(BoardForm.None); return; }

            int weeks = CalendarWeeks(boardMonth);
            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 24f + MaeulPanel.Gap + MaeulPanel.SectionH + 2f +
                           CalendarHeight(weeks) + MaeulPanel.Gap + 24f + MaeulPanel.Gap + 24f + MaeulPanel.Gap + 28f + MaeulPanel.Gap +
                           22f + MaeulPanel.Gap + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, BoardX);
            bool back, close;
            MaeulPanel.Frame(panel, editing ? "회의 고치기" : "회의 잡기", null, true, out back, out close);
            if (close) { CloseBoard(); return; }
            if (back) { SetBoardForm(BoardForm.None); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = MaeulPanel.SectionLabel(panel, panel.y + MaeulPanel.ContentTop * K, "무슨 회의?");
            boardDraft = TextBoxWithCounter(new Rect(x, y, w, 24f * K), boardDraft, false);
            y += (24f + MaeulPanel.Gap) * K;
            y = MaeulPanel.SectionLabel(panel, y, "언제?");
            y = DrawCalendar(panel, y) + MaeulPanel.Gap * K;

            // 12/15 시작은 자유롭게: [−] 16:05 [+] 5분씩, 시각 칸에 직접 입력, [지금] = 바로 시작
            float cx = x + 44f * K, rowH = 24f * K;
            GUI.Label(new Rect(x, y, 44f * K, rowH), "시작", MaeulPanel.Section);
            int before = meetingStartMin;
            if (GUI.Button(new Rect(cx, y, 28f * K, rowH), "-", MaeulPanel.NoFixed(MaeulGui.Button)))
                meetingStartMin = Math.Max(0, (meetingStartMin - 1) / MeetingStep * MeetingStep);
            Rect timeBox = new Rect(cx + 34f * K, y, 62f * K, rowH);
            GUI.SetNextControlName(MeetingTimeName);
            string typed = GUI.TextField(timeBox, meetingTimeText ?? "", 5, timeInput);
            if (typed != meetingTimeText)
            {
                meetingTimeText = typed;
                int parsed;
                if (TryParseTime(typed, out parsed)) { meetingStartMin = parsed; before = parsed; }
            }
            if (GUI.Button(new Rect(cx + 102f * K, y, 28f * K, rowH), "+", MaeulPanel.NoFixed(MaeulGui.Button)))
                meetingStartMin = Math.Min(23 * 60 + 60 - MeetingStep, (meetingStartMin / MeetingStep + 1) * MeetingStep);
            GUI.Label(new Rect(cx + 136f * K, y, 40f * K, rowH), MeetingStep + "분씩", MaeulPanel.Muted);
            float nowW = Math.Max(40f * K, MaeulPanel.MiniWidth("지금") + 8f * K);
            if (GUI.Button(new Rect(x + w - nowW, y, nowW, rowH), "지금", MaeulPanel.NoFixed(MaeulGui.Button)))
            {
                DateTime now = DateTime.Now;
                boardDate = now.Date;
                boardMonth = new DateTime(now.Year, now.Month, 1);
                meetingStartMin = (int)now.TimeOfDay.TotalMinutes;
            }
            if (meetingStartMin != before)
            {
                GUI.FocusControl(null);   // 시각 칸이 잡고 있던 글자를 놓아야 새 값이 보임
                meetingTimeText = TimeText(meetingStartMin);
            }
            bool timeOk = TryParseTime(meetingTimeText, out int shownMin) && shownMin == meetingStartMin;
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

            // 정한 내용을 한 줄로 (압정 쪽지). 12/15 지금 시각이면 바로 시작
            DateTime start = boardDate.Date.AddMinutes(meetingStartMin);
            DateTime end = start.AddMinutes(meetingLength);
            DateTime nowTime = DateTime.Now;
            bool keepsRunning = editing && original.StartAt <= nowTime && start == original.StartAt;   // 진행 중인 회의의 길이·제목만 고침
            bool startsNow = start <= nowTime && start > nowTime.AddMinutes(-1);
            bool valid = timeOk && end > nowTime && (start > nowTime || startsNow || keepsRunning);
            Rect card = new Rect(x, y, w, 28f * K);
            GUI.Box(card, GUIContent.none, MaeulGui.Card);
            string line = KoreanDay(start) + " " + start.ToString("HH:mm") + " - " + end.ToString(end.Date == start.Date ? "HH:mm" : "M/d HH:mm");
            if (!timeOk)
                GUI.Label(new Rect(card.x + 14f * K, card.y, card.width - 28f * K, card.height), "시각을 14:20처럼 적어 주세요", MaeulPanel.Muted);
            else if (valid)
            {
                GUI.Label(new Rect(card.x + 14f * K, card.y, card.width - 70f * K, card.height), line, panelInk);
                string tag = start <= nowTime ? "지금" : DayTag(start);
                float tw = MaeulPanel.ChipWidth(tag);
                MaeulPanel.ChipLabel(new Rect(card.xMax - 12f * K - tw, Mathf.Round(card.center.y - 8f * K), tw, 16f * K), tag, MeetingTint);
            }
            else GUI.Label(new Rect(card.x + 14f * K, card.y, card.width - 28f * K, card.height), "이미 지난 시각이에요. [지금]이나 더 늦은 시각으로", MaeulPanel.Muted);
            y += (28f + MaeulPanel.Gap) * K;

            // 12/15 회의방 링크 줄: 링크가 있어야 회의 때 [회의방 열기]가 켜진다
            string url = Team.MeetingUrl;
            bool hasUrl = !string.IsNullOrWhiteSpace(url);
            string linkButton = hasUrl ? "바꾸기" : "넣기";
            float lbw = MaeulPanel.MiniWidth(linkButton) + 8f * K;
            GUI.Label(new Rect(x, y, 44f * K, 22f * K), "회의방", MaeulPanel.Section);
            string shown = hasUrl ? MaeulPanel.Fit(ShortUrl(url), MaeulPanel.Muted, w - 44f * K - lbw - 6f * K) : "아직 없어요 (회의 때 열 링크)";
            GUI.Label(new Rect(cx, y, w - 44f * K - lbw - 6f * K, 22f * K), MaeulPanel.Fit(shown, MaeulPanel.Muted, w - 44f * K - lbw - 6f * K), MaeulPanel.Muted);
            if (GUI.Button(new Rect(x + w - lbw, y, lbw, 22f * K), linkButton, MaeulPanel.NoFixed(MaeulGui.Button))) { OpenMeetingLink(BoardForm.Meeting); return; }
            y += (22f + MaeulPanel.Gap) * K;

            string title = boardDraft.Trim();
            bool ok = valid && title.Length > 0 && boardDraft.Length <= TeamLimits.MaxTextLength;
            if (editing && ScheduleDeleteButton(panel, y, original)) return;
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", editing ? "고치기" : "회의 잡기", ok);
            if (hit == 1) { SetBoardForm(BoardForm.None); return; }
            if (hit == 2)
            {
                if (editing) { Team.EditSchedule(original.Id, title, start, meetingLength); Say("회의를 고쳤어요"); }
                else Team.AddSchedule("meeting", title, start, meetingLength);
                nextMeetingCheck = 0f;
                SetBoardForm(BoardForm.None);
            }
        }

        static string ShortUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            string s = url.Trim();
            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(8);
            else if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
            return s;
        }

        /// <summary>12/15 "discord.gg/abc" → "https://discord.gg/abc". 링크처럼 안 보이면 null</summary>
        static string NormalizeUrl(string text)
        {
            string s = (text ?? "").Trim();
            if (s.Length == 0) return "";
            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                s = "https://" + s;
            string rest = ShortUrl(s);
            if (rest.Length < 4 || rest.IndexOf('.') <= 0 || rest.IndexOf(' ') >= 0) return null;
            return s;
        }

        // ───────────── 12/15 회의방 링크 ─────────────

        void DrawMeetingLinkForm(Camera cam)
        {
            float height = MaeulPanel.ContentTop + MaeulPanel.SectionH + 2f + 24f + 4f + 16f + 16f + MaeulPanel.Gap + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = VillagePanel(cam, height, boardOpenBeforeLink ? BoardX : PlazaX);
            bool back, close;
            MaeulPanel.Frame(panel, "회의방 링크", MaeulGui.IconTalk, true, out back, out close);
            if (close) { CloseBoard(); return; }
            if (back) { CloseMeetingLinkOrBoard(); return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = MaeulPanel.SectionLabel(panel, panel.y + MaeulPanel.ContentTop * K, "디스코드 · 줌 · 구글 미트 주소");
            GUI.SetNextControlName(BoardInputName);
            meetingUrlDraft = GUI.TextField(new Rect(x, y, w, 24f * K), meetingUrlDraft ?? "", 300, boardInput);
            if (focusBoardInput && Event.current.type == EventType.Repaint) { GUI.FocusControl(BoardInputName); focusBoardInput = false; }
            y += (24f + 4f) * K;
            string url = NormalizeUrl(meetingUrlDraft);
            GUI.Label(new Rect(x, y, w, 16f * K), url == null ? "링크 모양이 아니에요 (예: discord.gg/abcd)" : "회의 때 광장의 [회의방 열기]가 이 링크를 열어요", MaeulPanel.Muted);
            GUI.Label(new Rect(x, y + 16f * K, w, 16f * K), "비우고 저장하면 링크를 지워요", MaeulPanel.Muted);
            y += (32f + MaeulPanel.Gap) * K;

            bool ok = url != null && url != (Team.MeetingUrl ?? "");
            int hit = MaeulPanel.ButtonRow(panel, y, "취소", "저장", ok);
            if (hit == 1) { CloseMeetingLinkOrBoard(); return; }
            if (hit == 2)
            {
                Team.SetMeetingUrl(url);
                Say(url.Length == 0 ? "회의방 링크를 지웠어요" : "회의방 링크를 저장했어요");
                CloseMeetingLinkOrBoard();
            }
        }

        bool boardOpenBeforeLink = true;
        float PlazaX { get { return plaza != null ? plaza.position.x : BoardX; } }

        /// <summary>광장에서 링크 창을 열었으면 창을 닫고, 게시판에서 열었으면 그 화면으로</summary>
        void CloseMeetingLinkOrBoard()
        {
            if (!boardOpenBeforeLink) { boardOpenBeforeLink = true; CloseBoard(); return; }
            CloseMeetingLink();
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
                GUIStyle nameStyle = MaeulPanel.NoFixed(on ? MaeulGui.ButtonOn : MaeulGui.Button);
                // 12/15 이름이 칸보다 길면 줄임표 (칸을 넘어가지 않게)
                string fullName = mailNames[i].Name;
                string label = MaeulPanel.Fit(fullName, nameStyle, nw - 8f * K);
                Rect nameRect = new Rect(x + i * (nw + 6f * K), y, nw, 24f * K);
                if (GUI.Button(nameRect, label, nameStyle))
                    mailDraft.RecipientId = mailNames[i].Id;
                if (Event.current.type == EventType.Repaint && label != fullName && nameRect.Contains(Event.current.mousePosition))
                {
                    Vector2 size = MaeulGui.Tag.CalcSize(new GUIContent(fullName));
                    DrawCenteredTag(fullName, size, nameRect.center.x, nameRect.y - size.y - 2f * K,
                        Screen.width / MaeulPanel.Scale, MaeulGui.Tag);
                }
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
