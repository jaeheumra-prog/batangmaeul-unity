#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BatangMaeul.Village
{
    public partial class VillageStrip
    {
        Process panel;
        bool openingPanel, panelHidden;
        RectInt lastPanelBounds;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr previous, string className, string title);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        static IntPtr PlayerWindow()
        {
            using var current = Process.GetCurrentProcess();
            IntPtr handle = IntPtr.Zero;
            while ((handle = FindWindowEx(IntPtr.Zero, handle, "UnityWndClass", null)) != IntPtr.Zero)
            {
                GetWindowThreadProcessId(handle, out uint pid);
                if (pid == current.Id) return handle;
            }
            return IntPtr.Zero;
        }

        RectInt PanelBounds()
        {
            var area = MaeulSpace.WorkArea;
            int seam = Mathf.RoundToInt(MaeulSpace.ToScreenPx(new Vector2(0, TopY)).y);
            return new RectInt(area.Left, area.Top, area.Width, Mathf.Max(1, seam - area.Top));
        }

        void SendBounds()
        {
            lastPanelBounds = PanelBounds();
            var r = lastPanelBounds;
            panel.StandardInput.WriteLine($"{r.x} {r.y} {r.width} {r.height}");
        }

        void StopPanel()
        {
            if (panel == null) return;
            try { panel.StandardInput.Close(); } catch (IOException) { }
            panel.Dispose();
            panel = null;
        }

        void UpdatePanel()
        {
            if (panel == null) return;
            if (panel.HasExited) { StopPanel(); return; }
            try
            {
                bool hidden = folded || !visible;
                if (!hidden && PanelBounds() != lastPanelBounds) SendBounds();
                if (hidden == panelHidden) return;
                panel.StandardInput.WriteLine(hidden ? "hide" : "show");
                panelHidden = hidden;
            }
            catch (IOException) { StopPanel(); }
        }

        async void TogglePanel(ServerTeamLink team)
        {
            if (openingPanel) return;
            if (panel != null) { StopPanel(); return; }
            openingPanel = true;
            try
            {
                // Refresh the normal app session before handing it to our local meeting page.
                await team.Api.Json("GET", "/users/me");
                if (!this || !team || Team != team || folded || !visible) return;
                var window = PlayerWindow();
                if (window == IntPtr.Zero) throw new InvalidOperationException();
                string folder = Directory.GetParent(Application.dataPath).FullName;
                panel = Process.Start(new ProcessStartInfo {
                    FileName = Path.Combine(folder, "MeetingPanel", "MeetingPanel.exe"),
                    Arguments = window.ToInt64() + " " + team.TeamId,
                    RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true
                });
                panelHidden = false;
                SendBounds();
                panel.StandardInput.WriteLine(team.Api.MeetingSession);
            }
            catch (Exception) { StopPanel(); if (this) Say("회의 패널을 열 수 없어요. 네트워크 연결과 설치 폴더를 확인하세요."); }
            finally { openingPanel = false; }
        }
    }
}
#endif
