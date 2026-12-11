// ─────────────────────────────────────────────────────────────
// Win32.cs  —  윈도우(OS) 기능을 C#에서 부르는 창구
//
// 다른 스크립트는 윈도우 API를 직접 부르지 말고 꼭 이 파일의 함수만 쓰기.
// (나중에 문제가 생겨도 이 파일 하나만 고치면 되도록)
//
// 좌표 규칙: 여기서 돌려주는 값은 전부 "실제 화면 픽셀" (왼쪽 위가 0, 아래로 갈수록 y 증가).
//           화면 배율(125%, 150%)이 걸려 있어도 실제 픽셀로 맞춰서 돌려준다.
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace BatangMaeul
{
    /// <summary>화면 픽셀 사각형. 왼쪽 위가 (0,0), 아래로 갈수록 y가 커진다.</summary>
    [Serializable]
    public struct PxRect
    {
        public int Left, Top, Right, Bottom;

        public PxRect(int left, int top, int right, int bottom)
        {
            Left = left; Top = top; Right = right; Bottom = bottom;
        }

        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
        public float CenterX { get { return (Left + Right) * 0.5f; } }
        public float CenterY { get { return (Top + Bottom) * 0.5f; } }
        public bool IsEmpty { get { return Width <= 0 || Height <= 0; } }

        public bool Contains(int x, int y) { return x >= Left && x < Right && y >= Top && y < Bottom; }

        /// <summary>o를 완전히 덮는지 (전체 화면 판단용)</summary>
        public bool Covers(PxRect o) { return Left <= o.Left && Top <= o.Top && Right >= o.Right && Bottom >= o.Bottom; }

        /// <summary>tol 픽셀 이내로 같은지</summary>
        public bool SameAs(PxRect o, int tol)
        {
            return Math.Abs(Left - o.Left) <= tol && Math.Abs(Top - o.Top) <= tol
                && Math.Abs(Right - o.Right) <= tol && Math.Abs(Bottom - o.Bottom) <= tol;
        }

        public override string ToString() { return "(" + Left + "," + Top + ") " + Width + "x" + Height; }
    }

    /// <summary>가로 구간 [X0, X1) — 창 윗변 중 "밟을 수 있는 부분"</summary>
    [Serializable]
    public struct PxSpan
    {
        public int X0, X1;
        public PxSpan(int x0, int x1) { X0 = x0; X1 = x1; }
        public int Width { get { return X1 - X0; } }
        public override string ToString() { return X0 + "~" + X1; }
    }

    public static class Win32
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        public static readonly bool Supported = true;
#else
        public static readonly bool Supported = false;
#endif

        // 창 스타일 값
        public const long WS_EX_TOPMOST = 0x00000008;
        public const long WS_EX_TRANSPARENT = 0x00000020;
        public const long WS_EX_TOOLWINDOW = 0x00000080;
        public const long WS_EX_APPWINDOW = 0x00040000;
        public const long WS_EX_LAYERED = 0x00080000;
        public const long WS_EX_NOACTIVATE = 0x08000000;

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        // ── 구조체 ──
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

        // ── user32 ──
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int idx);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong32(IntPtr h, int idx);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO lii);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr mon, ref MONITORINFO mi);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] static extern IntPtr GetThreadDpiAwarenessContext();
        [DllImport("user32.dll")] static extern int GetAwarenessFromDpiAwarenessContext(IntPtr ctx);

        // ── kernel32 / dwmapi / shcore ──
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr proc, int flags, StringBuilder sb, ref int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr mon, int type, out uint dpiX, out uint dpiY);

        const int GWL_STYLE = -16;
        const int GWL_EXSTYLE = -20;
        const uint GW_OWNER = 4;
        const int SW_MINIMIZE = 6;
        const uint SWP_NOACTIVATE = 0x0010;
        const uint SWP_SHOWWINDOW = 0x0040;
        const uint MONITOR_DEFAULTTOPRIMARY = 1;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        const int DWMWA_CLOAKED = 14;
        const int VK_LBUTTON = 0x01;
        const int VK_RBUTTON = 0x02;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        static readonly IntPtr DPI_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        static readonly StringBuilder sb = new StringBuilder(512);
        static readonly List<IntPtr> enumTarget = new List<IntPtr>(256);
        static readonly EnumWindowsProc enumProc = OnEnumWindow;   // GC에 안 지워지게 붙잡아 둠
        static bool dpiApiMissing;

        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        static bool OnEnumWindow(IntPtr h, IntPtr _)
        {
            enumTarget.Add(h);
            return true;
        }

        static PxRect ToPx(RECT r) { return new PxRect(r.Left, r.Top, r.Right, r.Bottom); }
#endif

        // ─────────────────────────────────────────────
        // 배율(DPI) 상관없이 실제 픽셀로 받기
        //   using (Win32.PhysicalPixels()) { ...여기서 부른 좌표 함수는 실제 픽셀... }
        // ─────────────────────────────────────────────
#pragma warning disable 0414   // 맥에서는 안 쓰는 값이라 경고가 나서 끔
        public struct DpiScope : IDisposable
        {
            readonly IntPtr old;
            readonly bool active;
#pragma warning restore 0414
            public DpiScope(IntPtr oldCtx, bool isActive) { old = oldCtx; active = isActive; }
            public void Dispose()
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                if (active) { try { SetThreadDpiAwarenessContext(old); } catch (Exception) { } }
#endif
            }
        }

        public static DpiScope PhysicalPixels()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!dpiApiMissing)
            {
                try
                {
                    IntPtr old = SetThreadDpiAwarenessContext(DPI_PER_MONITOR_AWARE_V2);
                    return new DpiScope(old, old != IntPtr.Zero);
                }
                catch (Exception) { dpiApiMissing = true; }   // 아주 오래된 윈도우
            }
#endif
            return new DpiScope(IntPtr.Zero, false);
        }

        /// <summary>이 프로그램(유니티)이 화면 배율을 어떻게 다루는지: 0=모름(흐려짐), 1=시스템, 2=모니터별</summary>
        public static int DpiAwarenessLevel()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { return GetAwarenessFromDpiAwarenessContext(GetThreadDpiAwarenessContext()); }
            catch (Exception) { return -1; }
#else
            return -1;
#endif
        }

        // ─────────────────────────────────────────────
        // 창 목록
        // ─────────────────────────────────────────────

        /// <summary>최상위 창을 "앞에서부터 뒤로" 순서대로 채워 준다.</summary>
        public static void TopLevelWindows(List<IntPtr> into)
        {
            into.Clear();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            enumTarget.Clear();
            EnumWindows(enumProc, IntPtr.Zero);
            into.AddRange(enumTarget);
            enumTarget.Clear();
#endif
        }

        public static bool IsVisible(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return IsWindowVisible(h);
#else
            return false;
#endif
        }

        public static bool IsMinimized(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return IsIconic(h);
#else
            return false;
#endif
        }

        public static bool IsMaximized(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return IsZoomed(h);
#else
            return false;
#endif
        }

        public static bool Exists(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return h != IntPtr.Zero && IsWindow(h);
#else
            return false;
#endif
        }

        /// <summary>다른 가상 데스크톱에 있거나 숨겨진 앱 창이면 true</summary>
        public static bool IsCloaked(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            int v;
            return DwmGetWindowAttribute(h, DWMWA_CLOAKED, out v, sizeof(int)) == 0 && v != 0;
#else
            return false;
#endif
        }

        public static long ExStyle(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return IntPtr.Size == 8 ? GetWindowLongPtr64(h, GWL_EXSTYLE).ToInt64() : GetWindowLong32(h, GWL_EXSTYLE);
#else
            return 0;
#endif
        }

        public static IntPtr Owner(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return GetWindow(h, GW_OWNER);
#else
            return IntPtr.Zero;
#endif
        }

        public static string ClassName(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            sb.Length = 0;
            int n = GetClassNameW(h, sb, sb.Capacity);
            return n > 0 ? sb.ToString() : "";
#else
            return "";
#endif
        }

        public static string Title(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            sb.Length = 0;
            int n = GetWindowTextW(h, sb, sb.Capacity);
            return n > 0 ? sb.ToString() : "";
#else
            return "";
#endif
        }

        /// <summary>눈에 보이는 창 테두리 (윈도우10/11의 투명 여백 제외)</summary>
        public static PxRect Frame(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            RECT r;
            if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) == 0)
                return ToPx(r);
            if (GetWindowRect(h, out r)) return ToPx(r);
#endif
            return new PxRect();
        }

        public static PxRect OuterRect(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            RECT r;
            if (GetWindowRect(h, out r)) return ToPx(r);
#endif
            return new PxRect();
        }

        /// <summary>창의 안쪽(그림이 그려지는 부분)이 화면 어디에 있는지</summary>
        public static PxRect ClientRectOnScreen(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            RECT c;
            if (!GetClientRect(h, out c)) return new PxRect();
            POINT p = new POINT();
            if (!ClientToScreen(h, ref p)) return new PxRect();
            return new PxRect(p.X, p.Y, p.X + (c.Right - c.Left), p.Y + (c.Bottom - c.Top));
#else
            return new PxRect();
#endif
        }

        // ─────────────────────────────────────────────
        // 프로세스 (어떤 앱인지)
        // ─────────────────────────────────────────────

        public static uint CurrentProcessId()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return GetCurrentProcessId();
#else
            return 0;
#endif
        }

        public static uint ProcessId(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            return pid;
#else
            return 0;
#endif
        }

        /// <summary>프로세스 실행 파일 이름 (예: "POWERPNT", ".exe" 없이). 못 읽으면 "".</summary>
        public static string ProcessName(uint pid)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (pid == 0) return "";
            IntPtr proc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (proc == IntPtr.Zero) return "";
            try
            {
                sb.Length = 0;
                int size = sb.Capacity;
                if (!QueryFullProcessImageNameW(proc, 0, sb, ref size)) return "";
                string path = sb.ToString();
                int slash = path.LastIndexOf('\\');
                string file = slash >= 0 ? path.Substring(slash + 1) : path;
                if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) file = file.Substring(0, file.Length - 4);
                return file;
            }
            finally { CloseHandle(proc); }
#else
            return "";
#endif
        }

        // ─────────────────────────────────────────────
        // 사람 / 입력
        // ─────────────────────────────────────────────

        public static IntPtr Foreground()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return GetForegroundWindow();
#else
            return IntPtr.Zero;
#endif
        }

        /// <summary>키보드·마우스를 마지막으로 만진 뒤 지난 초</summary>
        public static float IdleSeconds()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref lii)) return 0f;
            uint now = unchecked((uint)Environment.TickCount);
            return unchecked(now - lii.dwTime) / 1000f;
#else
            return 0f;
#endif
        }

        public static bool CursorPos(out int x, out int y)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            POINT p;
            if (GetCursorPos(out p)) { x = p.X; y = p.Y; return true; }
#endif
            x = 0; y = 0;
            return false;
        }

        public static bool IsLeftMouseDown()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
#else
            return false;
#endif
        }

        public static bool IsRightMouseDown()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0;
#else
            return false;
#endif
        }

        // ─────────────────────────────────────────────
        // 화면
        // ─────────────────────────────────────────────

        /// <summary>주 모니터 전체 / 작업 영역(작업 표시줄 뺀 부분)</summary>
        public static bool PrimaryMonitor(out PxRect monitor, out PxRect work, out int dpi)
        {
            monitor = new PxRect(0, 0, 1920, 1080);
            work = new PxRect(0, 0, 1920, 1040);
            dpi = 96;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            IntPtr mon = MonitorFromPoint(new POINT(), MONITOR_DEFAULTTOPRIMARY);
            if (mon == IntPtr.Zero) return false;
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (!GetMonitorInfoW(mon, ref mi)) return false;
            monitor = ToPx(mi.rcMonitor);
            work = ToPx(mi.rcWork);
            try
            {
                uint dx, dy;
                if (GetDpiForMonitor(mon, 0, out dx, out dy) == 0 && dx > 0) dpi = (int)dx;
            }
            catch (Exception) { }
            return true;
#else
            return false;
#endif
        }

        /// <summary>창의 "안쪽"이 target 사각형에 딱 맞도록 옮기고, 항상 위에 두기. 포커스는 안 뺏음.</summary>
        public static bool PlaceClientTopmost(IntPtr h, PxRect target)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            PxRect outer = OuterRect(h);
            PxRect client = ClientRectOnScreen(h);
            int l = client.Left - outer.Left, t = client.Top - outer.Top;
            int r = outer.Right - client.Right, b = outer.Bottom - client.Bottom;
            if (client.IsEmpty) { l = t = r = b = 0; }
            return SetWindowPos(h, HWND_TOPMOST,
                target.Left - l, target.Top - t,
                target.Width + l + r, target.Height + t + b,
                SWP_NOACTIVATE | SWP_SHOWWINDOW);
#else
            return false;
#endif
        }

        /// <summary>창 최소화 (기다리지 않고 요청만 보냄)</summary>
        public static bool MinimizeAsync(IntPtr h)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return h != IntPtr.Zero && ShowWindowAsync(h, SW_MINIMIZE);
#else
            return false;
#endif
        }

        /// <summary>빌드된 앱에서 우리(유니티) 창 찾기</summary>
        public static IntPtr FindOwnUnityWindow()
        {
            uint me = CurrentProcessId();
            List<IntPtr> list = new List<IntPtr>(256);
            TopLevelWindows(list);
            for (int i = 0; i < list.Count; i++)
            {
                IntPtr h = list[i];
                if (ProcessId(h) != me) continue;
                if (ClassName(h) == "UnityWndClass") return h;
            }
            return IntPtr.Zero;
        }
    }
}
