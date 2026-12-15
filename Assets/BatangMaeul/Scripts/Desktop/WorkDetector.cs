// ─────────────────────────────────────────────────────────────
// WorkDetector.cs  —  "작업 중 / 쉬는 중 / 자리 비움" 자동 판단
//
// 규칙 (1주차 시험용, 숫자는 인스펙터에서 바꿀 수 있음)
//  · 입력이 awaySeconds(10분) 넘게 없으면           → 자리 비움
//  · 작업 앱이 앞에 있고, 입력이 readingGrace(3분) 이내 → 작업 중
//    (문서를 읽느라 손을 안 움직이는 3분은 봐준다)
//  · 그 밖                                           → 쉬는 중
//  · 마을 창(엘프·패널)을 누른 순간은 상태를 바꾸지 않는다
//  · 잠깐 창을 오갈 때 깜빡이지 않도록 holdSeconds(4초) 동안 유지돼야 바뀐다
//  · 2주차: 과제 모드가 막는 앱이 앞에 있으면 '쉬는 중'으로 바꾸지 않는다 (곧 내려 줄 거라서)
// ─────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace BatangMaeul
{
    public class WorkDetector : MonoBehaviour
    {
        [Tooltip("작업 앱 실행 파일 이름 (.exe 빼고, 대소문자 상관없음)")]
        public string[] workApps = { "Unity", "POWERPNT", "WINWORD", "Photoshop" };

        [Tooltip("작업 앱이 앞에 있어도 이 시간(초) 넘게 입력이 없으면 '쉬는 중'")]
        public float readingGrace = 180f;

        [Tooltip("이 시간(초) 넘게 입력이 없으면 '자리 비움'")]
        public float awaySeconds = 600f;

        [Tooltip("새 상태가 이 시간(초) 유지돼야 실제로 바뀜")]
        public float holdSeconds = 4f;

        [Tooltip("켜면 엘프 메뉴 '작업 앱 고르기'에서 더한 앱도 작업 앱으로 친다")]
        public bool useSavedList;

        [Tooltip("과제 모드 (있으면 막는 앱이 앞에 있는 동안 상태를 그대로 둔다)")]
        public FocusGuard guard;

        WorkStatus pending;
        float pendingSince;

        void Start()
        {
            pending = DesktopState.Current.Status;
            pendingSince = Time.realtimeSinceStartup;
        }

        void Update()
        {
            DesktopState s = DesktopState.Current;
            float now = Time.realtimeSinceStartup;

            WorkStatus want = Decide(s);
            if (want != pending)
            {
                pending = want;
                pendingSince = now;
            }
            if (pending != s.Status && now - pendingSince >= holdSeconds)
                s.SetStatus(pending);

            if (s.Status == WorkStatus.Working)
                s.WorkSecondsToday += Time.unscaledDeltaTime;
        }

        public WorkStatus Decide(DesktopState s)
        {
            if (s.IdleSeconds >= awaySeconds) return WorkStatus.Away;
            if (s.ForegroundIsOurs) return s.Status;
            if (guard != null && s.FocusMode && !s.FocusSnoozed && guard.IsBlocked(s.ForegroundProcess))
                return s.Status == WorkStatus.Away ? WorkStatus.Resting : s.Status;
            if (IsWorkApp(s.ForegroundProcess) && s.IdleSeconds < readingGrace) return WorkStatus.Working;
            return WorkStatus.Resting;
        }

        public bool IsWorkApp(string processName)
        {
            if (useSavedList && MaeulSettings.IsWork(processName)) return true;
            return IsDefaultWorkApp(processName);
        }

        /// <summary>코드(인스펙터)에 적힌 기본 작업 앱인지</summary>
        public bool IsDefaultWorkApp(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return false;
            if (WorkDefaults.Contains(processName)) return true;   // 12/15 늘 작업 중인 기본 앱
            if (workApps == null) return false;
            for (int i = 0; i < workApps.Length; i++)
                if (string.Equals(workApps[i], processName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
