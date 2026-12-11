// ─────────────────────────────────────────────────────────────
// VillageExampleButtons.cs  —  ITeamLink 쓰는 법 예시 버튼 (지워도 됨)
//
//  '내가' 하는 행동(쪽지 보내기, 공지 올리기, 우편 읽기, 상자 열기 등)을 어떻게 부르는지 보여 준다.
//  파트너가 진짜 쪽지 창·게시판을 만들면 이 파일은 지우면 된다.
// ─────────────────────────────────────────────────────────────
using System;
using System.IO;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul.Village
{
    public class VillageExampleButtons : MonoBehaviour
    {
        Rect panel = new Rect(0, 90, 300, 10);
        bool placed;
        string result = "";

        ITeamLink Team { get { return MaeulLinks.Team; } }

        void OnGUI()
        {
            if (Team == null) return;
            MaeulGui.Ensure();
            if (!placed) { panel.x = Screen.width - 316; placed = true; }
            panel = GUILayout.Window(40312, panel, Draw, "예시: 내가 하는 행동", MaeulGui.Window, GUILayout.Width(300));
        }

        void Draw(int id)
        {
            VillageStrip strip = MaeulLinks.Village as VillageStrip;
            MemberState mate = FirstMate();

            if (GUILayout.Button(mate != null ? mate.Name + "에게 쪽지 (엘프 배달)" : "쪽지 보낼 팀원 없음", MaeulGui.Button) && mate != null && strip != null)
                strip.SendMailWithElf(mate.Id, "note", "오늘도 고생 많았어");

            if (GUILayout.Button("공지 올리기", MaeulGui.Button))
                Team.PostNotice("발표 자료는 금요일까지");

            if (GUILayout.Button("회의 일정 (1분 뒤, 30분)", MaeulGui.Button))
                Team.AddSchedule("meeting", "팀 회의", DateTime.Now.AddMinutes(1), 30);

            int unread = 0;
            foreach (Mail m in Team.MyMailbox) if (!m.IsRead) unread++;
            if (GUILayout.Button("내 우편 읽기 (" + unread + ")", MaeulGui.Button)) ReadFirst();

            int boxes = 0;
            foreach (Parcel p in Team.Parcels) if (p.ToId == Team.MyId && !p.IsOpened) boxes++;
            if (GUILayout.Button("내 상자 열기 (" + boxes + ")", MaeulGui.Button)) OpenFirst();

            if (GUILayout.Button("내 상태: 독서 30분", MaeulGui.Button))
                Team.SetMyStatus(StatusCode.Read, DateTime.Now.AddMinutes(30));

            GUILayout.Space(4);
            GUILayout.Label(Summary(), MaeulGui.Small);
            if (result.Length > 0) GUILayout.Label(result, MaeulGui.Small);
            GUI.DragWindow(new Rect(0, 0, 10000, 28));
        }

        MemberState FirstMate()
        {
            foreach (MemberState m in Team.Members) if (!m.IsMe && StatusCode.AtComputer(m.Status)) return m;
            foreach (MemberState m in Team.Members) if (!m.IsMe) return m;
            return null;
        }

        void ReadFirst()
        {
            foreach (Mail m in Team.MyMailbox)
            {
                if (m.IsRead) continue;
                Team.MarkMailRead(m.Id);
                result = Team.GetMember(m.FromId).Name + ": \"" + m.Text + "\"";
                return;
            }
            result = "안 읽은 우편이 없어요. 가짜 팀원 패널에서 '쪽지 받기'를 눌러 보세요.";
        }

        void OpenFirst()
        {
            foreach (Parcel p in Team.Parcels)
            {
                if (p.ToId != Team.MyId || p.IsOpened) continue;
                // 시험할 때는 다운로드 폴더 대신 앱 저장 폴더에 받는다
                string folder = Path.Combine(Application.persistentDataPath, "받은 택배");
                Team.OpenParcel(p.Id, folder, saved => { result = saved != null ? "저장: " + saved : "저장 실패"; });
                return;
            }
            result = "열 상자가 없어요. 가짜 팀원 패널에서 '택배 받기'를 눌러 보세요.";
        }

        string Summary()
        {
            string s = "공지 " + Team.Notices.Count + "개 · 전구 " + Team.Bulbs.Count + "/16";
            foreach (Schedule d in Team.Schedules)
            {
                if (d.IsMeeting) continue;
                int dday = (d.StartAt.Date - DateTime.Now.Date).Days;
                if (dday < 0) continue;
                s += " · " + d.Title + (dday == 0 ? " D-DAY" : " D-" + dday);
            }
            return s;
        }
    }
}
