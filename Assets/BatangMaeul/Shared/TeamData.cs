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
        public bool HasLight;      // false = 불 꺼짐
        public Color Light;
        public bool CountsTogether; // 함께한 시간(전구) 계산에 들어가는지
        public bool Manual;         // 사용자가 직접 고르는 상태인지

        static readonly Dictionary<string, StatusStyle> table = new Dictionary<string, StatusStyle>
        {
            { StatusCode.Work,    Make(StatusCode.Work,    "작업 중",          "laptop", "#ffd37a", true,  false) },
            { StatusCode.Read,    Make(StatusCode.Read,    "독서 중",          "book",   "#ffd37a", true,  true)  },
            { StatusCode.Offline, Make(StatusCode.Offline, "오프라인 작업 중", "pencil", "#ffd37a", true,  true)  },
            { StatusCode.Meet,    Make(StatusCode.Meet,    "회의 중",          "talk",   "#b98ce0", true,  true)  },
            { StatusCode.Rest,    Make(StatusCode.Rest,    "쉬는 중",          "mug",    "#78aee6", false, false) },
            { StatusCode.Away,    Make(StatusCode.Away,    "자리 비움",        "chair",  null,      false, false) },
        };

        static StatusStyle Make(string code, string label, string icon, string hex, bool together, bool manual)
        {
            StatusStyle s = new StatusStyle();
            s.Code = code; s.Label = label; s.Icon = icon; s.CountsTogether = together; s.Manual = manual;
            s.HasLight = hex != null;
            s.Light = hex != null ? Hex(hex) : new Color(0.17f, 0.21f, 0.34f, 1f);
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

    /// <summary>엘프 색 6가지 (서버의 color 번호 0~5). UI 팀이 색을 정하면 여기만 바꾼다.</summary>
    public static class TeamColors
    {
        public static readonly string[] Hex = { "#c8503f", "#8a5fb0", "#3d8fa3", "#4f9a5c", "#d98a2b", "#d0608f" };

        public static Color Get(int index)
        {
            int i = ((index % Hex.Length) + Hex.Length) % Hex.Length;
            return StatusStyle.Hex(Hex[i]);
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
        public Color HatColor = Color.white;
        public string Status = StatusCode.Away;
        public DateTime StatusSince = DateTime.Now;
        public DateTime? StatusUntil;      // 직접 고른 상태(독서 30분 등)가 끝나는 시각, 없으면 null
        public bool FocusMode;             // 과제 모드 켜짐 (무엇을 막는지는 공유하지 않음)
        public bool Online = true;         // 2분 넘게 신호가 없으면 false
        public bool IsMe;
    }

    /// <summary>쪽지·엽서 (tblMAIL). 내용은 받는 사람에게만 온다.</summary>
    [Serializable]
    public class Mail
    {
        public int Id;
        public int FromId, ToId;
        public string Kind = "note";       // note 쪽지 · card 엽서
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
