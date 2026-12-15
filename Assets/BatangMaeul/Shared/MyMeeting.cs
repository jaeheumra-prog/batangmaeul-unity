// ─────────────────────────────────────────────────────────────
// MyMeeting.cs  —  회의에서 나 혼자 나가기 (12/15)
//
//  게시판으로 잡은 회의 시간에는 모두 "회의 중"이 되고 엘프가 모닥불로 간다.
//  광장의 [회의 나가기]를 누르면 그 회의 동안만 나는 빠진다 → 상태가 원래대로(작업 중·쉬는 중…) 돌아가고 엘프는 집으로.
//  [다시 참여]를 누르면 다시 회의 중. 다음 회의는 다시 자동으로 참여
//  MyStatusLink(바탕화면 쪽)와 VillageStrip(마을 쪽)이 같이 본다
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
    }
}
