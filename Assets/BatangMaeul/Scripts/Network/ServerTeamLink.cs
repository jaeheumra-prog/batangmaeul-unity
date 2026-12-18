using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BatangMaeul.Shared;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEngine;

namespace BatangMaeul
{
    public sealed class ServerTeamLink : MonoBehaviour, ITeamLink
    {
        public VillageApi Api { get; private set; }
        internal int TeamId { get; private set; }
        string path;
        readonly SemaphoreSlim requests = new SemaphoreSlim(1);
        readonly Dictionary<int, int> unread = new Dictionary<int, int>();
        readonly JsonSerializer reader = new JsonSerializer {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new SnakeCaseNamingStrategy() },
            DateTimeZoneHandling = DateTimeZoneHandling.Local
        };
        bool ready, polling;
        float nextPoll, nextHeartbeat;
        const float HeartbeatSeconds = 20f, OfflineAfterSeconds = 60f;   // 12/15 (예전 60초 / 120초)
        public string Error { get; private set; }
        public int MyId { get; private set; }
        public string TeamName { get; private set; }
        public string TeamCode { get; private set; }
        public int TeamSize { get; private set; }
        string serverMeetingUrl;
        bool supportsMeetingUrlUpdate;
        /// <summary>팀 회의방 링크. 서버 값이 없으면 이 컴퓨터에 저장해 둔 링크 (12/15)</summary>
        public string MeetingUrl { get { return supportsMeetingUrlUpdate || !string.IsNullOrWhiteSpace(serverMeetingUrl) ? serverMeetingUrl : PlayerPrefs.GetString(MeetingUrlKey, ""); } }
        string MeetingUrlKey => "maeul.meeting.url" + path;
        public IReadOnlyList<MemberState> Members { get; private set; } = Array.Empty<MemberState>();
        public IReadOnlyList<Mail> MyMailbox { get; private set; } = Array.Empty<Mail>();
        public IReadOnlyList<Notice> Notices { get; private set; } = Array.Empty<Notice>();
        public IReadOnlyList<Schedule> Schedules { get; private set; } = Array.Empty<Schedule>();
        public IReadOnlyList<Bulb> Bulbs { get; private set; } = Array.Empty<Bulb>();
        public IReadOnlyList<Parcel> Parcels { get; private set; } = Array.Empty<Parcel>();
        public TogetherProgress Together { get; private set; } = new TogetherProgress();
        public event Action TeamChanged;
        public event Action<MemberState> MemberChanged;
        public event Action<Mail> MailArrived;
        public event Action<int> MailboxChanged;
        public event Action<Notice> NoticeChanged;
        public event Action<Schedule> ScheduleChanged;
        public event Action<Bulb> BulbLit;
        public event Action<Parcel> ParcelChanged;
        JToken previous;
        TimeSpan clockOffset;
        DateTime skySampleUtc;
        double skySampleTime;
        internal DateTime SkyUtcNow => skySampleUtc == default ? DateTime.UtcNow :
            skySampleUtc.AddSeconds(Time.realtimeSinceStartupAsDouble - skySampleTime);
        DateTime ServerUtc(DateTime local) => local.ToUniversalTime().Add(clockOffset);

        public MemberState GetMember(int id) => Members.FirstOrDefault(m => m.Id == id);
        public int UnreadCount(int id) => unread.TryGetValue(id, out int count) ? count : 0;

        public async Task Connect(VillageApi api, int teamId, string invite)
        {
            TeamId = teamId;
            Api = api;
            path = "/teams/" + teamId;
            TeamCode = invite ?? "";
            await Api.Json("PUT", path + "/members/me/seen");
            await Refresh();
            nextHeartbeat = Time.realtimeSinceStartup + HeartbeatSeconds;
            ready = true;
        }

        async void Update()
        {
            if (!ready || polling || Time.realtimeSinceStartup < nextPoll) return;
            polling = true;
            await requests.WaitAsync();
            try
            {
                if (Time.realtimeSinceStartup >= nextHeartbeat)
                {
                    await Api.Json("PUT", path + "/members/me/seen");
                    nextHeartbeat = Time.realtimeSinceStartup + HeartbeatSeconds;
                }
                await Refresh();
                Error = null;
            }
            catch (Exception ex) { Error = ex.Message; }
            finally
            {
                nextPoll = Time.realtimeSinceStartup + 3;
                requests.Release();
                polling = false;
            }
        }

        /// <summary>12/15 앱을 끌 때 "꺼짐"을 바로 알림 (서버에 DELETE /members/me/seen 이 있으면 바로, 없으면 60초 뒤에 꺼짐)</summary>
        void OnApplicationQuit()
        {
            if (!ready || Api == null) return;
            ready = false;
            try { _ = Api.Json("DELETE", path + "/members/me/seen"); } catch (Exception) { }
        }

        public async Task Refresh()
        {
            DateTime sent = DateTime.UtcNow;
            JToken state = await Api.Json("GET", path + "/state");
            MyId = (int)state["my_id"];
            TeamName = (string)state["team"]["name"];
            TeamSize = (int)state["team"]["size"];
            serverMeetingUrl = (string)state["team"]["meeting_url"] ?? "";
            supportsMeetingUrlUpdate = (bool?)state["team"]["supports_meeting_url_update"] == true;
            DateTime now = state["server_time"].Value<DateTime>().ToUniversalTime();
            skySampleUtc = now;
            skySampleTime = Time.realtimeSinceStartupAsDouble;
            if (previous == null)
            {
                // Preserve a stable offset so comparing deadlines never resends an unchanged status.
                var elapsed = DateTime.UtcNow - sent;
                clockOffset = now - sent.AddTicks(elapsed.Ticks / 2);
            }
            foreach (var stamp in ((JObject)state).DescendantsAndSelf().OfType<JValue>().Where(v => v.Type == JTokenType.Date))
                stamp.Value = stamp.Value<DateTime>().ToUniversalTime().Subtract(clockOffset).ToLocalTime();
            var members = new List<MemberState>();
            var changes = new List<Action>();
            foreach (var row in state["members"])
            {
                int id = (int)row["id"];
                MemberState m = GetMember(id) ?? new MemberState();
                // 12/15 앱을 끄면 빨리 "꺼짐"으로: 20초마다 살아 있다고 알리고, 60초 넘게 소식이 없으면 꺼짐
                bool online = row["last_seen"].Type != JTokenType.Null &&
                    (now.Subtract(clockOffset) - row["last_seen"].Value<DateTime>().ToUniversalTime()).TotalSeconds <= OfflineAfterSeconds;
                var until = row["status_until"].Value<DateTime?>()?.ToLocalTime();
                // 12/13 엘프 꾸미기: 서버가 elf_kind·elf_color를 아직 안 주면 내 것만 이 컴퓨터에 저장해 둔 값으로
                string elfKind = (string)row["elf_kind"];
                int elfColor = (int?)row["elf_color"] ?? -1;
                string houseKind = (string)row["house_kind"];
                if (id == MyId && string.IsNullOrEmpty(elfKind) && elfColor < 0) LocalLook(out elfKind, out elfColor);
                if (id == MyId && string.IsNullOrEmpty(houseKind)) houseKind = PlayerPrefs.GetString(LookHouseKey, "");
                bool changed = m.Status != (string)row["status"] || m.Online != online ||
                    m.FocusMode != (bool)row["focus_mode"] || m.StatusUntil != until ||
                    m.ElfKind != (elfKind ?? "") || m.ColorIndex != elfColor || m.HouseKind != (houseKind ?? "");
                changed |= m.WorkTitle != (string)row["work_title"] || m.WorkHelp != (string)row["work_help"] || m.WorkRoom != ((bool?)row["work_room"] ?? false);
                m.WorkTitle = (string)row["work_title"];
                m.WorkHelp = (string)row["work_help"];
                m.WorkRoom = (bool?)row["work_room"] ?? false;
                m.WorkSince = (DateTime?)row["work_since"];
                m.Id = id;
                m.Name = (string)row["name"] ?? "";   // 12/16 전체 이름 그대로 (자리가 모자랄 때만 그리는 곳에서 "…")
                m.Slot = (int)row["slot"];
                m.IsMe = id == MyId;
                m.ElfKind = elfKind ?? "";
                m.ColorIndex = elfColor;
                m.HouseKind = houseKind ?? "";
                m.HatColor = TeamColors.Get(TeamColors.IndexOf(m));
                m.Status = (string)row["status"];
                m.StatusSince = row["status_since"].Value<DateTime>().ToLocalTime();
                m.StatusUntil = until;
                m.Online = online;
                m.FocusMode = (bool)row["focus_mode"];
                members.Add(m);
                if (changed) changes.Add(() => MemberChanged?.Invoke(m));
                int count = (int)row["unread"];
                if (UnreadCount(id) != count) changes.Add(() => MailboxChanged?.Invoke(id));
                unread[id] = count;
            }
            // 12/15 회의실(회의 패널) 참가자: 서버가 주면 마을 모닥불에 그 사람들만 그 수만큼 앉힘
            HashSet<int> room = MeetingRoom(state);
            MyMeeting.ServerRoomInfo = room != null;
            foreach (MemberState m in members)
            {
                bool inRoom = room != null && room.Contains(m.Id);
                if (m.InMeetingRoom == inRoom) continue;
                m.InMeetingRoom = inRoom;
                MemberState changedMember = m;
                changes.Add(() => MemberChanged?.Invoke(changedMember));
            }
            bool rosterChanged = !Members.Select(m=>m.Id).SequenceEqual(members.Select(m=>m.Id)) ||
                !JToken.DeepEquals(previous?["team"], state["team"]);
            Members = members;
            MyMailbox = ReadRows<Mail>("my_mail", state, changes, mail => MailArrived?.Invoke(mail), true);
            // 12/15 내 화면에서 지운 공지·일정(서버에 지우기가 없을 때)은 빼고 보여 줌
            Notices = ReadRows<Notice>("notices", state, changes, n => { if (!IsHidden("n", n.Id)) NoticeChanged?.Invoke(n); })
                .Where(n => !IsHidden("n", n.Id)).ToList();
            Schedules = ReadRows<Schedule>("schedules", state, changes, s => { if (!IsHidden("s", s.Id)) ScheduleChanged?.Invoke(s); })
                .Where(s => !IsHidden("s", s.Id)).ToList();
            Bulbs = ReadRows<Bulb>("bulbs", state, changes, b => BulbLit?.Invoke(b), true);
            Parcels = ReadRows<Parcel>("parcels", state, changes, p => ParcelChanged?.Invoke(p));
            var progress = (JObject)state["together"].DeepClone();
            if (progress["started_at"].Type == JTokenType.Null) progress.Remove("started_at");
            Together = progress.ToObject<TogetherProgress>(reader);
            previous = state;
            if (rosterChanged) TeamChanged?.Invoke();
            foreach (var change in changes) change();
        }

        /// <summary>12/15 회의실 참가자 (members[].id 번호). 서버가 아직 안 주면 null.
        /// 받는 모양: state.meeting.participants / state.meeting_participants / state.team.meeting_participants,
        /// 값은 [3, 5] 또는 [{"member_id": 3}, …]</summary>
        static HashSet<int> MeetingRoom(JToken state)
        {
            JToken list = state["meeting"]?.Type == JTokenType.Object ? state["meeting"]["participants"] : null;
            if (list == null || list.Type != JTokenType.Array) list = state["meeting_participants"];
            if ((list == null || list.Type != JTokenType.Array) && state["team"]?.Type == JTokenType.Object) list = state["team"]["meeting_participants"];
            if (list == null || list.Type != JTokenType.Array) return null;
            var ids = new HashSet<int>();
            foreach (JToken item in list)
            {
                if (item.Type == JTokenType.Integer) ids.Add((int)item);
                else if (item.Type == JTokenType.Object)
                {
                    int? id = (int?)item["member_id"] ?? (int?)item["id"];
                    if (id.HasValue) ids.Add(id.Value);
                }
            }
            return ids;
        }

        List<T> ReadRows<T>(string key, JToken state, List<Action> changes, Action<T> notify, bool onlyNew = false)
        {
            var rows = new List<T>();
            var old = previous?[key].ToDictionary(r => (int)r["id"]);
            foreach (var row in state[key])
            {
                T value = row.ToObject<T>(reader);
                rows.Add(value);
                if (old != null && (!old.TryGetValue((int)row["id"], out var prior) ||
                    (!onlyNew && !JToken.DeepEquals(row, prior)))) changes.Add(() => notify(value));
            }
            return rows;
        }

        async void Write(Func<Task> write)
        {
            await requests.WaitAsync();
            try { await write(); await Refresh(); }
            catch (Exception ex) { Error = ex.Message; ElfSpeech.Say(Error, 5f); }
            finally { requests.Release(); }
        }
        void Send(string verb, string endpoint, object body = null) =>
            Write(() => Api.Json(verb, path + endpoint, body));

        public void SetMyStatus(string status, DateTime? until) =>
            Send("PUT", "/members/me/status", new { status_code = status, status_until = until.HasValue ? (DateTime?)ServerUtc(until.Value) : null });
        public void SetMyFocusMode(bool on) => Send("PUT", "/members/me/focus", new { on });

        // ── 12/13 엘프 꾸미기 ──
        //  PUT /members/me/look {elf_kind, elf_color} → /state의 members[]에 elf_kind·elf_color가 실려 오면 팀원 화면에도 바뀐다.
        //  서버에 아직 이 주소가 없으면: 이 컴퓨터에 저장해 두고 내 화면에서만 바꾼다 (서버가 생기면 다음 저장 때 올라감)
        const string LookKindKey = "maeul.look.kind", LookColorKey = "maeul.look.color", LookHouseKey = "maeul.look.house";

        static void LocalLook(out string kind, out int color)
        {
            kind = PlayerPrefs.GetString(LookKindKey, "");
            color = PlayerPrefs.GetInt(LookColorKey, -1);
        }

        public async void SetMyLook(string elfKind, int colorIndex, string houseKind)
        {
            PlayerPrefs.SetString(LookKindKey, elfKind ?? "");
            PlayerPrefs.SetInt(LookColorKey, colorIndex);
            PlayerPrefs.SetString(LookHouseKey, houseKind ?? "");
            PlayerPrefs.Save();
            MemberState me = GetMember(MyId);
            if (me != null)
            {
                me.ElfKind = elfKind ?? "";
                me.ColorIndex = colorIndex;
                me.HouseKind = houseKind ?? "";
                me.HatColor = TeamColors.Get(TeamColors.IndexOf(me));
                MemberChanged?.Invoke(me);
            }
            if (Api == null) return;
            await requests.WaitAsync();
            try
            {
                await Api.Json("PUT", path + "/members/me/look", new { elf_kind = elfKind, elf_color = colorIndex, house_kind = houseKind });
                await Refresh();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[마을] 엘프 꾸미기를 서버에 저장하지 못했어요 (내 화면에서만 바뀜): " + ex.Message);
                ElfSpeech.Say("팀원 화면에는 서버가 준비되면 바뀌어요", 4f);
            }
            finally { requests.Release(); }
        }
        public bool SendMail(int toId, string kind, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > TeamLimits.MaxTextLength || GetMember(toId) == null) return false;
            Send("POST", "/mail", new { client_request_id = Guid.NewGuid(), to_member_id = toId, mail_kind = kind, body_text = text });
            return true;
        }
        public void MarkMailRead(int id) => Send("PUT", "/mail/" + id + "/read");
        public void PostNotice(string text) => Send("POST", "/notices", new { client_request_id = Guid.NewGuid(), body_text = text });
        public void CheckNotice(int id) => Send("PUT", "/notices/" + id + "/check");
        public void AddSchedule(string kind, string title, DateTime startAt, int durationMin) =>
            Send("POST", "/schedules", new { request_id = Guid.NewGuid(), kind, title, start_at = ServerUtc(startAt), duration_min = durationMin });
        // ── 12/15 공지·일정 고치기/지우기 (올린 사람만), 회의방 링크 ──
        //  PATCH /notices/{id} {body_text} · DELETE /notices/{id} · PATCH /schedules/{id} {title, start_at, duration_min} · DELETE /schedules/{id}
        //  PUT /meeting_url {meeting_url}.  서버에 아직 주소가 없으면 엘프가 알려 주고, 회의방 링크는 이 컴퓨터에만 저장
        public void EditNotice(int id, string text)
        {
            Notice n = Notices.FirstOrDefault(x => x.Id == id);
            if (n == null || n.AuthorId != MyId) return;
            Try("PATCH", "/notices/" + id, new { body_text = text }, "공지를 고치지 못했어요");
        }
        public void DeleteNotice(int id)
        {
            Notice n = Notices.FirstOrDefault(x => x.Id == id);
            if (n == null || n.AuthorId != MyId) return;
            Try("DELETE", "/notices/" + id, null, "공지를 지우지 못했어요", () => HideLocally("n", id, "공지를"));
        }
        public void EditSchedule(int id, string title, DateTime startAt, int durationMin)
        {
            Schedule s = Schedules.FirstOrDefault(x => x.Id == id);
            if (s == null || s.AuthorId != MyId) return;
            Try("PATCH", "/schedules/" + id, new { title, start_at = ServerUtc(startAt), duration_min = durationMin }, "일정을 고치지 못했어요");
        }
        public void DeleteSchedule(int id)
        {
            Schedule s = Schedules.FirstOrDefault(x => x.Id == id);
            if (s == null || s.AuthorId != MyId) return;
            Try("DELETE", "/schedules/" + id, null, "일정을 지우지 못했어요", () => HideLocally("s", id, s.IsMeeting ? "회의를" : "마감을"));
        }
        public async void SetMeetingUrl(string url)
        {
            await requests.WaitAsync();
            try { await Api.Json("PUT", path + "/meeting_url", new { meeting_url = url ?? "" }); await Refresh(); }
            catch (IOException ex) when (!supportsMeetingUrlUpdate && (ex.Message.Contains("(404)") || ex.Message.Contains("(405)")))
            {
                PlayerPrefs.SetString(MeetingUrlKey, url ?? "");
                PlayerPrefs.Save();
                Debug.LogWarning("[마을] 회의방 링크를 서버에 저장하지 못했어요 (내 컴퓨터에만 저장): " + ex.Message);
                ElfSpeech.Say("링크는 내 컴퓨터에만 저장했어요. 팀원에게는 서버가 준비되면 보여요", 5f);
            }
            catch (Exception ex) { Error = ex.Message; ElfSpeech.Say("회의방 링크를 저장하지 못했어요.", 5f); }
            finally { requests.Release(); }
        }

        /// <summary>실패하면 엘프가 짧게 알려 주는 Send (서버에 아직 없는 주소일 수 있는 12/15 기능용).
        /// fallback이 있으면 실패했을 때 그걸 한다 (지우기 → 내 화면에서만 숨김)</summary>
        async void Try(string verb, string endpoint, object body, string failed, Action fallback = null)
        {
            await requests.WaitAsync();
            try
            {
                try { await Api.Json(verb, path + endpoint, body); }
                catch (JsonReaderException) { }   // 지우기 성공(204)처럼 응답 내용이 비어 있으면 성공으로 봄
                Error = null;
                await Refresh();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[마을] " + failed + ": " + verb + " " + path + endpoint + " → " + ex.Message);
                bool missing = ex.Message.Contains("(404)") || ex.Message.Contains("(405)");
                if (missing && fallback != null) fallback();
                else ElfSpeech.Say(failed + (missing ? " · 서버에 아직 이 기능이 없어요" : " (서버 확인 필요)"), 5f);
            }
            finally { requests.Release(); }
        }

        // ── 12/15 서버에 지우기 주소가 아직 없을 때: 내 화면에서만 숨김 (이 컴퓨터에 저장, 팀원 화면에는 남아 있음) ──
        HashSet<string> hiddenRows;
        string HiddenKey { get { return "maeul.hidden" + path; } }

        HashSet<string> Hidden
        {
            get
            {
                if (hiddenRows == null)
                    hiddenRows = new HashSet<string>(PlayerPrefs.GetString(HiddenKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                return hiddenRows;
            }
        }

        bool IsHidden(string kind, int id) { return Hidden.Contains(kind + id); }

        void HideLocally(string kind, int id, string what)
        {
            Hidden.Add(kind + id);
            PlayerPrefs.SetString(HiddenKey, string.Join(",", Hidden));
            PlayerPrefs.Save();
            Notices = Notices.Where(n => !IsHidden("n", n.Id)).ToList();
            Schedules = Schedules.Where(s => !IsHidden("s", s.Id)).ToList();
            ElfSpeech.Say(what + " 내 화면에서 지웠어요. 팀원 화면에서도 지워지려면 서버 업데이트가 필요해요", 6f);
        }

        public void SaveTogether(TogetherProgress p) => Send("PUT", "/together", new {
            seconds = p.Seconds, meeting_seconds = p.MeetingSeconds, all_seconds = p.AllSeconds,
            max_members = p.MaxMembers, started_at = ServerUtc(p.StartedAt)
        });
        public void LightBulb(string kind, int memberCount, DateTime slotStart) =>
            Send("POST", "/bulbs", new { kind, member_count = memberCount, slot_start = ServerUtc(slotStart) });

        public string TrySendParcel(int toId, string filePath)
        {
            if (!File.Exists(filePath)) return "파일을 찾을 수 없어요";
            if (new FileInfo(filePath).Length > TeamLimits.MaxFileBytes) return "50MB까지만 보낼 수 있어요";
            Write(() => Api.Upload(path + "/parcels?to_member_id=" + toId, filePath, Guid.NewGuid().ToString()));
            return null;
        }

        public async void OpenParcel(int id, string folder, Action<string> onSaved)
        {
            string temp = null, saved = null;
            try
            {
                var parcel = Parcels.First(p => p.Id == id && p.ToId == MyId);
                string name = Path.GetFileName(parcel.FileName);
                Directory.CreateDirectory(folder);
                temp = Path.Combine(folder, Guid.NewGuid() + ".part");
                await Api.Download(path + "/parcels/" + id + "/download", temp);
                if (new FileInfo(temp).Length != parcel.FileSize) throw new IOException("파일 크기가 일치하지 않습니다.");
                string target = Path.Combine(folder, name);
                for (int i = 2; File.Exists(target); i++)
                    target = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " (" + i + ")" + Path.GetExtension(name));
                File.Move(temp, target);
                saved = target;
            }
            catch (Exception ex) { Error = ex.Message; }
            finally { if (temp != null && File.Exists(temp)) File.Delete(temp); }
            onSaved?.Invoke(saved);
        }
    }
}
