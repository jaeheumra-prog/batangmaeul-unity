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
#if ELF_MEETING_LAB
        internal int TeamId { get; private set; }
#endif
        string path;
        readonly SemaphoreSlim requests = new SemaphoreSlim(1);
        readonly Dictionary<int, int> unread = new Dictionary<int, int>();
        readonly JsonSerializer reader = new JsonSerializer {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new SnakeCaseNamingStrategy() },
            DateTimeZoneHandling = DateTimeZoneHandling.Local
        };
        bool ready, polling;
        float nextPoll, nextHeartbeat;
        public string Error { get; private set; }
        public int MyId { get; private set; }
        public string TeamName { get; private set; }
        public string TeamCode { get; private set; }
        public int TeamSize { get; private set; }
        public string MeetingUrl { get; private set; }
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
        DateTime ServerUtc(DateTime local) => local.ToUniversalTime().Add(clockOffset);

        public MemberState GetMember(int id) => Members.FirstOrDefault(m => m.Id == id);
        public int UnreadCount(int id) => unread.TryGetValue(id, out int count) ? count : 0;

        public async Task Connect(VillageApi api, int teamId, string invite)
        {
#if ELF_MEETING_LAB
            TeamId = teamId;
#endif
            Api = api;
            path = "/teams/" + teamId;
            TeamCode = invite ?? "";
            await Api.Json("PUT", path + "/members/me/seen");
            await Refresh();
            nextHeartbeat = Time.realtimeSinceStartup + 60;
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
                    nextHeartbeat = Time.realtimeSinceStartup + 60;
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

        public async Task Refresh()
        {
            DateTime sent = DateTime.UtcNow;
            JToken state = await Api.Json("GET", path + "/state");
            MyId = (int)state["my_id"];
            TeamName = (string)state["team"]["name"];
            TeamSize = (int)state["team"]["size"];
            MeetingUrl = (string)state["team"]["meeting_url"];
            DateTime now = state["server_time"].Value<DateTime>().ToUniversalTime();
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
                bool online = row["last_seen"].Type != JTokenType.Null &&
                    (now.Subtract(clockOffset) - row["last_seen"].Value<DateTime>().ToUniversalTime()).TotalSeconds <= 120;
                var until = row["status_until"].Value<DateTime?>()?.ToLocalTime();
                // 12/13 엘프 꾸미기: 서버가 elf_kind·elf_color를 아직 안 주면 내 것만 이 컴퓨터에 저장해 둔 값으로
                string elfKind = (string)row["elf_kind"];
                int elfColor = (int?)row["elf_color"] ?? -1;
                if (id == MyId && string.IsNullOrEmpty(elfKind) && elfColor < 0) LocalLook(out elfKind, out elfColor);
                bool changed = m.Status != (string)row["status"] || m.Online != online ||
                    m.FocusMode != (bool)row["focus_mode"] || m.StatusUntil != until ||
                    m.ElfKind != (elfKind ?? "") || m.ColorIndex != elfColor;
                m.Id = id;
                m.Name = (string)row["name"];
                m.Slot = (int)row["slot"];
                m.IsMe = id == MyId;
                m.ElfKind = elfKind ?? "";
                m.ColorIndex = elfColor;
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
            bool rosterChanged = !Members.Select(m=>m.Id).SequenceEqual(members.Select(m=>m.Id)) ||
                !JToken.DeepEquals(previous?["team"], state["team"]);
            Members = members;
            MyMailbox = ReadRows<Mail>("my_mail", state, changes, mail => MailArrived?.Invoke(mail), true);
            Notices = ReadRows<Notice>("notices", state, changes, n => NoticeChanged?.Invoke(n));
            Schedules = ReadRows<Schedule>("schedules", state, changes, s => ScheduleChanged?.Invoke(s));
            Bulbs = ReadRows<Bulb>("bulbs", state, changes, b => BulbLit?.Invoke(b), true);
            Parcels = ReadRows<Parcel>("parcels", state, changes, p => ParcelChanged?.Invoke(p));
            var progress = (JObject)state["together"].DeepClone();
            if (progress["started_at"].Type == JTokenType.Null) progress.Remove("started_at");
            Together = progress.ToObject<TogetherProgress>(reader);
            previous = state;
            if (rosterChanged) TeamChanged?.Invoke();
            foreach (var change in changes) change();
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
        const string LookKindKey = "maeul.look.kind", LookColorKey = "maeul.look.color";

        static void LocalLook(out string kind, out int color)
        {
            kind = PlayerPrefs.GetString(LookKindKey, "");
            color = PlayerPrefs.GetInt(LookColorKey, -1);
        }

        public async void SetMyLook(string elfKind, int colorIndex)
        {
            PlayerPrefs.SetString(LookKindKey, elfKind ?? "");
            PlayerPrefs.SetInt(LookColorKey, colorIndex);
            PlayerPrefs.Save();
            MemberState me = GetMember(MyId);
            if (me != null)
            {
                me.ElfKind = elfKind ?? "";
                me.ColorIndex = colorIndex;
                me.HatColor = TeamColors.Get(TeamColors.IndexOf(me));
                MemberChanged?.Invoke(me);
            }
            if (Api == null) return;
            await requests.WaitAsync();
            try
            {
                await Api.Json("PUT", path + "/members/me/look", new { elf_kind = elfKind, elf_color = colorIndex });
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
