// ─────────────────────────────────────────────────────────────
// MyMeeting.cs  —  회의에서 나 혼자 나가기 (12/15)
//
//  게시판으로 잡은 회의 시간에는 모두 "회의 중"이 되고 엘프가 모닥불로 간다.
//  광장의 [회의 나가기]를 누르면 그 회의 동안만 나는 빠진다 → 상태가 원래대로(작업 중·쉬는 중…) 돌아가고 엘프는 집으로.
//  [다시 참여]를 누르면 다시 회의 중. 다음 회의는 다시 자동으로 참여
//  MyStatusLink(바탕화면 쪽)와 VillageStrip(마을 쪽)이 같이 본다
//
//  12/15 v0.1.8 회의 패널: [회의 광장 열기]로 회의 패널(통화 창)을 띄워 두는 동안 InCall = true
//   → 내 상태가 "회의 중"(끝 시각 없음)이 되고, 모두의 마을에서 모닥불에 불이 들어오고 내 엘프가 모닥불 뒤에 앉는다.
//   패널을 닫으면 원래 상태로 돌아가고 엘프는 집으로. 정해 둔 회의 일정이 없어도 된다
// ─────────────────────────────────────────────────────────────
using System;

namespace BatangMaeul.Shared
{
    public static class MyMeeting
    {
        /// <summary>내가 나간 회의 일정 id (없으면 -1)</summary>
        public static int LeftId { get; private set; } = -1;
        public static event Action Changed;

        public static bool HasLeft(Schedule meeting) { return meeting != null && meeting.Id == LeftId; }

        public static void Leave(Schedule meeting)
        {
            if (meeting == null) return;
            LeftId = meeting.Id;
            if (Changed != null) Changed();
        }

        public static void Rejoin()
        {
            LeftId = -1;
            if (Changed != null) Changed();
        }

        /// <summary>12/15 회의 패널(통화 창)을 띄워 둔 동안 true</summary>
        public static bool InCall { get; private set; }

        public static void SetInCall(bool on)
        {
            if (InCall == on) return;
            InCall = on;
            if (Changed != null) Changed();
        }

        /// <summary>서버가 회의실 참가자 목록을 주는 중이면 true (그때는 그 목록이 정답)</summary>
        public static bool ServerRoomInfo { get; set; }

        /// <summary>회의실에 앉을 사람.
        /// 서버가 참가자 목록을 주면: 회의 패널에서 [회의 참가]를 누른 사람 (회의 창 무대와 똑같은 사람·수)
        /// 아직 안 주면: 회의 패널을 띄운 사람 = 접속 중 + "회의 중" + 끝 시각 없음 (손으로 고른 대면 회의는 끝 시각이 있음)</summary>
        public static bool IsCalling(MemberState m)
        {
            if (m == null) return false;
            if (ServerRoomInfo) return m.InMeetingRoom;
            return m.Online && m.Status == StatusCode.Meet && !m.StatusUntil.HasValue;
        }
    }
}
