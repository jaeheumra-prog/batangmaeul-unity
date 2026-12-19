using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class MeetingPanel : Form
{
    private readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
    private readonly Label status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Panel bar = new Panel { Height = 36, Dock = DockStyle.Top, BackColor = Color.FromArgb(41,36,63) };
    private readonly Uri page;
#if MEETING_LAB
    private const string Origin = "http://127.0.0.1:18146";
    private const string RoomPath = "/lab/";
    private const string ProfileName = "ElfMeetingLab";
#else
    private const string Origin = "https://13.51.242.46";
    private const string RoomPath = "/meeting/";
    private const string ProfileName = "BatangMaeul";
#endif
    private string accessToken;
    private readonly Button retry = new Button { Text = "다시 연결", AutoSize = true, Dock = DockStyle.Right, Visible = false };

    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    private const int WmNcLButtonDown = 0x00A1;
    private bool customFrame;
    private bool unfolding;
    private bool fullscreen;
    private Rectangle previousBounds;
    private FormWindowState previousState;
    private FormBorderStyle previousBorder;
    protected override bool ShowWithoutActivation => unfolding;

    // 12/20 작업대 창은 할 일이 늘어나면 그만큼 아래로 길어진다. 화면(work.js)은 그대로 두고,
    // 창이 넣어 주는 이 스크립트가 체크리스트의 실제 높이를 잴 때마다 "fit-height:<CSS px>"로 알려 준다.
    private const string FitScript = @"(() => {
  if (window.top !== window || !window.chrome || !window.chrome.webview) return;
  let last = -1, queued = false;
  const measure = () => {
    queued = false;
    const board = document.getElementById('work-board');
    if (!board || board.hidden) return;
    let bottom = 0;
    for (const child of board.children) bottom = Math.max(bottom, child.getBoundingClientRect().bottom);
    const pad = el => parseFloat(getComputedStyle(el).paddingBottom) || 0;
    const height = Math.ceil(bottom + window.scrollY + pad(board) + pad(board.parentElement));
    if (height === last) return;
    last = height;
    window.chrome.webview.postMessage('fit-height:' + height);
  };
  const queue = () => { if (!queued) { queued = true; requestAnimationFrame(measure); } };
  const start = () => {
    const board = document.getElementById('work-board');
    if (!board) return;
    new MutationObserver(queue).observe(board, {childList: true, subtree: true, attributes: true, characterData: true});
    new ResizeObserver(queue).observe(board);
    window.addEventListener('resize', queue);
    window.addEventListener('load', queue);
    if (document.fonts && document.fonts.ready) document.fonts.ready.then(queue);
    queue();
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();";
    private const string FitPrefix = "\"fit-height:";
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    private readonly bool fitsContent;
    private int seamBottom;        // 처음 열릴 때의 아래쪽 끝 = 마을 띠 바로 위
    private int baseHeight = -1;   // 내용이 적을 때의 높이 (처음 높이, 또는 사용자가 직접 맞춘 높이)
    private int anchorTop;         // 사용자가 둔 위쪽 위치
    private int fittedHeight = -1;

    [STAThread]
    public static void Main(string[] args)
    {
        if ((args.Length < 1 || args.Length > 2 || (args.Length == 2 && args[1] != "board")) || !int.TryParse(args[0], out int team) || team <= 0) return;
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        var first = Console.ReadLine();
        if (!TryBounds(first, out var bounds)) return;
        string token = Console.ReadLine();
        using (var panel = new MeetingPanel(team, token, args.Length == 2))
        {
            panel.Bounds = bounds;
            panel.seamBottom = bounds.Bottom;
            Application.Run(panel);
        }
    }

    private MeetingPanel(int team, string token, bool board)
    {
        page = new Uri(Origin + RoomPath + "?team=" + team + "&panel=1&station=" + (board ? "work&view=work" : "meeting"));
        accessToken = token;
        fitsContent = board;
        ResizeEnd += (s,e) => {
            // 사용자가 창을 옮기거나 크기를 바꾸면 그 자리와 높이를 새 기준으로 삼는다.
            if (!fitsContent || baseHeight < 0 || WindowState != FormWindowState.Normal) return;
            if (Height != fittedHeight) { baseHeight = Height; fittedHeight = Height; }
            anchorTop = Top;
        };
        Text = board ? "옆집엘프 · 작업대" : "옆집엘프 · 회의 패널";
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(320,240);
        SizeChanged += (s,e) => NotifyFrame();
        var close = new Button { Text = "패널 닫기 · 통화 종료", AutoSize = true, Dock = DockStyle.Right };
        close.Click += (s,e) => Close();
        status.BackColor = Color.FromArgb(255,234,207);
        status.ForeColor = Color.FromArgb(61,38,26);
        bar.Controls.Add(close);
        bar.Controls.Add(retry);
        Controls.Add(web);
        Controls.Add(status);
        Controls.Add(bar);
        status.Text = "회의실을 여는 중…";
        retry.Click += async (s,e) => await LoadRoom();
        Shown += async (s,e) => { ReadCommands(); await LoadRoom(); };
    }

    private static bool TryBounds(string line, out Rectangle rect)
    {
        rect = Rectangle.Empty;
        string[] fields = (line ?? "").Split(' ');
        if (fields.Length != 4 || !int.TryParse(fields[0], out int x) || !int.TryParse(fields[1], out int y) ||
            !int.TryParse(fields[2], out int w) || !int.TryParse(fields[3], out int h) || w < 1 || h < 1) return false;
        rect = new Rectangle(x, y, w, h);
        return true;
    }

    private async void ReadCommands()
    {
        // Console.In may use a synchronous reader even for ReadLineAsync on .NET Framework.
        while (!IsDisposed)
        {
            string line = await Task.Run(() => Console.ReadLine());
            if (IsDisposed) return;
            if (line == null || line == "close") { Close(); return; }
            if (line == "hide") { Hide(); continue; }
            if (line == "activate") { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Show(); Activate(); continue; }
            if (line == "show")
            {
                unfolding = true;
                try { Show(); }
                finally { unfolding = false; }
            }
        }
    }

    private bool Allowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.GetLeftPart(UriPartial.Authority) == Origin && uri.AbsolutePath == RoomPath;

    private void NotifyFrame()
    {
        if (!customFrame || !Allowed(web.CoreWebView2?.Source)) return;
        bool maximized = WindowState == FormWindowState.Maximized;
        web.CoreWebView2.PostWebMessageAsJson(maximized
            ? "{\"type\":\"window-frame\",\"maximized\":true}"
            : "{\"type\":\"window-frame\",\"maximized\":false}");
    }

    private void HandleFrameCommand(string command)
    {
        if (command == "\"use-window-frame\"")
        {
            customFrame = true;
            FormBorderStyle = FormBorderStyle.None;
            NotifyFrame();
            return;
        }
        if (!customFrame || fullscreen) return;
        int hit;
        switch (command)
        {
            case "\"minimize-window\"": WindowState = FormWindowState.Minimized; return;
            case "\"maximize-window\"":
                if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
                else
                {
                    var screen = Screen.FromHandle(Handle);
                    var work = screen.WorkingArea;
                    MaximizedBounds = new Rectangle(work.X - screen.Bounds.X, work.Y - screen.Bounds.Y,
                                                     work.Width, work.Height);
                    WindowState = FormWindowState.Maximized;
                }
                return;
            case "\"drag-window\"": hit = 2; break; // HTCAPTION
            case "\"resize-w\"": hit = 10; break; // Win32 sizing-border hit-test codes
            case "\"resize-e\"": hit = 11; break;
            case "\"resize-n\"": hit = 12; break;
            case "\"resize-nw\"": hit = 13; break;
            case "\"resize-ne\"": hit = 14; break;
            case "\"resize-s\"": hit = 15; break;
            case "\"resize-sw\"": hit = 16; break;
            case "\"resize-se\"": hit = 17; break;
            default: return;
        }
        if ((Control.MouseButtons & MouseButtons.Left) == 0) return;
        var pt = Cursor.Position;
        ReleaseCapture();
        SendMessage(Handle, WmNcLButtonDown, (IntPtr)hit,
                    (IntPtr)((pt.Y << 16) | (pt.X & 0xffff)));
    }

    private void FitHeight(double contentCss)
    {
        if (!fitsContent || fullscreen || IsDisposed || !web.Visible || WindowState != FormWindowState.Normal) return;
        if (baseHeight < 0) { baseHeight = Height; anchorTop = Top; }
        var work = Screen.FromHandle(Handle).WorkingArea;
        double scale = GetDpiForWindow(Handle) / 96.0 * web.ZoomFactor;
        int frame = Height - web.Height;   // 테두리, 그리고 연결 중일 때의 위쪽 막대
        int want = Math.Max(baseHeight, (int)Math.Ceiling(contentCss * scale) + frame);
        // 아래로 늘어나되 마을 띠는 덮지 않는다. 사용자가 창을 띠 아래까지 내려 둔 경우에만 작업 영역 끝까지 쓴다.
        bool aboveVillage = anchorTop + baseHeight <= seamBottom && seamBottom > work.Top && seamBottom <= work.Bottom;
        int limit = aboveVillage ? seamBottom : work.Bottom;
        int height = Math.Max(MinimumSize.Height, Math.Min(want, limit - work.Top));
        int top = anchorTop;
        if (top + height > limit) top = Math.Max(work.Top, limit - height);   // 더 내려갈 곳이 없으면 위로 늘어난다
        if (top == Top && height == Height) return;
        fittedHeight = height;
        SetBounds(Left, top, Width, height);
    }

    private void SetFullscreen(bool enabled)
    {
        if (fullscreen == enabled || IsDisposed) return;
        fullscreen = enabled;
        if (enabled)
        {
            var monitor = Screen.FromHandle(Handle).Bounds;
            previousState = WindowState;
            previousBounds = previousState == FormWindowState.Normal ? Bounds : RestoreBounds;
            previousBorder = FormBorderStyle;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            Bounds = monitor;
        }
        else
        {
            WindowState = FormWindowState.Normal;
            FormBorderStyle = previousBorder;
            Bounds = previousBounds;
            WindowState = previousState;
        }
    }

    private async Task LoadRoom()
    {
        retry.Visible = false;
        try
        {
            if (web.CoreWebView2 == null)
            {
                var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                           ProfileName, "WebView2");
                var env = await CoreWebView2Environment.CreateAsync(null, profile);
                if (IsDisposed) return;
                await web.EnsureCoreWebView2Async(env);
                var core = web.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreHostObjectsAllowed = false;
                if (fitsContent)
                {
                    await core.AddScriptToExecuteOnDocumentCreatedAsync(FitScript);
                    if (IsDisposed) return;
                }
                core.ContainsFullScreenElementChanged += (s,e) =>
                    SetFullscreen(core.ContainsFullScreenElement && Allowed(core.Source));
                core.NavigationStarting += (s,e) => { e.Cancel = !Allowed(e.Uri); if (!e.Cancel) bar.Visible = true; };
                core.WebMessageReceived += (s,e) => {
                    if (!Allowed(e.Source)) return;
                    if (e.WebMessageAsJson == "\"panel-ready\"") bar.Visible = false;
                    else if (e.WebMessageAsJson == "\"close-panel\"") BeginInvoke(new Action(Close));
                    else if (fitsContent && e.WebMessageAsJson.StartsWith(FitPrefix, StringComparison.Ordinal))
                    {
                        string json = e.WebMessageAsJson;
                        if (json.Length > FitPrefix.Length + 1 && json.Length < FitPrefix.Length + 8 &&
                            int.TryParse(json.Substring(FitPrefix.Length, json.Length - FitPrefix.Length - 1), out int css) && css > 0)
                            BeginInvoke(new Action(() => { if (!IsDisposed && Allowed(core.Source)) FitHeight(css); }));
                    }
                    else
                    {
                        string command = e.WebMessageAsJson;
                        BeginInvoke(new Action(() => { if (!IsDisposed && Allowed(core.Source)) HandleFrameCommand(command); }));
                    }
                };
                core.NewWindowRequested += (s,e) => {
                    e.Handled = true;
                    if (!e.IsUserInitiated || !Allowed(core.Source) ||
                        e.Uri != "https://github.com/jaeheumra-prog") return;
                    try {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                            FileName = e.Uri, UseShellExecute = true
                        });
                    }
                    catch (Exception error) {
                        System.Diagnostics.Debug.WriteLine("Could not open GitHub profile: " + error.GetType().Name);
                    }
                };
                core.PermissionRequested += (s,e) => {
                    e.SavesInProfile = false;
                    if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.GetLeftPart(UriPartial.Authority) != Origin)
                        e.State = CoreWebView2PermissionState.Deny;
                    else if (e.PermissionKind == CoreWebView2PermissionKind.Camera || e.PermissionKind == CoreWebView2PermissionKind.Microphone)
                        e.State = CoreWebView2PermissionState.Default;
                };
                core.NavigationCompleted += (s,e) => {
                    if (!e.IsSuccess || !Allowed(core.Source)) { Failure("회의 서버에 연결할 수 없어요."); return; }
                    status.Visible = retry.Visible = false;
                    web.Visible = true;
                    if (!string.IsNullOrEmpty(accessToken))
                    {
                        core.PostWebMessageAsString(accessToken);
                        accessToken = null;
                    }
                };
            }
            web.CoreWebView2.Navigate(page.AbsoluteUri);
        }
        catch (Exception) { if (!IsDisposed) Failure("회의 패널을 열 수 없어요. WebView2 런타임과 네트워크 연결를 확인하세요."); }
    }

    private void Failure(string message)
    {
        customFrame = false;
        SetFullscreen(false);
        FormBorderStyle = FormBorderStyle.Sizable;
        bar.Visible = true;
        status.Text = message;
        status.Visible = retry.Visible = true;
        web.Visible = false;
    }
}
