// ─────────────────────────────────────────────────────────────
// MyStatusLink.cs  —  "내 상태"를 팀(TeamLink)에 올리는 곳
//
//  · 자동 상태: 작업 중 → work, 쉬는 중 → rest, 자리 비움 → away
//  · 컴퓨터 밖 상태: 독서(read)·오프라인 작업(offline)·대면 회의(meet) + 끝나는 시각
//      키보드·마우스를 안 만져도 끝나는 시각까지 그 상태로 둔다.
//      끝나면(또는 일찍 돌아오면) 엘프가 "어디까지 했어?" 한 줄을 묻는다. 답은 이 컴퓨터에만 기록.
//  · 과제 모드 켜짐/꺼짐도 올린다 (어떤 앱을 막는지는 안 올림)
//  · 팀이 정한 광장 회의(회의 일정)로 '회의 중'이 되면 그동안은 덮어쓰지 않는다.
//    12/15 광장의 [회의 나가기]를 누른 회의(MyMeeting.LeftId)는 빼고 원래 상태로 둔다
//
//  팀원에게 가는 건 상태 코드와 끝나는 시각뿐이다. 앱 이름·창 제목·파일 경로는 보내지 않는다.
// ─────────────────────────────────────────────────────────────
using System;
using System.IO;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul
{
    public class MyStatusLink : MonoBehaviour
    {
        /// <summary>컴퓨터 밖 상태 코드 (read / offline / meet). 아니면 null</summary>
        public string OffKind { get; private set; }
        public DateTime OffUntil { get; private set; }
        public bool OffActive { get { return OffKind != null; } }

        /// <summary>"어디까지 했어?"를 물어야 하면 true (ElfMenu가 엘프가 나와 있을 때 묻는다)</summary>
        public bool PendingAsk { get; private set; }
        public string AskQuestion { get; private set; }

        /// <summary>답을 적어 두는 파일 (이 컴퓨터에만)</summary>
        public static string LogPath { get { return Path.Combine(Application.persistentDataPath, "my_log.txt"); } }

        string askKind, lastPushed;
        int offMinutes, askMinutes;
        float tick;

        ITeamLink Team { get { return MaeulLinks.Team; } }

        void Start()
        {
            MyMeeting.Changed += Push;
            DesktopState.Current.FocusModeChanged += OnFocusChanged;
            if (Team != null) Team.SetMyFocusMode(DesktopState.Current.FocusMode);
            Push();
        }

        void OnDestroy()
        {
            MyMeeting.Changed -= Push;
            DesktopState.Current.FocusModeChanged -= OnFocusChanged;
        }

        void OnFocusChanged(bool on)
        {
            if (Team != null) Team.SetMyFocusMode(on);
        }

        void Update()
        {
            tick += Time.unscaledDeltaTime;
            if (tick < 1f) return;
            tick = 0f;

            if (OffActive && DateTime.Now >= OffUntil) EndOff(false);
            Push();
        }

        // ───────────── 컴퓨터 밖 상태 ─────────────

        public static string OffName(string kind)
        {
            if (kind == StatusCode.Read) return "독서";
            if (kind == StatusCode.Offline) return "오프라인 작업";
            if (kind == StatusCode.Meet) return "대면 회의";
            return kind;
        }

        public static int DefaultMinutes(string kind)
        {
            return kind == StatusCode.Read ? 30 : 60;
        }

        public void StartOff(string kind, int minutes)
        {
            if (kind != StatusCode.Read && kind != StatusCode.Offline && kind != StatusCode.Meet) return;
            minutes = Mathf.Clamp(minutes, 1, 8 * 60);
            OffKind = kind;
            offMinutes = minutes;
            OffUntil = DateTime.Now.AddMinutes(minutes);
            PendingAsk = false;
            DesktopState.AddLog("컴퓨터 밖: " + OffName(kind) + " " + minutes + "분 (~" + OffUntil.ToString("HH:mm") + ")");
            if (MaeulLinks.Village != null && Team != null) MaeulLinks.Village.ShowCountdown(Team.MyId, OffUntil);
            Push();
        }

        /// <summary>정한 시간보다 일찍 돌아왔을 때</summary>
        public void BackEarly()
        {
            if (OffActive) EndOff(true);
        }

        void EndOff(bool early)
        {
            string kind = OffKind;
            OffKind = null;
            DesktopState.AddLog("컴퓨터 밖 끝: " + OffName(kind) + (early ? " (일찍 돌아옴)" : ""));
            if (MaeulLinks.Village != null && Team != null) MaeulLinks.Village.ShowCountdown(Team.MyId, null);
            Push();

            askKind = kind;
            askMinutes = offMinutes;
            AskQuestion = kind == StatusCode.Read ? "어디까지 읽었어?"
                        : kind == StatusCode.Meet ? "회의 어땠어? 정한 거 있어?"
                        : "어디까지 했어?";
            PendingAsk = true;
        }

        /// <summary>답 없이 넘어갈 때 (아무 말도 안 함)</summary>
        public void SkipAsk() { PendingAsk = false; }

        /// <summary>"어디까지 했어?" 답. null이나 빈칸이면 건너뛰기</summary>
        public void AnswerAsk(string text)
        {
            PendingAsk = false;
            text = text == null ? "" : text.Trim();
            if (text.Length == 0)
            {
                ElfSpeech.Say("알겠어! 다시 같이 하자", 2f);
                return;
            }
            if (text.Length > TeamLimits.MaxTextLength) text = text.Substring(0, TeamLimits.MaxTextLength);
            try
            {
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + OffName(askKind) + " " + askMinutes + "분  " + text.Replace('\n', ' ');
                File.AppendAllText(LogPath, line + Environment.NewLine);
                ElfSpeech.Say("기록해 뒀어. 고생했어!", 2.5f);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[마을] 기록 저장 실패: " + e.Message);
                ElfSpeech.Say("기록을 못 했어 ㅠ", 2f);
            }
        }

        // ───────────── 팀에 올리기 ─────────────

        public static string Code(WorkStatus s)
        {
            switch (s)
            {
                case WorkStatus.Working: return StatusCode.Work;
                case WorkStatus.Away: return StatusCode.Away;
                default: return StatusCode.Rest;
            }
        }

        /// <summary>지금 팀에 보여야 할 내 상태</summary>
        public string Wanted { get { return OffActive ? OffKind : Code(DesktopState.Current.Status); } }

        void Push()
        {
            ITeamLink t = Team;
            if (t == null) return;
            MemberState me = t.GetMember(t.MyId);
            if (me == null) return;

            string want = Wanted;

            // 팀이 정한 광장 회의 중이면 (내가 올린 '회의 중'이 아니면) 회의가 끝날 때까지 기다린다
            if (!OffActive && StatusCode.AtComputer(want))
            {
                foreach (var schedule in t.Schedules)
                {
                    if (schedule.IsMeeting && schedule.StartAt <= DateTime.Now && DateTime.Now < schedule.EndAt &&
                        !MyMeeting.HasLeft(schedule))
                    {
                        want = StatusCode.Meet;
                        break;
                    }
                }
            }

            DateTime? until = OffActive ? (DateTime?)OffUntil : null;

            // 12/15 회의 패널을 띄워 둔 동안은 무조건 "회의 중" (끝 시각 없음 = 마을 모닥불에 앉는 표시)
            if (MyMeeting.InCall) { want = StatusCode.Meet; until = null; }
            if (me.Status == want && (Nullable.Equals(me.StatusUntil, until) || (me.StatusUntil.HasValue && until.HasValue && Math.Abs((me.StatusUntil.Value - until.Value).TotalMilliseconds) < 1)))
            {
                lastPushed = want;
                return;
            }
            t.SetMyStatus(want, until);
            lastPushed = want;
        }
    }
}
