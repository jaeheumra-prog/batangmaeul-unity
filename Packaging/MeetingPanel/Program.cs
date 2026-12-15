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
    private sealed class PanelOwner : IWin32Window { public IntPtr Handle { get; set; } }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length != 2 || !long.TryParse(args[0], out long hwnd) || hwnd == 0 ||
            !int.TryParse(args[1], out int team) || team <= 0) return;
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        var first = Console.ReadLine();
        if (!TryBounds(first, out var bounds)) return;
        string token = Console.ReadLine();
        using (var panel = new MeetingPanel(team, token))
        {
            panel.Bounds = bounds;
            panel.Show(new PanelOwner { Handle = new IntPtr(hwnd) });
            Application.Run(panel);
        }
    }

    private MeetingPanel(int team, string token)
    {
        page = new Uri(Origin + RoomPath + "?team=" + team + "&panel=1");
        accessToken = token;
        Text = "옆집엘프 · 회의 패널";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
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
            if (line == "show") { Show(); continue; }
            if (TryBounds(line, out var rect)) Bounds = rect;
        }
    }

    private bool Allowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.GetLeftPart(UriPartial.Authority) == Origin && uri.AbsolutePath == RoomPath;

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
                core.NavigationStarting += (s,e) => { e.Cancel = !Allowed(e.Uri); if (!e.Cancel) bar.Visible = true; };
                core.WebMessageReceived += (s,e) => {
                    if (!Allowed(e.Source)) return;
                    if (e.WebMessageAsJson == "\"panel-ready\"") bar.Visible = false;
                    if (e.WebMessageAsJson == "\"close-panel\"") BeginInvoke(new Action(Close));
                };
                core.NewWindowRequested += (s,e) => e.Handled = true;
                core.PermissionRequested += (s,e) => {
                    e.SavesInProfile = false;
                    if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.GetLeftPart(UriPartial.Authority) != Origin)
                        e.State = CoreWebView2PermissionState.Deny;
                    else if (e.PermissionKind == CoreWebView2PermissionKind.Camera || e.PermissionKind == CoreWebView2PermissionKind.Microphone)
                        e.State = CoreWebView2PermissionState.Default;
                };
                core.NavigationCompleted += (s,e) => {
                    if (!e.IsSuccess || !Allowed(core.Source)) { Failure("실험용 회의 서버에 연결할 수 없어요."); return; }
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
        catch (Exception) { if (!IsDisposed) Failure("회의 패널을 열 수 없어요. WebView2 런타임과 로컬 서버를 확인하세요."); }
    }

    private void Failure(string message)
    {
        bar.Visible = true;
        status.Text = message;
        status.Visible = retry.Visible = true;
        web.Visible = false;
    }
}
