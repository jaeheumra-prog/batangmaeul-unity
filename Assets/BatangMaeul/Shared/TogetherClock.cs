// ─────────────────────────────────────────────────────────────
// TogetherClock.cs  —  함께한 시간: 둘 이상이 같이 30분 → 전구 하나 (1순위 5번)
//
//  규칙 (UX 설계 「함께한 시간」)
//   · 불이 켜진 사람(작업 중·독서 중·오프라인 작업 중·회의 중)이 둘 이상인 시간만 센다. 쉬는 중·자리 비움·꺼짐은 안 셈
//   · 쌓인 시간이 30분이 될 때마다 전구 하나. 이어서 30분일 필요는 없고 누적이다 (화요일 20분 + 목요일 10분 = 전구 1개)
//   · 그 30분 중 절반 넘게 둘 이상이 회의 중이었으면 보라 전구, 30분 내내 정원 모두가 불을 켜고 있었으면 별 전구
//   · 전구 4개마다 트리가 한 단계 자란다 (마을 띠가 Bulbs 개수로 그림)
//   · 순위도 벌도 없다: 누가 얼마나 했는지는 세지 않고, 더해지기만 한다
//
//  누가 세나
//   · 온라인인 팀원 중 Id가 가장 작은 사람의 앱(리더) 하나만 센다 → 다섯 대가 동시에 켜져 있어도 전구가 한 번만 켜짐
//   · 쌓인 시간은 ITeamLink.Together로 팀에 저장(약 10초마다) → 리더가 꺼지면 다음 사람이 이어서 센다
//
//  시험: speed를 60으로 두면 1분이 1초처럼 흘러서 30초마다 전구가 켜진다 (엘프 메뉴 [시험] → 함께한 시간 빠르게)
// ─────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace BatangMaeul.Shared
{
    public class TogetherClock : MonoBehaviour
    {
        public const double BulbSeconds = 30 * 60;

        [Tooltip("시험용 배속. 1 = 실제 시간, 60 = 1분이 1초 (30초마다 전구)")]
        public float speed = 1f;

        [Tooltip("쌓인 시간을 팀에 저장하는 간격(초, 실제 시간)")]
        public float saveEvery = 10f;

        public static TogetherClock Instance { get; private set; }

        /// <summary>지금 불 켜진(같이 세는) 사람 수</summary>
        public int CountingNow { get; private set; }

        /// <summary>내 앱이 세는 중인지 (온라인 중 Id가 가장 작은 사람)</summary>
        public bool IsLeader { get; private set; }

        /// <summary>지금 둘 이상이 같이 있어서 시간이 쌓이는 중</summary>
        public bool Counting { get { return CountingNow >= 2; } }

        /// <summary>다음 전구까지 남은 실제 시간(초). 시험 배속이면 그만큼 짧다</summary>
        public double SecondsToNext
        {
            get
            {
                double done = local != null ? local.Seconds : (MaeulLinks.Team != null && MaeulLinks.Team.Together != null ? MaeulLinks.Team.Together.Seconds : 0);
                return Math.Max(0, BulbSeconds - done) / Math.Max(0.01f, speed);
            }
        }

        TogetherProgress local;     // 리더일 때만 들고 있는 진행도
        float tick, sinceSave;
        bool dirty;

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            Save();
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() { Save(); }

        void Update()
        {
            ITeamLink team = MaeulLinks.Team;
            if (team == null) return;
            tick += Time.unscaledDeltaTime;
            if (tick < 1f) return;
            float dt = Mathf.Min(tick, 5f);       // 멈췄다 돌아와도(절전 등) 한 번에 몰아서 세지 않게
            tick = 0f;

            int counting = 0, meeting = 0, leader = int.MaxValue;
            var members = team.Members;
            for (int i = 0; i < members.Count; i++)
            {
                MemberState m = members[i];
                if (m == null || !m.Online) continue;
                if (m.Id < leader) leader = m.Id;
                if (!StatusStyle.Get(m.Status).CountsTogether) continue;
                counting++;
                if (m.Status == StatusCode.Meet) meeting++;
            }
            CountingNow = counting;

            bool wasLeader = IsLeader;
            IsLeader = leader == team.MyId || team is MockTeamLink;   // 가짜 팀은 내 앱 하나에서 다 돌아가니 항상 내가 셈
            if (!IsLeader)
            {
                if (wasLeader) Save();
                local = null;
                return;
            }
            if (local == null) local = team.Together != null ? team.Together.Clone() : new TogetherProgress();

            if (counting >= 2)
            {
                double add = dt * speed;
                if (local.Seconds <= 0) local.StartedAt = DateTime.Now;
                local.Seconds += add;
                if (meeting >= 2) local.MeetingSeconds += add;
                if (counting >= Mathf.Max(2, team.TeamSize)) local.AllSeconds += add;
                if (counting > local.MaxMembers) local.MaxMembers = counting;
                dirty = true;

                if (local.Seconds >= BulbSeconds) LightOne(team);
            }

            sinceSave += dt;
            if (dirty && sinceSave >= saveEvery) Save();
        }

        void LightOne(ITeamLink team)
        {
            string kind = local.AllSeconds >= BulbSeconds - 0.5 ? "star"
                        : local.MeetingSeconds >= BulbSeconds / 2 ? "meeting"
                        : "normal";
            DateTime start = local.StartedAt == default(DateTime) ? DateTime.Now : local.StartedAt;
            team.LightBulb(kind, Mathf.Max(2, local.MaxMembers), start);

            TogetherProgress next = new TogetherProgress();
            next.Seconds = Math.Max(0, local.Seconds - BulbSeconds);   // 넘친 만큼은 다음 전구로
            next.StartedAt = DateTime.Now;
            local = next;
            dirty = true;
            Save();
        }

        void Save()
        {
            sinceSave = 0f;
            if (!dirty || local == null || MaeulLinks.Team == null) return;
            MaeulLinks.Team.SaveTogether(local.Clone());
            dirty = false;
        }
    }
}
