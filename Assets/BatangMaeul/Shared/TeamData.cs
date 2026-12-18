// ─────────────────────────────────────────────────────────────
// TeamData.cs  —  팀이 주고받는 데이터의 모양 (서버 ERD와 같은 칸)
//
// 이 폴더(Shared)는 윤호가 관리한다. 파트너는 읽기만 하고, 바꿀 게 있으면 윤호에게 말하기.
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul.Shared
{
    /// <summary>상태 코드 (서버 tblSTATUS_TYPES 와 같은 값)</summary>
    public static class StatusCode
    {
        public const string Work = "work";        // 작업 중
        public const string Read = "read";        // 독서 중 (직접 고름)
        public const string Offline = "offline";  // 오프라인 작업 중 (직접 고름)
        public const string Meet = "meet";        // 회의 중
        public const string Rest = "rest";        // 쉬는 중
        public const string Away = "away";        // 자리 비움

        public static readonly string[] All = { Work, Read, Offline, Meet, Rest, Away };

        /// <summary>컴퓨터 앞에 있는 상태 (쪽지를 바로 읽고, 공지를 바로 확인할 수 있음)</summary>
        public static bool AtComputer(string s) { return s == Work || s == Rest; }
    }

    /// <summary>상태별 이름·불빛·아이콘. 마을 띠는 여기서 색과 아이콘을 꺼내 쓴다.</summary>
    public struct StatusStyle
    {
        public string Code, Label, Icon;
        public bool HasLight;      // false = 불 꺼짐 (접힌 탭 점·함께한 시간에서 "불 켜짐"으로 안 봄)
        public Color Light;
        public Color Window;       // 12/15 집 창문 색 (상태마다 다름). 앱이 꺼진 사람은 OffWindow

        /// <summary>12/15 앱이 꺼진 사람: 이름표 "꺼짐" + 검은 창문</summary>
        public const string OffLabel = "꺼짐";
        public static readonly Color OffWindow = new Color(0.07f, 0.07f, 0.09f, 1f);
        public bool CountsTogether; // 함께한 시간(전구) 계산에 들어가는지
        public bool Manual;         // 사용자가 직접 고르는 상태인지

        static readonly Dictionary<string, StatusStyle> table = new Dictionary<string, StatusStyle>
        {
            // 12/15 창문 색 정리: 작업 노랑 · 독서 주황 · 오프라인 작업 초록 · 회의 보라 · 쉬는 중 파랑 · 자리 비움 회색 · (앱 꺼짐 검정)
            { StatusCode.Work,    Make(StatusCode.Work,    "작업 중",          "laptop", "#ffd37a", true,  false) },
            { StatusCode.Read,    Make(StatusCode.Read,    "독서 중",          "book",   "#ffa04d", true,  true)  },
            { StatusCode.Offline, Make(StatusCode.Offline, "오프라인 작업 중", "pencil", "#8edc7c", true,  true)  },
            { StatusCode.Meet,    Make(StatusCode.Meet,    "회의 중",          "talk",   "#b98ce0", true,  true)  },
            { StatusCode.Rest,    Make(StatusCode.Rest,    "쉬는 중",          "mug",    "#78aee6", false, false) },
            { StatusCode.Away,    Make(StatusCode.Away,    "자리 비움",        "chair",  null,      false, false, "#8d92a3") },
        };

        static StatusStyle Make(string code, string label, string icon, string hex, bool together, bool manual, string window = null)
        {
            StatusStyle s = new StatusStyle();
            s.Code = code; s.Label = label; s.Icon = icon; s.CountsTogether = together; s.Manual = manual;
            s.HasLight = hex != null;
            s.Light = hex != null ? Hex(hex) : new Color(0.17f, 0.21f, 0.34f, 1f);
            s.Window = window != null ? Hex(window) : s.Light;
            return s;
        }

        public static StatusStyle Get(string code)
        {
            StatusStyle s;
            return code != null && table.TryGetValue(code, out s) ? s : table[StatusCode.Away];
        }

        public static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.white;
        }
    }

    public static class TeamLimits
    {
        public const int MaxTextLength = 100;                 // 쪽지·공지 글자 수
        public const long MaxFileBytes = 50L * 1024 * 1024;   // 택배 파일 1개 50MB
        public const int MinTeamSize = 2;                     // 팀 정원 (팀 만들 때 고름)
        public const int MaxTeamSize = 6;
    }

    /// <summary>엘프 색 (12/13 엘프 꾸미기: 채영 8색). 엘프 모자(고깔은 옷까지)·집 지붕·접힌 탭 점에 같이 쓴다.
    /// 아직 고르지 않은 사람은 자리 번호(Slot)로 기본 색을 받는다 (예전 6색과 비슷한 색으로 겹치지 않게).</summary>
    public static class TeamColors
    {
        public static readonly string[] Names = { "빨강", "주황", "노랑", "초록", "하늘", "파랑", "보라", "분홍" };
        public static readonly Color32[] Palette =
        {
            new Color32(232, 64, 64, 255), new Color32(240, 136, 48, 255), new Color32(236, 196, 52, 255), new Color32(60, 176, 92, 255),
            new Color32(84, 178, 232, 255), new Color32(72, 100, 212, 255), new Color32(152, 100, 214, 255), new Color32(238, 118, 168, 255),
        };
        public static int Count { get { return Palette.Length; } }
        // 자리 0~5의 기본 색 (예전 빨강·보라·청록·초록·주황·분홍 순서와 맞춤)
        static readonly int[] SlotDefault = { 0, 6, 4, 3, 1, 7, 5, 2 };

        /// <summary>자리 번호의 기본 색 번호</summary>
        public static int DefaultIndex(int slot)
        {
            int i = ((slot % SlotDefault.Length) + SlotDefault.Length) % SlotDefault.Length;
            return SlotDefault[i];
        }

        /// <summary>색 번호(0~7) → 색. 범위 밖이면 그 자리의 기본 색</summary>
        public static Color Get(int index)
        {
            if (index < 0 || index >= Palette.Length) index = 0;
            return Palette[index];
        }

        /// <summary>팀원의 지금 색 번호: 고른 색이 있으면 그 색, 없으면 자리 기본 색</summary>
        public static int IndexOf(MemberState m)
        {
            if (m == null) return 0;
            return m.ColorIndex >= 0 && m.ColorIndex < Palette.Length ? m.ColorIndex : DefaultIndex(m.Slot);
        }
    }

    /// <summary>12/15 집 디자인 (village_houses 순서와 같음: red, log, mushroom, timber)</summary>
    public static class HouseKinds
    {
        public static readonly string[] Ids = { "red", "log", "mushroom", "timber" };
        public static readonly string[] Names = { "오두막", "통나무집", "버섯집", "목조집" };
        public static int IndexOf(string kind) { return Array.IndexOf(Ids, kind); }
        /// <summary>팀원의 집 번호: 고른 집이 있으면 그 집, 없으면 자리 번호 순서대로</summary>
        public static int IndexFor(MemberState m)
        {
            if (m == null) return 0;
            int i = IndexOf(m.HouseKind);
            return i >= 0 ? i : ((m.Slot % Ids.Length) + Ids.Length) % Ids.Length;
        }
        public static string Of(MemberState m) { return Ids[IndexFor(m)]; }
    }

    /// <summary>12/15 이름 길이: 가입할 때 8글자까지. 이미 긴 이름은 앞 7글자 + "…"로 보여 줌 (쪽지·택배 이름 칸 넘침 방지)</summary>
    public static class TeamText
    {
        public const int MaxNameLength = 8;   // 새로 가입할 때 아이디 최대 길이 (12/16: 이미 긴 이름은 그대로 두고, 그릴 때 자리 맞춰 줄임)
        public static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name ?? "";
            name = name.Trim();
            return name.Length <= MaxNameLength ? name : name.Substring(0, MaxNameLength - 1) + "…";
        }
    }

    /// <summary>엘프 종류 (Art/Elf 아래 폴더 이름과 같음)</summary>
    public static class ElfKinds
    {
        public static readonly string[] Ids = { "santa", "stripe", "hood" };
        public static readonly string[] Names = { "산타", "줄무늬", "고깔" };
        /// <summary>옷 레이어(_cloth)까지 내 색을 입히는 종류. 12/13: 셋 다 모자만 (고깔도 고깔 = 모자 레이어).
        /// 고깔의 _cloth 레이어는 갈색 웃옷이라 칠하면 시안(갈색 웃옷 그대로)과 달라진다. 바지까지 바꾸려면 바지 색 레이어가 필요</summary>
        public static bool TintsCloth(string kind) { return false; }
        public static int IndexOf(string kind) { return Array.IndexOf(Ids, kind); }
        /// <summary>아직 고르지 않은 사람: 자리 번호 순서대로</summary>
        public static string Default(int slot) { return Ids[((slot % Ids.Length) + Ids.Length) % Ids.Length]; }
        public static string Of(MemberState m)
        {
            if (m == null) return Ids[0];
            return IndexOf(m.ElfKind) >= 0 ? m.ElfKind : Default(m.Slot);
        }
    }

    // ───────────── 데이터 칸 ─────────────

    /// <summary>팀원 한 명의 지금 모습 (tblMEMBERS)</summary>
    [Serializable]
    public class MemberState
    {
        public int Id;
        public string Name = "";
        public int Slot;                   // 마을 집 번호 0 ~ 정원-1 (팀 안에서 겹치지 않음)
        public Color HatColor = Color.white;   // = TeamColors.Get(TeamColors.IndexOf(this)). 링크가 채워 준다
        public string ElfKind = "";        // 12/13 엘프 꾸미기: santa / stripe / hood (빈칸 = 아직 안 고름 → 자리 순서)
        public int ColorIndex = -1;        // 12/13 엘프 꾸미기: 0~7 (TeamColors.Palette), -1 = 아직 안 고름 → 자리 기본 색
        public string HouseKind = "";      // 12/15 집 디자인: red / log / mushroom / timber (빈칸 = 자리 순서)
        public string Status = StatusCode.Away;
        public DateTime StatusSince = DateTime.Now;
        public DateTime? StatusUntil;      // 직접 고른 상태(독서 30분 등)가 끝나는 시각, 없으면 null
        public string WorkTitle, WorkHelp;
        public DateTime? WorkSince;
        public bool WorkRoom;
        public bool FocusMode;             // 과제 모드 켜짐 (무엇을 막는지는 공유하지 않음)
        public bool Online = true;         // 2분 넘게 신호가 없으면 false
        public bool IsMe;
        /// <summary>12/15 회의 패널(모닥불 회의실)에서 [회의 참가]를 누른 사람. 서버가 참가자 목록을 줄 때만 채워짐</summary>
        public bool InMeetingRoom;
    }

    /// <summary>쪽지 (tblMAIL). 내용은 받는 사람에게만 온다. 12/13: 엽서는 없앰 → 예전에 온 card도 쪽지로 보여 준다</summary>
    [Serializable]
    public class Mail
    {
        public int Id;
        public int FromId, ToId;
        public string Kind = "note";       // note 쪽지 (12/13 엽서 card는 없앰)
        public string Text = "";
        public DateTime SentAt;
        public DateTime? ReadAt;
        public bool IsRead { get { return ReadAt.HasValue; } }
    }

    /// <summary>공지 (tblNOTICES + tblNOTICE_CHECKS)</summary>
    [Serializable]
    public class Notice
    {
        public int Id;
        public int AuthorId;
        public string Text = "";
        public DateTime CreatedAt;
        public readonly List<int> CheckedBy = new List<int>();   // 확인한 팀원 id
    }

    /// <summary>마감·회의 일정 (tblSCHEDULES)</summary>
    [Serializable]
    public class Schedule
    {
        public int Id;
        public int AuthorId;
        public string Kind = "deadline";   // deadline 마감 · meeting 회의
        public string Title = "";
        public DateTime StartAt;
        public int DurationMin;            // 회의 길이, 마감이면 0
        public bool IsMeeting { get { return Kind == "meeting"; } }
        public DateTime EndAt { get { return StartAt.AddMinutes(DurationMin); } }
    }

    /// <summary>함께한 시간 전구 (tblBULBS). 팀 단위로만, 누가 몇 시간 했는지는 없다.</summary>
    [Serializable]
    public class Bulb
    {
        public int Id;
        public DateTime SlotStart;
        public string Kind = "normal";     // normal · star(5명 모두) · meeting(보라)
        public int MemberCount;
    }

    /// <summary>함께한 시간: 다음 전구까지 쌓인 초 (팀에 하나). 30분(1800초)이 차면 전구 하나</summary>
    [Serializable]
    public class TogetherProgress
    {
        public double Seconds;          // 둘 이상이 불 켜진(작업·독서·오프라인·회의) 상태로 겹친 시간
        public double MeetingSeconds;   // 그중 둘 이상이 회의 중이던 시간 → 절반 넘으면 보라 전구
        public double AllSeconds;       // 그중 정원 모두가 불 켜진 시간 → 30분 다 채우면 별 전구
        public int MaxMembers;          // 이번 전구 동안 가장 많이 같이 있던 사람 수
        public DateTime StartedAt;      // 이번 전구가 쌓이기 시작한 때

        public TogetherProgress Clone()
        {
            return (TogetherProgress)MemberwiseClone();
        }
    }

    /// <summary>파일 택배 (tblPARCELS)</summary>
    [Serializable]
    public class Parcel
    {
        public int Id;
        public int FromId, ToId;
        public string FileName = "";
        public long FileSize;
        public DateTime SentAt;
        public DateTime? OpenedAt;         // null 이면 받는 사람 집 앞에 상자가 보임
        public bool IsOpened { get { return OpenedAt.HasValue; } }
    }
}
