// ─────────────────────────────────────────────────────────────
// Contracts.cs  —  윤호(바탕화면)와 파트너(마을 띠)가 서로를 부르는 약속
//
//   ITeamLink      : 팀 데이터 창구. 지금은 가짜 팀원(MockTeamLink), 나중에 서버나 4대 직접 연결로 교체
//   IDesktopElf    : 바탕화면 엘프 (윤호가 만듦, 파트너가 부름)
//   IVillageStrip  : 마을 띠 (파트너가 만듦, 윤호가 부름)
//   MaeulLinks     : 위 셋을 꺼내 쓰는 곳.  예) MaeulLinks.Team.SendMail(...)
//
// 규칙
//   · 모든 함수와 알림은 메인 스레드(Update, 코루틴)에서만 부르고 받는다
//   · 이름을 바꾸거나 함수를 빼지 않는다. 필요한 게 생기면 윤호에게 말해서 추가한다
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul.Shared
{
    public interface ITeamLink
    {
        int MyId { get; }
        string TeamName { get; }
        string TeamCode { get; }                         // 팀 들어올 때 쓰는 코드 (예: SEON-4821)
        int TeamSize { get; }                            // 정원 2~6. 마을 집 수 = 정원, 아직 안 들어온 자리는 빈 집
        string MeetingUrl { get; }                       // 팀이 정해 둔 디스코드·미팅 링크

        IReadOnlyList<MemberState> Members { get; }      // 나 포함, 지금 들어와 있는 사람 (정원보다 적을 수 있음)
        MemberState GetMember(int id);                   // 나간 사람이면 null

        IReadOnlyList<Mail> MyMailbox { get; }           // 나에게 온 쪽지 (읽은 것 포함)
        int UnreadCount(int memberId);                   // 그 팀원 우편함의 안 읽은 개수 (깃발용, 내용은 안 줌)
        IReadOnlyList<Notice> Notices { get; }
        IReadOnlyList<Schedule> Schedules { get; }
        IReadOnlyList<Bulb> Bulbs { get; }
        IReadOnlyList<Parcel> Parcels { get; }           // 아직 안 연 상자 + 연 상자

        // ── 알림 ──
        event Action TeamChanged;                        // 누가 들어오거나 나감, 정원이 바뀜 → 집 다시 배치
        event Action<MemberState> MemberChanged;         // 상태·과제 모드·온라인이 바뀜
        event Action<Mail> MailArrived;                  // 나에게 새 우편이 옴
        event Action<int> MailboxChanged;                // 그 팀원(id)의 안 읽은 개수가 바뀜
        event Action<Notice> NoticeChanged;              // 새 공지, 또는 확인한 사람이 늘어남
        event Action<Schedule> ScheduleChanged;          // 일정 추가·변경
        event Action<Bulb> BulbLit;                      // 전구 하나가 켜짐
        event Action<Parcel> ParcelChanged;              // 택배 도착, 또는 받는 사람이 열어 봄

        // ── 바탕화면 쪽(윤호)이 주로 부르는 것 ──
        void SetMyStatus(string status, DateTime? until);
        void SetMyFocusMode(bool on);
        /// <summary>12/13 엘프 꾸미기 [저장]: 내 엘프 종류(santa/stripe/hood), 색 번호(0~7), 12/15 집(red/log/mushroom/timber).
        /// 팀원 화면에도 바뀐다 → MemberChanged</summary>
        void SetMyLook(string elfKind, int colorIndex, string houseKind);

        // ── 마을 쪽(파트너)이 주로 부르는 것 ──
        bool SendMail(int toId, string kind, string text);             // kind는 "note"(쪽지)만. 글자 수 넘으면 false
        void MarkMailRead(int mailId);
        void PostNotice(string text);
        void CheckNotice(int noticeId);
        void AddSchedule(string kind, string title, DateTime startAt, int durationMin);
        /// <summary>12/15 내가 올린 공지 고치기·지우기 (올린 사람만. 다른 사람 것이면 아무 일도 안 함)</summary>
        void EditNotice(int noticeId, string text);
        void DeleteNotice(int noticeId);
        /// <summary>12/15 내가 잡은 마감·회의 고치기·지우기 (잡은 사람만). 진행 중인 회의를 지우면 회의가 바로 끝난다</summary>
        void EditSchedule(int scheduleId, string title, DateTime startAt, int durationMin);
        void DeleteSchedule(int scheduleId);
        /// <summary>12/15 팀 회의방 링크(디스코드·줌 등) 정하기 → 광장의 [회의방 열기]가 켜진다</summary>
        void SetMeetingUrl(string url);
        /// <summary>보내기 전에 검사. 문제가 없으면 null, 있으면 이유 문장 (예: 50MB 초과)</summary>
        string TrySendParcel(int toId, string filePath);
        /// <summary>상자를 열어 saveFolder에 저장. 끝나면 저장된 경로(실패 시 null)를 돌려준다</summary>
        void OpenParcel(int parcelId, string saveFolder, Action<string> onSaved);

        // ── 함께한 시간 (12/11 추가, TogetherClock이 부름) ──
        //  전구 계산은 서버가 아니라 "온라인인 팀원 중 Id가 가장 작은 사람"의 앱(리더) 하나만 한다.
        //  그래야 다섯 대가 동시에 세도 전구가 한 번만 켜진다. 리더가 꺼지면 다음 사람이 이어서 센다.
        /// <summary>다음 전구까지 쌓인 함께한 시간 (팀 전체가 같은 값). 서버에 저장해 두어야 리더가 바뀌어도 이어진다</summary>
        TogetherProgress Together { get; }
        /// <summary>리더 앱만 부른다: 쌓인 시간 저장 (약 10초마다)</summary>
        void SaveTogether(TogetherProgress progress);
        /// <summary>리더 앱만 부른다: 전구 하나 켜기 → 모든 팀원에게 BulbLit 알림</summary>
        void LightBulb(string kind, int memberCount, DateTime slotStart);
    }

    public interface IDesktopElf
    {
        /// <summary>엘프가 다른 일(과제 모드, 잡혀 있음 등)을 안 하고 있으면 true</summary>
        bool IsFree { get; }
        /// <summary>바탕화면 엘프를 문까지 걸어가 들어가게 한다. 들어가면 onEntered를 부른다</summary>
        void GoIntoVillage(Action onEntered);
        /// <summary>마을 일을 마친 엘프를 바탕화면 문에서 다시 나오게 한다</summary>
        void ComeBackToDesktop();
    }

    public interface IVillageStrip
    {
        /// <summary>띠 윗면 높이 (월드 좌표). 접혀 있으면 마을 길(작업 표시줄 바로 위) 높이</summary>
        float TopY { get; }
        bool Folded { get; }
        event Action<bool> FoldChanged;
        /// <summary>집 위에 '독서 중 · 남은 N분' 표시. until이 null이면 지운다</summary>
        void ShowCountdown(int memberId, DateTime? until);
        /// <summary>바탕화면 엘프에게 파일을 끌어다 놓았을 때. 받는 사람을 묻고 택배로 보낸다</summary>
        void OnFileDropped(string path);
        /// <summary>12/15 "누구한테 보낼까?"를 고르는 중이면 true → 그동안 바탕화면 엘프는 제자리에 멈춘다</summary>
        bool PickingParcel { get; }
        /// <summary>전체 화면 앱(슬라이드쇼 등)이 앞에 있을 때 false로 숨긴다</summary>
        void SetVisible(bool visible);
    }

    /// <summary>세 창구를 꺼내 쓰는 곳. 부트스트랩(시험 씬 또는 본 씬)이 채워 넣는다.</summary>
    public static class MaeulLinks
    {
        public static ITeamLink Team;
        public static IDesktopElf DesktopElf;
        public static IVillageStrip Village;

        /// <summary>(있으면) 바탕화면 엘프 머리 위 말풍선 꼬리 끝 (IMGUI 좌표). 엘프가 안 보이면 false.
        /// 마을 쪽 "누구한테 보낼까?" 같은 질문을 엘프가 묻는 것처럼 띄울 때 쓴다. 시험 씬에는 없을 수 있음(null)</summary>
        public static GuiAnchor ElfHead;
        public delegate bool GuiAnchor(out Vector2 gui);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Team = null; DesktopElf = null; Village = null; ElfHead = null; }
    }
}
