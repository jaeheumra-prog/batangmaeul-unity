// ─────────────────────────────────────────────────────────────
// DesktopScanner.cs  —  0.1초마다 바탕화면을 훑어서 DesktopState를 채운다
//
//  1) 화면 크기 / 작업 영역 / 배율
//  2) 앞에 있는 앱, 입력 없는 시간
//  3) 보이는 창 목록 (앞→뒤 순서) + 뺀 창과 이유
//  4) 각 창 윗변 중 "다른 창에 안 가려진 부분" = 엘프가 밟을 발판
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul
{
    public class DesktopScanner : MonoBehaviour
    {
        [Tooltip("몇 초마다 창 목록을 다시 읽을지")]
        public float interval = 0.1f;

        [Tooltip("이보다 짧은 윗변 조각은 발판으로 안 씀 (화면 픽셀)")]
        public int minSegmentPx = 40;

        [Tooltip("이보다 작은 창은 무시 (화면 픽셀)")]
        public int minWindowWidth = 100, minWindowHeight = 50;

        // 시스템이 쓰는 창들 (작업 표시줄, 바탕화면, 메뉴, 툴팁 등)
        static readonly HashSet<string> IgnoredClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW",
            "#32768", "tooltips_class32", "NotifyIconOverflowWindow", "SysShadow",
            "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow",
            "TopLevelWindowForOverflowXamlIsland", "IME", "MSCTFIME UI"
        };

        static readonly HashSet<string> DesktopClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd"
        };

        readonly List<IntPtr> handles = new List<IntPtr>(256);
        readonly List<PxSpan> spans = new List<PxSpan>(8);
        readonly Dictionary<uint, string> processNames = new Dictionary<uint, string>();
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        float timer;
        uint ownPid;

        DesktopState S { get { return DesktopState.Current; } }

        void Awake()
        {
            ownPid = Win32.CurrentProcessId();
            S.DpiAwareness = Win32.DpiAwarenessLevel();   // 유니티가 배율을 어떻게 다루는지 (보고서용)
        }

        void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (timer < interval) return;
            timer = 0f;
            ScanNow();
        }

        public void ScanNow()
        {
            if (!Win32.Supported) return;
            watch.Reset();
            watch.Start();

            using (Win32.PhysicalPixels())
            {
                ReadScreen();
                ReadForeground();
                ReadWindows();
            }
            ComputeSegments();

            S.ScanCount++;
            watch.Stop();
            S.LastScanMs = (float)watch.Elapsed.TotalMilliseconds;
            if (processNames.Count > 300) processNames.Clear();
            S.RaiseScanned();
        }

        // ── 1) 화면 ──
        void ReadScreen()
        {
            PxRect mon, work;
            int dpi;
            Win32.PrimaryMonitor(out mon, out work, out dpi);
            S.Monitor = mon;
            S.WorkArea = work;
            S.Dpi = dpi;
            MaeulSpace.Monitor = mon;
            MaeulSpace.WorkArea = work;
            MaeulSpace.UiScale = Mathf.Clamp(dpi / 96f, 1f, 3f);

            if (MaeulSpace.DesktopMode && (S.OwnHandle == IntPtr.Zero || !Win32.Exists(S.OwnHandle)))
                S.OwnHandle = Win32.FindOwnUnityWindow();
            if (S.OwnHandle != IntPtr.Zero)
                S.OwnClientRect = Win32.ClientRectOnScreen(S.OwnHandle);
        }

        // ── 2) 앞에 있는 앱 / 입력 ──
        void ReadForeground()
        {
            IntPtr fg = Win32.Foreground();
            uint pid = fg != IntPtr.Zero ? Win32.ProcessId(fg) : 0;
            S.ForegroundHandle = fg;
            S.ForegroundPid = pid;
            S.ForegroundProcess = NameOf(pid);
            S.ForegroundTitle = fg != IntPtr.Zero ? Win32.Title(fg) : "";
            S.ForegroundIsOurs = MaeulSpace.DesktopMode && pid == ownPid;
            S.IdleSeconds = Win32.IdleSeconds();

            // 전체 화면 앱 (PPT 슬라이드쇼, 게임) — 바탕화면 자체는 제외
            bool full = false;
            if (fg != IntPtr.Zero && !S.ForegroundIsOurs && !DesktopClasses.Contains(Win32.ClassName(fg)))
                full = Win32.OuterRect(fg).Covers(S.Monitor);
            S.ForegroundIsFullscreen = full;
        }

        // ── 3) 창 목록 ──
        void ReadWindows()
        {
            S.Windows.Clear();
            S.Skipped.Clear();
            int minimized = 0;
            IntPtr fg = S.ForegroundHandle;

            Win32.TopLevelWindows(handles);
            for (int i = 0; i < handles.Count; i++)
            {
                IntPtr h = handles[i];
                if (!Win32.IsVisible(h)) continue;   // 안 보이는 창은 너무 많아서 기록도 안 함

                string cls = Win32.ClassName(h);
                uint pid = Win32.ProcessId(h);
                long ex = Win32.ExStyle(h);
                bool tool = (ex & Win32.WS_EX_TOOLWINDOW) != 0 && (ex & Win32.WS_EX_APPWINDOW) == 0;

                string reason = null;
                if (h == S.OwnHandle || (MaeulSpace.DesktopMode && pid == ownPid)) reason = "마을 창(우리)";
                else if (IgnoredClasses.Contains(cls)) reason = "시스템 창";
                else if (Win32.IsMinimized(h)) { reason = "최소화"; if (!tool) minimized++; }
                else if (Win32.IsCloaked(h)) reason = "숨겨진 앱 창";
                else if ((ex & Win32.WS_EX_TRANSPARENT) != 0) reason = "클릭 통과 창(오버레이)";
                else if (tool) reason = "도구 창";

                PxRect r = Win32.Frame(h);
                if (reason == null && (r.Width < minWindowWidth || r.Height < minWindowHeight)) reason = "너무 작음";

                if (reason != null)
                {
                    if (S.Skipped.Count < 80)
                        S.Skipped.Add(new SkippedWindow { ProcessName = NameOf(pid), ClassName = cls, Reason = reason, Rect = r });
                    continue;
                }

                WindowInfo w = new WindowInfo();
                w.Handle = h;
                w.ProcessId = pid;
                w.ProcessName = NameOf(pid);
                w.ClassName = cls;
                w.Title = Win32.Title(h);
                w.Rect = r;
                w.IsTopmost = (ex & Win32.WS_EX_TOPMOST) != 0;
                w.IsMaximized = Win32.IsMaximized(h);
                w.IsForeground = h == fg;
                w.ZOrder = S.Windows.Count;
                S.Windows.Add(w);
            }
            S.MinimizedCount = minimized;
        }

        // ── 4) 발판 계산: 내 윗변 바로 위를 덮는 "앞쪽 창"이 있으면 그 부분은 뺀다 ──
        void ComputeSegments()
        {
            PxRect work = S.WorkArea;
            List<WindowInfo> list = S.Windows;
            for (int i = 0; i < list.Count; i++)
            {
                WindowInfo w = list[i];
                w.TopSegments.Clear();
                int y = w.Rect.Top;
                // 화면 맨 위(최대화 창)나 바닥 바로 위는 발판으로 안 씀
                if (y <= work.Top + 2 || y >= work.Bottom - 20) continue;

                spans.Clear();
                int x0 = Math.Max(w.Rect.Left, work.Left), x1 = Math.Min(w.Rect.Right, work.Right);
                if (x1 - x0 < minSegmentPx) continue;
                spans.Add(new PxSpan(x0, x1));

                for (int j = 0; j < i && spans.Count > 0; j++)
                {
                    PxRect o = list[j].Rect;
                    if (o.Top < y && o.Bottom >= y) Subtract(spans, o.Left, o.Right);
                }

                spans.Sort((a, b) => a.X0.CompareTo(b.X0));
                for (int k = 0; k < spans.Count; k++)
                    if (spans[k].Width >= minSegmentPx) w.TopSegments.Add(spans[k]);
            }
        }

        static void Subtract(List<PxSpan> list, int a, int b)
        {
            for (int k = list.Count - 1; k >= 0; k--)
            {
                PxSpan s = list[k];
                if (b <= s.X0 || a >= s.X1) continue;
                list.RemoveAt(k);
                if (s.X0 < a) list.Add(new PxSpan(s.X0, a));
                if (b < s.X1) list.Add(new PxSpan(b, s.X1));
            }
        }

        string NameOf(uint pid)
        {
            if (pid == 0) return "";
            string name;
            if (!processNames.TryGetValue(pid, out name))
            {
                name = Win32.ProcessName(pid);
                if (string.IsNullOrEmpty(name)) name = "pid" + pid;
                processNames[pid] = name;
            }
            return name;
        }
    }
}
