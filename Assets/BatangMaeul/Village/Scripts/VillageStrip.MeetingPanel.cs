#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul.Village
{
    public partial class VillageStrip
    {
        Process panel, workPanel;
        bool openingWork;
        bool openingPanel, panelHidden;
        // 12/20 작업대 창은 회의 창보다 작게 연다 (가로 20.5%, 세로 578까지 = 1920×1080에서 창틀을 뺀 실제 창 378×539). 회의 창은 그대로 40% · 760
        RectInt InitialPanelBounds(float share = 0.4f, float tall = 760f)
        {
            var area = MaeulSpace.WorkArea;
            int seam = Mathf.RoundToInt(MaeulSpace.ToScreenPx(new Vector2(0, TopY)).y);
            int bottom = Mathf.Clamp(seam, area.Top + 1, area.Bottom);
            int width = Mathf.Max(1, Mathf.RoundToInt(area.Width * share));
            int height = Mathf.Min(bottom - area.Top, Mathf.RoundToInt(tall * MaeulSpace.UiScale));
            return new RectInt(area.Right - width, bottom - height, width, height);
        }

        void StopPanel()
        {
            MyMeeting.SetInCall(false);   // 12/15 패널을 닫으면 원래 상태로 → 마을 모닥불에서 일어나 집으로
            if (panel == null) return;
            try { panel.StandardInput.Close(); } catch (IOException) { }
            panel.Dispose();
            panel = null;
        }

        void CloseWorkPanel()
        {
            if (workPanel == null) return;
            try { workPanel.StandardInput.Close(); } catch (IOException) { }
            workPanel.Dispose();
            workPanel = null;
        }

        async void OpenWorkBoard(ServerTeamLink team)
        {
            if (openingWork) return;
            if (workPanel != null && !workPanel.HasExited)
            {
                try { workPanel.StandardInput.WriteLine("activate"); return; }
                catch (IOException) { CloseWorkPanel(); }
            }
            CloseWorkPanel();
            openingWork = true;
            try
            {
                await team.Api.Json("GET", "/users/me");
                if (!this || Team != team) return;
                string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "MeetingPanel", "MeetingPanel.exe");
                workPanel = Process.Start(new ProcessStartInfo(path, team.TeamId + " board") {
                    RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true
                });
                var r = InitialPanelBounds(0.205f, 578f);
                workPanel.StandardInput.WriteLine($"{r.x} {r.y} {r.width} {r.height}");
                workPanel.StandardInput.WriteLine(team.Api.MeetingSession);
                CloseBoard();
            }
            catch (Exception) { CloseWorkPanel(); if (this) Say("작업 보드를 열 수 없어요."); }
            finally { openingWork = false; }
        }

        void UpdatePanel()
        {
            if (panel == null) return;
            if (panel.HasExited) { StopPanel(); return; }
            try
            {
                // Other applications cover this ordinary window through normal Windows z-order.
                // 12/16 마을 띠를 접어도 회의 창은 그대로 둔다 (접으면 회의가 꺼진 것처럼 보였음). 닫기는 창의 × / [회의 패널 닫기]
                bool hidden = false;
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
                // Refresh the app session before handing it to the meeting page.
                await team.Api.Json("GET", "/users/me");
                if (!this || !team || Team != team || folded || !visible) return;
                string folder = Directory.GetParent(Application.dataPath).FullName;
                panel = Process.Start(new ProcessStartInfo {
                    FileName = Path.Combine(folder, "MeetingPanel", "MeetingPanel.exe"),
                    Arguments = team.TeamId.ToString(),
                    RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true
                });
                panelHidden = false;
                var r = InitialPanelBounds();
                panel.StandardInput.WriteLine($"{r.x} {r.y} {r.width} {r.height}");
                panel.StandardInput.WriteLine(team.Api.MeetingSession);
                MyMeeting.SetInCall(true);    // 12/15 패널을 띄운 동안 "회의 중" → 모두의 마을 모닥불에 앉음
            }
            catch (Exception) { StopPanel(); if (this) Say("회의 패널을 열 수 없어요. 네트워크 연결과 설치 폴더를 확인하세요."); }
            finally { openingPanel = false; }
        }
    }
}
#endif
