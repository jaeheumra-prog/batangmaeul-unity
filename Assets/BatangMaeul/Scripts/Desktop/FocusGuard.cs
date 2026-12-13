// ─────────────────────────────────────────────────────────────
// FocusGuard.cs  —  과제 모드: 막아 둔 앱이 앞에 오면 엘프가 창을 내려 준다 (UX 설계 12/11)
//
//  흐름
//   1. 막아 둔 앱이 앞에 옴 → 엘프가 "과제 끝나고 하자!" 하며 미는 동작(Push) → 잠깐 뒤 창 내림(최소화)
//   2. 내린 창을 다시 열면 → "아직 과제 모드야. 5분만 할래?" [5분만] [다시 내려 줘](초록)
//        · [5분만] → "5분 뒤에 다시 올게" — 5분 동안 봐준다. 5분 뒤에도 그 창이 앞에 있으면 다시 물어봄
//        · [다시 내려 줘] → 다시 내림
//        · 답 없이 닫거나(바깥 클릭·Esc) askSeconds 동안 답이 없으면 → 다시 내림 (임시 규칙, 팀 확인 필요)
//  · 1주차 시험용으로 "메모장(Notepad)"을 막아 둠 → 진짜 목록은 엘프 메뉴 '막을 앱 고르기…'에서
//  · 12/13: 진짜 앱은 처음부터 유튜브(브라우저 탭)·게임·런처가 막음으로 체크돼 있다 (FocusDefaults)
//  · 창을 닫거나 프로그램을 끄지 않는다. 최소화만 한다. (작업 날아가면 안 되니까)
//  · 관리자 권한으로 켜진 앱은 윈도우 보안 때문에 못 내릴 수 있다 → 기록에 남김
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul
{
    public class FocusGuard : MonoBehaviour
    {
        [Tooltip("과제 모드 때 내려 줄 앱 실행 파일 이름 (.exe 빼고)")]
        public string[] blockedApps = { "Notepad" };

        [Tooltip("켜면 위 목록 대신 엘프 메뉴 '막을 앱 고르기'에서 고른 목록을 쓴다")]
        public bool useSavedList;

        [Tooltip("엘프가 창을 미는 동작을 보여 주고 내리기까지 (초)")]
        public float pushSeconds = 1.2f;

        [Tooltip("'5분만' 버튼이 봐주는 시간(분)")]
        public float snoozeMinutes = 5f;

        [Tooltip("다시 연 창에 대한 질문에 이 시간(초) 동안 답이 없으면 다시 내린다")]
        public float askSeconds = 20f;

        /// <summary>엘프가 창을 미는 중이면 내리기까지 남은 초 (아니면 -1). DesktopElf가 Push 동작에 씀</summary>
        public float SecondsLeft { get; private set; }

        /// <summary>"아직 과제 모드야. 5분만 할래?"를 묻는 중</summary>
        public bool Asking { get { return ElfQuestion.IsOpen(AskId); } }

        const string AskId = "focus";
        readonly HashSet<IntPtr> pushed = new HashSet<IntPtr>();   // 한 번 내린 창 (다시 열면 물어봄)
        IntPtr target, asked;
        string targetApp;
        float pushAt, tick;

        void Awake() { SecondsLeft = -1f; }

        void Update()
        {
            tick += Time.unscaledDeltaTime;
            if (tick < 0.2f) return;
            tick = 0f;

            DesktopState s = DesktopState.Current;
            float now = Time.realtimeSinceStartup;
            if (!s.FocusMode || s.FocusSnoozed)
            {
                if (!s.FocusMode) pushed.Clear();
                CancelPush();
                if (Asking) ElfQuestion.Close(AskId);
                return;
            }

            // 1) 미는 중 → 시간이 되면 내림
            if (target != IntPtr.Zero)
            {
                SecondsLeft = pushAt - now;
                if (SecondsLeft > 0f) return;
                IntPtr h = target;
                string app = targetApp;
                CancelPush();
                Win32.MinimizeAsync(h);
                StartCoroutine(CheckMinimized(h, app));
                return;
            }

            // 2) 묻는 중 → 다른 창으로 옮겨 갔으면 질문을 거둠 (엘프 말풍선을 누르는 동안은 우리 앱이 앞에 옴)
            if (Asking)
            {
                if (!s.ForegroundIsOurs && s.ForegroundHandle != asked) ElfQuestion.Close(AskId);
                return;
            }

            if (s.ForegroundIsOurs) return;
            string what = BlockedMatch(s.ForegroundProcess, s.ForegroundTitle);
            if (what == null) return;

            // 3) 막아 둔 앱(또는 유튜브 같은 브라우저 탭)이 앞에 있음
            if (pushed.Contains(s.ForegroundHandle)) AskAgain(s.ForegroundHandle, what);
            else
            {
                DesktopState.AddLog("과제 모드: " + what + " 가 앞에 옴");
                StartPush(s.ForegroundHandle, what);
            }
        }

        void StartPush(IntPtr h, string app)
        {
            target = h;
            targetApp = app;
            pushAt = Time.realtimeSinceStartup + pushSeconds;
            SecondsLeft = pushSeconds;
            ElfSpeech.Say("과제 끝나고 하자!");
        }

        void CancelPush()
        {
            target = IntPtr.Zero;
            targetApp = null;
            SecondsLeft = -1f;
        }

        void AskAgain(IntPtr h, string app)
        {
            asked = h;
            DesktopState.AddLog("과제 모드: 내린 " + app + " 창을 다시 엶 → 물어봄");
            ElfQuestion q = ElfQuestion.Ask(AskId, "아직 과제 모드야. 5분만 할래?", new[] { "5분만", "다시 내려 줘" }, new[] { false, true }, i =>
            {
                if (i == 0) Snooze();
                else StartPush(h, app);
            });
            q.CollapseAfter = askSeconds;
            q.OnCollapse = () => { ElfQuestion.Close(AskId); StartPush(h, app); };
            q.OnDismiss = () => StartPush(h, app);
        }

        IEnumerator CheckMinimized(IntPtr h, string app)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            if (!Win32.Exists(h) || Win32.IsMinimized(h))
            {
                pushed.Add(h);
                DesktopState.AddLog("과제 모드: " + app + " 창을 내렸어요");
                DesktopState.Current.RaiseWindowMinimized(app);
            }
            else
            {
                DesktopState.AddLog("과제 모드: " + app + " 창을 못 내렸어요 (관리자 권한 앱일 수 있음)");
                ElfSpeech.Say("이 창은 내가 못 내려 ㅠ");
            }
        }

        /// <summary>지금 막는 앱 이름들 (보여 주기용)</summary>
        public string[] CurrentList()
        {
            return useSavedList ? MaeulSettings.Data.blockedApps.ToArray() : (blockedApps ?? new string[0]);
        }

        public void Snooze()
        {
            CancelPush();
            if (Asking) ElfQuestion.Close(AskId);
            DesktopState.Current.FocusSnoozeUntil = Time.realtimeSinceStartup + snoozeMinutes * 60f;
            DesktopState.AddLog("과제 모드: " + snoozeMinutes + "분만 봐주기");
            ElfSpeech.Say(Mathf.RoundToInt(snoozeMinutes) + "분 뒤에 다시 올게");
        }

        /// <summary>앞 창이 막을 대상이면 보여 줄 이름, 아니면 null (저장된 목록이면 창 제목 항목도 봄)</summary>
        public string BlockedMatch(string processName, string title)
        {
            if (useSavedList) return MaeulSettings.BlockedMatch(processName, title);
            return IsBlocked(processName) ? processName : null;
        }

        public bool IsBlocked(string processName)
        {
            if (useSavedList) return MaeulSettings.IsBlocked(processName);
            if (string.IsNullOrEmpty(processName) || blockedApps == null) return false;
            for (int i = 0; i < blockedApps.Length; i++)
                if (string.Equals(blockedApps[i], processName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
