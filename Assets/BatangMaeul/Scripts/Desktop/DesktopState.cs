// ─────────────────────────────────────────────────────────────
// DesktopState.cs  —  "지금 내 바탕화면이 어떤 상태인지" 한곳에 모아 둔 칠판
//
// 다른 담당(엘프 연출, 서버, UI)은 윈도우 API를 몰라도 여기만 읽으면 된다.
//   var s = DesktopState.Current;
//   s.Status            → 작업 중 / 쉬는 중 / 자리 비움
//   s.ForegroundProcess → 지금 앞에 있는 앱 이름 (예: "POWERPNT")
//   s.Windows           → 보이는 창 목록 (앞에서부터)
//   s.StatusChanged += (이전, 새) => { ... };   // 상태 바뀔 때 알림
//
// 자세한 설명은 INTERFACE_DesktopState_KO.md 참고.
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul
{
    public enum WorkStatus
    {
        Working,   // 작업 중: 작업 앱(유니티·PPT·워드·포토샵)이 앞에 있고 손이 움직임
        Resting,   // 쉬는 중: 컴퓨터는 쓰는데 작업 앱이 아님
        Away       // 자리 비움: 한동안 키보드·마우스 입력이 없음
    }

    /// <summary>창 하나 정보. 스캔할 때마다 새로 만들어지니 다음 스캔까지만 쓰고 붙잡아 두지 말 것.</summary>
    public class WindowInfo
    {
        public IntPtr Handle;
        public uint ProcessId;
        public string ProcessName = "";
        public string ClassName = "";
        public string Title = "";              // 창 제목 (보고서에는 안 넣음)
        public PxRect Rect;                    // 눈에 보이는 테두리, 화면 픽셀
        public bool IsTopmost;
        public bool IsMaximized;
        public bool IsForeground;
        public int ZOrder;                     // 0 = 맨 앞
        public readonly List<PxSpan> TopSegments = new List<PxSpan>(2);   // 윗변 중 가려지지 않은 부분 = 발판
        public int TopY { get { return Rect.Top; } }
    }

    /// <summary>목록에서 뺀 창 (왜 뺐는지 보고서용)</summary>
    public struct SkippedWindow
    {
        public string ProcessName, ClassName, Reason;
        public PxRect Rect;
    }

    public class DesktopState
    {
        public static DesktopState Current { get; private set; }

        // 플레이할 때마다 깨끗하게 (도메인 리로드를 꺼 둔 프로젝트 대비)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = new DesktopState();
            Log.Clear();
        }

        static DesktopState() { Current = new DesktopState(); }

        // ── 창 ──
        public readonly List<WindowInfo> Windows = new List<WindowInfo>(64);
        public readonly List<SkippedWindow> Skipped = new List<SkippedWindow>(64);
        public int MinimizedCount;

        // ── 화면 ──
        public PxRect Monitor, WorkArea;
        public PxRect OwnClientRect;           // 우리 창 안쪽 (빌드에서만)
        public IntPtr OwnHandle;               // 우리 창 (빌드에서만)
        public int Dpi = 96;
        public int DpiAwareness = -1;          // 0 모름, 1 시스템, 2 모니터별

        // ── 앞에 있는 창 ──
        public IntPtr ForegroundHandle;
        public uint ForegroundPid;
        public string ForegroundProcess = "";
        public string ForegroundTitle = "";
        public bool ForegroundIsOurs;          // 마을 창(엘프·패널)을 누른 상태
        public bool ForegroundIsFullscreen;    // PPT 슬라이드쇼, 게임 전체 화면 등

        /// <summary>바탕화면 모드에서 다른 앱(영상·슬라이드쇼·게임)이 전체 화면으로 앞에 있으면 true → 엘프·마을·패널을 전부 숨긴다</summary>
        public bool FullscreenAppInFront { get { return MaeulSpace.DesktopMode && ForegroundIsFullscreen && !ForegroundIsOurs; } }

        // ── 사람 ──
        public float IdleSeconds;
        public WorkStatus Status = WorkStatus.Resting;
        public float StatusSince;              // Time.realtimeSinceStartup 기준
        public float WorkSecondsToday;         // 이번 실행 동안 '작업 중'이었던 시간

        // ── 과제 모드 ──
        public bool FocusMode;
        public float FocusSnoozeUntil;
        public bool FocusSnoozed { get { return Time.realtimeSinceStartup < FocusSnoozeUntil; } }

        // ── 스캔 정보 ──
        public int ScanCount;
        public float LastScanMs;

        // ── 알림 ──
        public event Action Scanned;                                 // 창 목록이 새로 읽힐 때마다
        public event Action<WorkStatus, WorkStatus> StatusChanged;   // (이전, 새)
        public event Action<bool> FocusModeChanged;                  // 과제 모드 켜짐/꺼짐
        public event Action<string> WindowMinimized;                 // 과제 모드가 창을 내렸을 때 (앱 이름)

        public void RaiseScanned()
        {
            if (Scanned != null) Scanned();
        }

        public void SetStatus(WorkStatus next)
        {
            if (next == Status) return;
            WorkStatus prev = Status;
            Status = next;
            StatusSince = Time.realtimeSinceStartup;
            AddLog("상태: " + Korean(prev) + " → " + Korean(next) + "  (앞 창: " + ForegroundProcess + ")");
            if (StatusChanged != null) StatusChanged(prev, next);
        }

        public void SetFocusMode(bool on)
        {
            if (on == FocusMode) return;
            FocusMode = on;
            FocusSnoozeUntil = 0f;
            AddLog(on ? "과제 모드 켬" : "과제 모드 끔");
            if (FocusModeChanged != null) FocusModeChanged(on);
        }

        public void RaiseWindowMinimized(string processName)
        {
            if (WindowMinimized != null) WindowMinimized(processName);
        }

        public WindowInfo FindWindow(IntPtr h)
        {
            for (int i = 0; i < Windows.Count; i++) if (Windows[i].Handle == h) return Windows[i];
            return null;
        }

        public static string Korean(WorkStatus s)
        {
            switch (s)
            {
                case WorkStatus.Working: return "작업 중";
                case WorkStatus.Away: return "자리 비움";
                default: return "쉬는 중";
            }
        }

        // ── 기록 (패널과 보고서에 나옴) ──
        public static readonly List<string> Log = new List<string>(64);

        public static void AddLog(string message)
        {
            Log.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + message);
            if (Log.Count > 60) Log.RemoveAt(0);
            Debug.Log("[마을] " + message);
        }
    }
}
