// ─────────────────────────────────────────────────────────────
// DebugOverlay.cs  —  1주차 시험 패널 (끌어서 옮길 수 있음)
//
//  · 지금 상태, 앞 창, 창·발판 개수, 화면 배율, 투명 창 여부, FPS
//  · 버튼: 과제 모드 / 5분만 / 발판 선 / 엘프 다시 놓기 / 보고서 / 접기 / 종료
//  · "보고서 저장+복사" → maeul_report.txt 저장 + 클립보드 복사 → 채팅에 그대로 붙여넣기
//    (보고서에는 창 제목을 넣지 않는다. 파일 이름 같은 개인 정보가 들어갈 수 있어서)
// ─────────────────────────────────────────────────────────────
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace BatangMaeul
{
    public class DebugOverlay : MonoBehaviour
    {
        public DesktopScanner scanner;
        public WorkDetector work;
        public FocusGuard guard;
        public PlatformBuilder platforms;
        public ElfController elf;
        public MaeulGizmos gizmos;
        public WindowPlacer placer;

        const int WindowId = 40211;
        Rect panel;
        bool collapsed, placed;
        int placedW, placedH;
        float fps = 30f;
        string lastSaved = "";

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f) fps = Mathf.Lerp(fps, 1f / dt, 0.05f);
        }

        void OnGUI()
        {
            MaeulGui.Ensure();
            // 처음, 또는 창 크기가 바뀌었을 때(빌드 시작 직후 화면에 맞춰질 때) 오른쪽에 다시 놓기
            if (!placed || Screen.width != placedW || Screen.height != placedH)
            {
                float w = 340f;
                panel = new Rect(Screen.width - w - 24f, Screen.height * 0.18f, w, 10f);
                placed = true;
                placedW = Screen.width;
                placedH = Screen.height;
            }

            if (collapsed)
            {
                Rect small = new Rect(panel.x + panel.width - 110f, panel.y, 110f, 30f);
                if (GUI.Button(small, "마을 패널 열기", MaeulGui.Button)) collapsed = false;
                return;
            }

            panel = GUILayout.Window(WindowId, panel, DrawPanel, "바탕화면 마을 · 1주차 시험", MaeulGui.Window, GUILayout.Width(340f));
            panel.x = Mathf.Clamp(panel.x, 0f, Mathf.Max(0f, Screen.width - panel.width));
            panel.y = Mathf.Clamp(panel.y, 0f, Mathf.Max(0f, Screen.height - 40f));
        }

        void DrawPanel(int id)
        {
            DesktopState s = DesktopState.Current;
            float since = Time.realtimeSinceStartup - s.StatusSince;

            GUILayout.Label("지금 상태", MaeulGui.Header);
            GUILayout.Label("<b>" + DesktopState.Korean(s.Status) + "</b>  ·  " + Mathf.FloorToInt(since) + "초째", MaeulGui.Label);
            GUILayout.Label("앞 창: " + Nz(s.ForegroundProcess) + (s.ForegroundIsFullscreen ? "  (전체 화면)" : "")
                + "   ·   입력 없음 " + Mathf.FloorToInt(s.IdleSeconds) + "초", MaeulGui.Small);
            GUILayout.Label("이번 실행 작업 시간: " + FormatMinutes(s.WorkSecondsToday), MaeulGui.Small);

            GUILayout.Space(6f);
            GUILayout.Label("바탕화면", MaeulGui.Header);
            int platformCount = platforms != null ? Mathf.Max(0, platforms.Active.Count - 1) : 0;
            GUILayout.Label("창 " + s.Windows.Count + "개 보임 · 발판 " + platformCount + "개 · 최소화 " + s.MinimizedCount + "개", MaeulGui.Small);
            GUILayout.Label("화면 " + s.Monitor.Width + "x" + s.Monitor.Height + " · 배율 " + Mathf.RoundToInt(s.Dpi / 96f * 100f) + "% · 작업 영역 높이 " + s.WorkArea.Height, MaeulGui.Small);
            if (MaeulSpace.DesktopMode)
            {
                bool fits = s.OwnClientRect.SameAs(s.WorkArea, 2);
                GUILayout.Label("마을 창: " + s.OwnClientRect + (fits ? "  (작업 영역과 같음)" : "  ← 작업 영역과 다름"), MaeulGui.Small);
            }
            else
            {
                GUILayout.Label("에디터 미리보기: 게임 뷰 = 내 모니터를 줄인 지도", MaeulGui.Small);
            }
            GUILayout.Label("투명 창: " + UniWinBridge.Status, MaeulGui.Small);
            GUILayout.Label("FPS " + Mathf.RoundToInt(fps) + " · 창 읽기 " + s.LastScanMs.ToString("0.0") + "ms", MaeulGui.Small);

            GUILayout.Space(6f);
            GUILayout.Label("과제 모드 (시험용으로 메모장을 내림)", MaeulGui.Header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(s.FocusMode ? "과제 모드 끄기" : "과제 모드 켜기", s.FocusMode ? MaeulGui.ButtonOn : MaeulGui.Button))
                s.SetFocusMode(!s.FocusMode);
            GUI.enabled = s.FocusMode && !s.FocusSnoozed;
            if (GUILayout.Button(s.FocusSnoozed ? "봐주는 중…" : "5분만", MaeulGui.Button, GUILayout.Width(90f)) && guard != null)
                guard.Snooze();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (gizmos != null && GUILayout.Button(gizmos.showPlatforms ? "발판 선 숨기기" : "발판 선 보이기", MaeulGui.Button))
                gizmos.showPlatforms = !gizmos.showPlatforms;
            if (elf != null && GUILayout.Button("엘프 다시 놓기", MaeulGui.Button))
                elf.Respawn();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("보고서 저장+복사", MaeulGui.Button)) SaveReport();
            if (GUILayout.Button("패널 접기", MaeulGui.Button, GUILayout.Width(80f))) collapsed = true;
            if (MaeulSpace.DesktopMode && GUILayout.Button("종료", MaeulGui.Button, GUILayout.Width(60f))) Application.Quit();
            GUILayout.EndHorizontal();
            if (lastSaved.Length > 0) GUILayout.Label(lastSaved, MaeulGui.Small);

            GUILayout.Space(6f);
            GUILayout.Label("최근 기록", MaeulGui.Header);
            int from = Mathf.Max(0, DesktopState.Log.Count - 6);
            for (int i = from; i < DesktopState.Log.Count; i++) GUILayout.Label(DesktopState.Log[i], MaeulGui.Small);

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 28f));
        }

        // ─────────────────────────────────────────────
        // 보고서
        // ─────────────────────────────────────────────
        public string BuildReport()
        {
            DesktopState s = DesktopState.Current;
            StringBuilder b = new StringBuilder(4096);
            b.AppendLine("[바탕화면 마을 1주차 보고서] " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            b.AppendLine("모드: " + (MaeulSpace.DesktopMode ? "빌드(바탕화면)" : "에디터 미리보기"));
            b.AppendLine("Unity " + Application.unityVersion + " · 그래픽 " + SystemInfo.graphicsDeviceType + " · " + SystemInfo.operatingSystem);
            b.AppendLine("투명 창: " + UniWinBridge.Status);
            b.AppendLine("모니터 " + s.Monitor + " · 작업 영역 " + s.WorkArea + " · DPI " + s.Dpi + " (" + Mathf.RoundToInt(s.Dpi / 96f * 100f) + "%)");
            b.AppendLine("배율 인식: " + AwarenessText(s.DpiAwareness) + " · Screen " + Screen.width + "x" + Screen.height
                + (MaeulSpace.DesktopMode ? " · 마을 창 " + s.OwnClientRect + " · 위치 맞춤 " + (placer != null ? placer.Fixes : 0) + "회" : ""));
            b.AppendLine("FPS " + Mathf.RoundToInt(fps) + " · 창 읽기 " + s.LastScanMs.ToString("0.00") + "ms · 읽은 횟수 " + s.ScanCount);
            b.AppendLine("상태 " + DesktopState.Korean(s.Status) + " · 앞 창 " + Nz(s.ForegroundProcess)
                + (s.ForegroundIsFullscreen ? " (전체 화면)" : "") + " · 입력 없음 " + Mathf.FloorToInt(s.IdleSeconds) + "초 · 작업 시간 " + FormatMinutes(s.WorkSecondsToday));
            b.AppendLine("과제 모드 " + (s.FocusMode ? "켜짐" : "꺼짐") + " · 막는 앱: " + (guard != null ? string.Join(", ", guard.CurrentList()) : "-")
                + " · 작업 앱: " + (work != null ? string.Join(", ", work.workApps) : "-"));
            if (elf != null)
            {
                Vector2 ep = MaeulSpace.ToScreenPx(elf.transform.position);
                b.AppendLine("엘프 위치(화면 px): " + Mathf.RoundToInt(ep.x) + ", " + Mathf.RoundToInt(ep.y));
            }

            b.AppendLine();
            b.AppendLine("[보이는 창 — 앞에서부터]  번호 | 앱 | 클래스 | 테두리 | 발판(가로 px)");
            for (int i = 0; i < s.Windows.Count; i++)
            {
                WindowInfo w = s.Windows[i];
                b.Append(i).Append(" | ").Append(w.ProcessName).Append(" | ").Append(w.ClassName).Append(" | ").Append(w.Rect);
                if (w.IsMaximized) b.Append(" | 최대화");
                if (w.IsTopmost) b.Append(" | 항상 위");
                if (w.IsForeground) b.Append(" | ◀ 앞");
                b.Append(" | ");
                if (w.TopSegments.Count == 0) b.Append("없음");
                for (int k = 0; k < w.TopSegments.Count; k++) b.Append(k > 0 ? ", " : "").Append(w.TopSegments[k]);
                b.AppendLine();
            }

            b.AppendLine();
            b.AppendLine("[목록에서 뺀 창]  이유 | 앱 | 클래스 | 테두리");
            for (int i = 0; i < s.Skipped.Count; i++)
            {
                SkippedWindow k = s.Skipped[i];
                b.AppendLine(k.Reason + " | " + k.ProcessName + " | " + k.ClassName + " | " + k.Rect);
            }

            b.AppendLine();
            b.AppendLine("[기록]");
            for (int i = 0; i < DesktopState.Log.Count; i++) b.AppendLine(DesktopState.Log[i]);
            return b.ToString();
        }

        void SaveReport()
        {
            string text = BuildReport();
            GUIUtility.systemCopyBuffer = text;
            try
            {
                string folder = Directory.GetParent(Application.dataPath).FullName;   // 빌드 폴더 / 프로젝트 폴더
                string path = Path.Combine(folder, "maeul_report.txt");
                File.WriteAllText(path, text, new UTF8Encoding(true));
                lastSaved = "복사됨 + 저장: " + path;
            }
            catch (Exception e)
            {
                lastSaved = "복사됨 (파일 저장 실패: " + e.Message + ")";
            }
            DesktopState.AddLog("보고서 만듦");
        }

        static string AwarenessText(int level)
        {
            switch (level)
            {
                case 0: return "모름(배율 때문에 흐려질 수 있음)";
                case 1: return "시스템";
                case 2: return "모니터별";
                default: return "확인 못 함";
            }
        }

        static string FormatMinutes(float seconds)
        {
            int m = Mathf.FloorToInt(seconds / 60f);
            return m < 60 ? m + "분" : (m / 60) + "시간 " + (m % 60) + "분";
        }

        static string Nz(string s) { return string.IsNullOrEmpty(s) ? "(없음)" : s; }
    }
}
