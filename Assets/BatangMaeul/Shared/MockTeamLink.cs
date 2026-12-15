// ─────────────────────────────────────────────────────────────
// MockTeamLink.cs  —  가짜 팀원 (서버 없이 마을을 만들고 시험하기 위한 것)
//
//  · 팀원들이 진짜 있는 것처럼 상태를 바꾸고, 쪽지를 읽고, 공지를 확인하고, 상자를 연다
//  · 왼쪽 위 '가짜 팀원 패널'의 버튼으로 팀원 쪽 행동을 흉내 낸다
//  · 정원(2~6명)과 들어온 사람 수를 패널에서 바꿔 볼 수 있다 → 빈 집, 집 다시 배치 시험
//  · 진짜 통신(서버 또는 4대 직접 연결)이 생기면 이 파일 대신 그걸 MaeulLinks.Team 에 넣는다
//    → 마을 코드는 ITeamLink 만 쓰기 때문에 한 줄도 안 바꿔도 된다
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BatangMaeul.Shared
{
    public class MockTeamLink : MonoBehaviour, ITeamLink
    {
        [Header("가짜 팀")]
        public string teamName = "선물";
        public string teamCode = "SEON-4821";
        public string meetingUrl = "https://discord.com/app";
        [Range(TeamLimits.MinTeamSize, TeamLimits.MaxTeamSize), Tooltip("정원 (마을 집 수)")]
        public int teamSize = 5;
        [Range(1, TeamLimits.MaxTeamSize), Tooltip("처음에 들어와 있는 사람 수 (정원보다 적으면 빈 집이 생김)")]
        public int startMembers = 5;
        [Tooltip("처음 들어온 사람 중 '나'의 순서 (0부터)")]
        public int myIndex = 0;

        [Header("반응 속도 (초)")]
        public float readDelay = 3f;
        public float openDelay = 2.6f;

        [Header("패널")]
        public bool showPanel = true;

        static readonly string[] Names = { "윤호", "준원", "채영", "재흠", "지연", "하늘" };
        static readonly string[] Cycle = { StatusCode.Work, StatusCode.Rest, StatusCode.Away, StatusCode.Read, StatusCode.Offline, StatusCode.Meet };

        readonly List<MemberState> members = new List<MemberState>();
        readonly List<Mail> mails = new List<Mail>();
        readonly List<Mail> myMailbox = new List<Mail>();
        readonly List<Notice> notices = new List<Notice>();
        readonly List<Schedule> schedules = new List<Schedule>();
        readonly List<Bulb> bulbs = new List<Bulb>();
        readonly List<Parcel> parcels = new List<Parcel>();
        readonly Dictionary<int, string> parcelSource = new Dictionary<int, string>();
        readonly HashSet<int> meetingsStarted = new HashSet<int>();
        readonly HashSet<int> meetingsEnded = new HashSet<int>();
        readonly Dictionary<int, string> beforeMeeting = new Dictionary<int, string>();
        TogetherProgress together = new TogetherProgress();
        int nextId = 1, myId;
        float tick;
        bool ready, collapsed;
        Rect panel = new Rect(16, 16, 330, 10);
        string lastAction = "";

        // ───────────── ITeamLink ─────────────
        public int MyId { get { return myId; } }
        public string TeamName { get { return teamName; } }
        public string TeamCode { get { return teamCode; } }
        public int TeamSize { get { return teamSize; } }
        public string MeetingUrl { get { return meetingUrl; } }
        public IReadOnlyList<MemberState> Members { get { return members; } }
        public IReadOnlyList<Mail> MyMailbox { get { return myMailbox; } }
        public IReadOnlyList<Notice> Notices { get { return notices; } }
        public IReadOnlyList<Schedule> Schedules { get { return schedules; } }
        public IReadOnlyList<Bulb> Bulbs { get { return bulbs; } }
        public IReadOnlyList<Parcel> Parcels { get { return parcels; } }
        public TogetherProgress Together { get { return together; } }

        public void SaveTogether(TogetherProgress progress)
        {
            if (progress != null) together = progress.Clone();
        }

        public void LightBulb(string kind, int memberCount, DateTime slotStart)
        {
            if (bulbs.Count >= 16) { Note("전구 16칸이 다 찼어요 (함께한 시간)"); return; }
            Bulb b = new Bulb();
            b.Id = nextId++; b.Kind = kind; b.MemberCount = memberCount; b.SlotStart = slotStart;
            bulbs.Add(b);
            Note("함께한 시간 30분 → " + (kind == "star" ? "별 " : kind == "meeting" ? "보라 " : "") + "전구 켜짐");
            if (BulbLit != null) BulbLit(b);
        }

        public event Action TeamChanged;
        public event Action<MemberState> MemberChanged;
        public event Action<Mail> MailArrived;
        public event Action<int> MailboxChanged;
        public event Action<Notice> NoticeChanged;
        public event Action<Schedule> ScheduleChanged;
        public event Action<Bulb> BulbLit;
        public event Action<Parcel> ParcelChanged;

        public MemberState GetMember(int id)
        {
            for (int i = 0; i < members.Count; i++) if (members[i].Id == id) return members[i];
            return null;
        }

        public int UnreadCount(int memberId)
        {
            int n = 0;
            for (int i = 0; i < mails.Count; i++) if (mails[i].ToId == memberId && !mails[i].IsRead) n++;
            return n;
        }

        public void SetMyStatus(string status, DateTime? until) { SetStatus(GetMember(myId), status, until); }

        public void SetMyFocusMode(bool on)
        {
            MemberState me = GetMember(myId);
            me.FocusMode = on;
            Raise(me);
        }

        public void SetMyLook(string elfKind, int colorIndex, string houseKind)
        {
            MemberState me = GetMember(myId);
            if (me == null) return;
            if (ElfKinds.IndexOf(elfKind) >= 0) me.ElfKind = elfKind;
            if (HouseKinds.IndexOf(houseKind) >= 0) me.HouseKind = houseKind;
            if (colorIndex >= 0 && colorIndex < TeamColors.Count) me.ColorIndex = colorIndex;
            me.HatColor = TeamColors.Get(TeamColors.IndexOf(me));
            Note("내 엘프: " + elfKind + " · " + TeamColors.Names[TeamColors.IndexOf(me)]);
            Raise(me);
        }

        public bool SendMail(int toId, string kind, string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > TeamLimits.MaxTextLength || GetMember(toId) == null) return false;
            Mail m = NewMail(myId, toId, kind, text);
            if (toId == myId) { if (MailArrived != null) MailArrived(m); }
            else if (StatusCode.AtComputer(GetMember(toId).Status)) Later(readDelay, () => ReadAs(m));
            return true;
        }

        public void MarkMailRead(int mailId)
        {
            Mail m = mails.Find(x => x.Id == mailId);
            if (m == null || m.IsRead) return;
            m.ReadAt = DateTime.Now;
            if (MailboxChanged != null) MailboxChanged(m.ToId);
        }

        public void PostNotice(string text) { PostNoticeAs(myId, text); }

        public void CheckNotice(int noticeId) { CheckNoticeAs(myId, notices.Find(x => x.Id == noticeId)); }

        public void AddSchedule(string kind, string title, DateTime startAt, int durationMin)
        {
            Schedule s = new Schedule();
            s.Id = nextId++; s.AuthorId = myId; s.Kind = kind; s.Title = title; s.StartAt = startAt;
            s.DurationMin = kind == "meeting" ? Math.Max(1, durationMin) : 0;
            schedules.Add(s);
            if (ScheduleChanged != null) ScheduleChanged(s);
        }

        // ── 12/15 공지·일정 고치기/지우기, 회의방 링크 ──
        public void EditNotice(int noticeId, string text)
        {
            Notice n = notices.Find(x => x.Id == noticeId);
            if (n == null || n.AuthorId != myId || string.IsNullOrWhiteSpace(text) || text.Length > TeamLimits.MaxTextLength) return;
            n.Text = text;
            if (NoticeChanged != null) NoticeChanged(n);
        }

        public void DeleteNotice(int noticeId)
        {
            Notice n = notices.Find(x => x.Id == noticeId);
            if (n == null || n.AuthorId != myId) return;
            notices.Remove(n);
            Note("공지 지움: " + n.Text);
        }

        public void EditSchedule(int scheduleId, string title, DateTime startAt, int durationMin)
        {
            Schedule s = schedules.Find(x => x.Id == scheduleId);
            if (s == null || s.AuthorId != myId || string.IsNullOrWhiteSpace(title)) return;
            s.Title = title; s.StartAt = startAt;
            s.DurationMin = s.IsMeeting ? Math.Max(1, durationMin) : 0;
            if (ScheduleChanged != null) ScheduleChanged(s);
        }

        public void DeleteSchedule(int scheduleId)
        {
            Schedule s = schedules.Find(x => x.Id == scheduleId);
            if (s == null || s.AuthorId != myId) return;
            schedules.Remove(s);
            Note("일정 지움: " + s.Title);
        }

        public void SetMeetingUrl(string url)
        {
            meetingUrl = url ?? "";
            Note("회의방 링크: " + meetingUrl);
            if (TeamChanged != null) TeamChanged();
        }

        public string TrySendParcel(int toId, string filePath) { return SendParcelAs(myId, toId, filePath); }

        public void OpenParcel(int parcelId, string saveFolder, Action<string> onSaved)
        {
            Parcel p = parcels.Find(x => x.Id == parcelId);
            if (p == null || p.ToId != myId || p.IsOpened) { if (onSaved != null) onSaved(null); return; }
            Later(0.4f, () =>
            {
                string saved = null;
                try
                {
                    Directory.CreateDirectory(saveFolder);
                    saved = UniquePath(Path.Combine(saveFolder, p.FileName));
                    string src;
                    if (parcelSource.TryGetValue(p.Id, out src) && File.Exists(src)) File.Copy(src, saved);
                    else File.WriteAllText(saved, "가짜 택배 내용");
                }
                catch (Exception e) { Debug.LogWarning("[가짜 팀원] 저장 실패: " + e.Message); saved = null; }
                if (saved != null) { p.OpenedAt = DateTime.Now; if (ParcelChanged != null) ParcelChanged(p); }
                if (onSaved != null) onSaved(saved);
            });
        }

        // ───────────── 준비 ─────────────
        public void Init()
        {
            if (ready) return;
            ready = true;
            DateTime now = DateTime.Now;
            teamSize = Mathf.Clamp(teamSize, TeamLimits.MinTeamSize, TeamLimits.MaxTeamSize);
            int count = Mathf.Clamp(startMembers, 1, teamSize);
            int me = Mathf.Clamp(myIndex, 0, count - 1);
            for (int i = 0; i < count; i++)
            {
                MemberState m = NewMember(i, i, now);
                m.IsMe = i == me;
                members.Add(m);
                if (m.IsMe) myId = m.Id;
            }
            nextId = 100;
            // 체험판과 같은 처음 모습 (사람 수만큼만)
            string[] first = { StatusCode.Work, StatusCode.Read, StatusCode.Work, StatusCode.Rest, StatusCode.Away, StatusCode.Work };
            for (int i = 0; i < members.Count; i++) members[i].Status = first[i];
            if (members.Count > 1) members[1].StatusUntil = now.AddMinutes(30);
            GetMember(myId).Status = StatusCode.Work; GetMember(myId).StatusUntil = null;

            Schedule d = new Schedule();
            d.Id = nextId++; d.AuthorId = members[Mathf.Min(2, members.Count - 1)].Id; d.Kind = "deadline"; d.Title = "기말 발표";
            d.StartAt = now.Date.AddDays(3).AddHours(23).AddMinutes(59);
            schedules.Add(d);

            AddBulb("normal", 2, false); AddBulb("meeting", 3, false); AddBulb("normal", 2, false);
        }

        void Awake() { Init(); }

        MemberState NewMember(int nameIndex, int slot, DateTime now)
        {
            MemberState m = new MemberState();
            m.Id = nameIndex + 1;                       // 이름마다 id 고정 (나갔다 다시 와도 같은 사람)
            m.Name = Names[nameIndex];
            m.Slot = slot;
            m.HatColor = TeamColors.Get(TeamColors.IndexOf(m));   // 꾸미기 전: 자리 기본 색
            m.Status = StatusCode.Work;
            m.StatusSince = now;
            return m;
        }

        // ───────────── 정원·들어오고 나가기 (서버에서는 팀 만들기/들어가기/정원 바꾸기) ─────────────
        void SetTeamSize(int size)
        {
            size = Mathf.Clamp(size, TeamLimits.MinTeamSize, TeamLimits.MaxTeamSize);
            if (size < members.Count) { Note("지금 " + members.Count + "명이 있어서 정원을 " + size + "명으로 못 줄여요"); return; }
            if (size == teamSize) return;
            teamSize = size;
            Note("정원 " + size + "명");
            if (TeamChanged != null) TeamChanged();
        }

        void JoinOne()
        {
            if (members.Count >= teamSize) { Note("정원이 찼어요"); return; }
            int nameIndex = -1;
            for (int i = 0; i < Names.Length && nameIndex < 0; i++) if (GetMember(i + 1) == null) nameIndex = i;
            int slot = 0;
            while (members.Exists(x => x.Slot == slot)) slot++;
            MemberState m = NewMember(nameIndex, slot, DateTime.Now);
            members.Add(m);
            members.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            Note(m.Name + "이(가) 팀에 들어옴 (" + (slot + 1) + "번 집)");
            if (TeamChanged != null) TeamChanged();
            Raise(m);
        }

        void LeaveOne()
        {
            MemberState leaving = null;
            for (int i = members.Count - 1; i >= 0 && leaving == null; i--) if (!members[i].IsMe) leaving = members[i];
            if (leaving == null) { Note("나 말고는 아무도 없어요"); return; }
            members.Remove(leaving);
            beforeMeeting.Remove(leaving.Id);
            Note(leaving.Name + "이(가) 팀에서 나감 → 빈 집");
            if (TeamChanged != null) TeamChanged();
        }

        void Update()
        {
            tick += Time.unscaledDeltaTime;
            if (tick < 0.5f) return;
            tick = 0f;
            DateTime now = DateTime.Now;

            // 직접 고른 상태의 시간이 끝나면 작업 중으로
            for (int i = 0; i < members.Count; i++)
            {
                MemberState m = members[i];
                if (m.StatusUntil.HasValue && now >= m.StatusUntil.Value && !beforeMeeting.ContainsKey(m.Id))
                    SetStatus(m, StatusCode.Work, null);
            }

            // 회의 시작·끝
            for (int i = 0; i < schedules.Count; i++)
            {
                Schedule s = schedules[i];
                if (!s.IsMeeting) continue;
                if (now >= s.StartAt && now < s.EndAt && !meetingsStarted.Contains(s.Id)) StartMeeting(s);
                else if (now >= s.EndAt && meetingsStarted.Contains(s.Id) && !meetingsEnded.Contains(s.Id)) EndMeeting(s);
            }
        }

        // ───────────── 팀원 흉내 ─────────────
        void SetStatus(MemberState m, string status, DateTime? until)
        {
            if (m == null) return;
            m.Status = status;
            m.StatusSince = DateTime.Now;
            m.StatusUntil = until;
            Raise(m);
            if (!m.IsMe && StatusCode.AtComputer(status)) CatchUp(m);
        }

        void Raise(MemberState m) { if (MemberChanged != null) MemberChanged(m); }

        /// <summary>컴퓨터 앞에 돌아온 팀원이 밀린 쪽지·공지·상자를 처리</summary>
        void CatchUp(MemberState m)
        {
            float t = 0.8f;
            for (int i = 0; i < mails.Count; i++)
            {
                Mail x = mails[i];
                if (x.ToId == m.Id && !x.IsRead) { Later(t, () => ReadAs(x)); t += 0.6f; }
            }
            for (int i = 0; i < notices.Count; i++)
            {
                Notice n = notices[i];
                if (!n.CheckedBy.Contains(m.Id)) { Later(t, () => CheckNoticeAs(m.Id, n)); t += 0.6f; }
            }
            for (int i = 0; i < parcels.Count; i++)
            {
                Parcel p = parcels[i];
                if (p.ToId == m.Id && !p.IsOpened) { Later(t, () => OpenAs(p)); t += 0.6f; }
            }
        }

        void ReadAs(Mail m)
        {
            MemberState to = GetMember(m.ToId);
            if (m.IsRead || to == null || !StatusCode.AtComputer(to.Status)) return;
            m.ReadAt = DateTime.Now;
            if (MailboxChanged != null) MailboxChanged(m.ToId);
            Note(to.Name + "이(가) 우편을 읽음");
        }

        void CheckNoticeAs(int memberId, Notice n)
        {
            if (n == null || n.CheckedBy.Contains(memberId)) return;
            MemberState m = GetMember(memberId);
            if (m == null || (!m.IsMe && !StatusCode.AtComputer(m.Status))) return;
            n.CheckedBy.Add(memberId);
            if (NoticeChanged != null) NoticeChanged(n);
        }

        void OpenAs(Parcel p)
        {
            MemberState to = GetMember(p.ToId);
            if (p.IsOpened || to == null || !StatusCode.AtComputer(to.Status)) return;
            p.OpenedAt = DateTime.Now;
            if (ParcelChanged != null) ParcelChanged(p);
            Note(to.Name + "이(가) 상자를 열어 " + p.FileName + " 저장");
        }

        Mail NewMail(int fromId, int toId, string kind, string text)
        {
            Mail m = new Mail();
            m.Id = nextId++; m.FromId = fromId; m.ToId = toId; m.Kind = "note";   // 12/13 엽서 없앰
            m.Text = text; m.SentAt = DateTime.Now;
            mails.Add(m);
            if (toId == myId) myMailbox.Add(m);
            if (MailboxChanged != null) MailboxChanged(toId);
            return m;
        }

        void PostNoticeAs(int authorId, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Notice n = new Notice();
            n.Id = nextId++; n.AuthorId = authorId; n.CreatedAt = DateTime.Now;
            n.Text = text.Length > TeamLimits.MaxTextLength ? text.Substring(0, TeamLimits.MaxTextLength) : text;
            n.CheckedBy.Add(authorId);
            notices.Add(n);
            if (NoticeChanged != null) NoticeChanged(n);
            for (int i = 0; i < members.Count; i++)
            {
                MemberState m = members[i];
                if (m.IsMe || m.Id == authorId || !StatusCode.AtComputer(m.Status)) continue;
                Later(UnityEngine.Random.Range(1.5f, 4f), () => CheckNoticeAs(m.Id, n));
            }
        }

        string SendParcelAs(int fromId, int toId, string filePath)
        {
            MemberState to = GetMember(toId);
            if (to == null || toId == fromId) return "받는 사람을 다시 골라 주세요.";
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return "파일을 찾을 수 없어요.";
            long size = new FileInfo(filePath).Length;
            if (size > TeamLimits.MaxFileBytes) return (size / (1024 * 1024)) + "MB라서 못 보내요. 한 개에 50MB까지예요.";

            Parcel p = new Parcel();
            p.Id = nextId++; p.FromId = fromId; p.ToId = toId; p.FileName = Path.GetFileName(filePath);
            p.FileSize = size; p.SentAt = DateTime.Now;
            parcels.Add(p);
            parcelSource[p.Id] = filePath;
            if (ParcelChanged != null) ParcelChanged(p);
            if (toId != myId && StatusCode.AtComputer(to.Status)) Later(openDelay, () => OpenAs(p));
            return null;
        }

        void AddBulb(string kind, int count, bool raise)
        {
            Bulb b = new Bulb();
            b.Id = nextId++; b.Kind = kind; b.MemberCount = count;
            b.SlotStart = DateTime.Now.AddMinutes(-30 * (16 - bulbs.Count));
            bulbs.Add(b);
            if (raise && BulbLit != null) BulbLit(b);
        }

        void StartMeeting(Schedule s)
        {
            meetingsStarted.Add(s.Id);
            for (int i = 0; i < members.Count; i++)
            {
                MemberState m = members[i];
                if (!m.IsMe && !StatusCode.AtComputer(m.Status)) continue;
                beforeMeeting[m.Id] = m.Status;
                SetStatus(m, StatusCode.Meet, s.EndAt);
            }
            Note("회의 시작: " + s.Title);
        }

        void EndMeeting(Schedule s)
        {
            meetingsEnded.Add(s.Id);
            int n = 0;
            foreach (KeyValuePair<int, string> kv in new Dictionary<int, string>(beforeMeeting))
            {
                SetStatus(GetMember(kv.Key), kv.Value, null);
                n++;
            }
            beforeMeeting.Clear();
            // 회의 전구는 따로 켜지 않는다: 회의 시간도 TogetherClock이 함께한 시간으로 세고, 절반 넘게 회의면 보라 전구
            Note("회의 끝: " + s.Title);
        }

        MemberState RandomMate(bool atComputer)
        {
            List<MemberState> c = new List<MemberState>();
            for (int i = 0; i < members.Count; i++)
                if (!members[i].IsMe && (!atComputer || StatusCode.AtComputer(members[i].Status))) c.Add(members[i]);
            return c.Count > 0 ? c[UnityEngine.Random.Range(0, c.Count)] : null;
        }

        void Later(float seconds, Action a) { StartCoroutine(LaterRoutine(seconds, a)); }
        IEnumerator LaterRoutine(float seconds, Action a) { yield return new WaitForSecondsRealtime(seconds); a(); }

        void Note(string s) { lastAction = s; Debug.Log("[가짜 팀원] " + s); }

        static string UniquePath(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path), name = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
            for (int i = 2; i < 100; i++)
            {
                string p = Path.Combine(dir, name + " (" + i + ")" + ext);
                if (!File.Exists(p)) return p;
            }
            return path;
        }

        /// <summary>시험용 가짜 파일 만들기 (sizeMB 크기)</summary>
        public static string MakeFakeFile(string fileName, long sizeMB)
        {
            string dir = Path.Combine(Application.temporaryCachePath, "maeul_mock");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, fileName);
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                fs.SetLength(sizeMB * 1024 * 1024);
            return path;
        }

        // ───────────── 패널 ─────────────
        void OnGUI()
        {
            if (!showPanel) return;
            DesktopState d = DesktopState.Current;
            if (MaeulSpace.DesktopMode && d.ForegroundIsFullscreen && !d.ForegroundIsOurs) return;   // 영상·슬라이드쇼 전체 화면이면 숨김
            MaeulGui.Ensure();
            if (collapsed)
            {
                if (GUI.Button(new Rect(panel.x, panel.y, 130, 28), "가짜 팀원 패널", MaeulGui.Button)) collapsed = false;
                return;
            }
            panel = GUILayout.Window(40311, panel, DrawPanel, "가짜 팀원 패널 (시험용)", MaeulGui.Window, GUILayout.Width(330));
        }

        void DrawPanel(int id)
        {
            GUILayout.Label("팀 인원 (정원 " + teamSize + "명 · 들어온 사람 " + members.Count + "명)", MaeulGui.Header);
            GUILayout.BeginHorizontal();
            bool minus = GUILayout.Button("정원 −", MaeulGui.Button);
            bool plus = GUILayout.Button("정원 +", MaeulGui.Button);
            bool join = GUILayout.Button("들어오기", MaeulGui.Button);
            bool leave = GUILayout.Button("나가기", MaeulGui.Button);
            GUILayout.EndHorizontal();
            if (minus) SetTeamSize(teamSize - 1);
            else if (plus) SetTeamSize(teamSize + 1);
            else if (join) JoinOne();
            else if (leave) LeaveOne();

            GUILayout.Space(4);
            GUILayout.Label("팀원 상태 (누르면 다음 상태로)", MaeulGui.Header);
            for (int i = 0; i < members.Count; i++)
            {
                MemberState m = members[i];
                GUILayout.BeginHorizontal();
                string extra = m.StatusUntil.HasValue ? " · ~" + m.StatusUntil.Value.ToString("HH:mm") : "";
                GUILayout.Label(m.Name + (m.IsMe ? "(나)" : "") + " · " + StatusStyle.Get(m.Status).Label + extra + (m.FocusMode ? " · 과제 모드" : ""), MaeulGui.Small, GUILayout.Width(210));
                if (GUILayout.Button("바꾸기", MaeulGui.Button, GUILayout.Width(80))) CycleStatus(m);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(4);
            GUILayout.Label("팀원 쪽에서 일어나는 일", MaeulGui.Header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("쪽지 받기", MaeulGui.Button)) MateSendsMail();
            if (GUILayout.Button("택배 받기", MaeulGui.Button)) MateSendsParcel();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("팀원 공지", MaeulGui.Button)) MatePostsNotice();
            if (GUILayout.Button("마감 D-1", MaeulGui.Button)) AddDeadline(1);
            if (GUILayout.Button("1분 뒤 회의", MaeulGui.Button)) AddMeeting(1);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("지금 회의(2분)", MaeulGui.Button)) AddMeeting(0);
            if (GUILayout.Button("전구", MaeulGui.Button)) LightBulb("normal");
            if (GUILayout.Button("별 전구", MaeulGui.Button)) LightBulb("star");
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("바탕화면 엘프에게 파일 놓기 (가짜)", MaeulGui.Header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("발표자료.pptx 2MB", MaeulGui.Button)) DropFake("발표자료.pptx", 2);
            if (GUILayout.Button("시연영상.mp4 51MB", MaeulGui.Button)) DropFake("시연영상.mp4", 51);
            GUILayout.EndHorizontal();

            if (lastAction.Length > 0) GUILayout.Label("최근: " + lastAction, MaeulGui.Small);
            if (GUILayout.Button("패널 접기", MaeulGui.Button)) collapsed = true;
            GUI.DragWindow(new Rect(0, 0, 10000, 28));
        }

        void CycleStatus(MemberState m)
        {
            int k = Array.IndexOf(Cycle, m.Status);
            string next = Cycle[(k + 1) % Cycle.Length];
            DateTime? until = null;
            if (next == StatusCode.Read) until = DateTime.Now.AddMinutes(30);
            else if (next == StatusCode.Offline || next == StatusCode.Meet) until = DateTime.Now.AddMinutes(60);
            SetStatus(m, next, until);
            Note(m.Name + " → " + StatusStyle.Get(next).Label);
        }

        void MateSendsMail()
        {
            MemberState from = RandomMate(true);
            if (from == null) { Note("컴퓨터 앞에 있는 팀원이 없어요. 상태를 작업 중으로 바꿔 보세요."); return; }
            Mail m = NewMail(from.Id, myId, "note", "수정한 파일 확인 부탁해");
            if (MailArrived != null) MailArrived(m);
            Note(from.Name + "이(가) 쪽지를 보냄");
        }

        void MateSendsParcel()
        {
            MemberState from = RandomMate(true);
            if (from == null) { Note("컴퓨터 앞에 있는 팀원이 없어요."); return; }
            string err = SendParcelAs(from.Id, myId, MakeFakeFile("회의록.pdf", 1));
            Note(err ?? from.Name + "이(가) 회의록.pdf 택배를 보냄");
        }

        void MatePostsNotice()
        {
            MemberState from = RandomMate(true);
            if (from == null) { Note("컴퓨터 앞에 있는 팀원이 없어요."); return; }
            PostNoticeAs(from.Id, "발표 자료는 금요일까지 올려 주세요");
            Note(from.Name + "이(가) 공지를 올림");
        }

        void AddDeadline(int days)
        {
            Schedule s = new Schedule();
            s.Id = nextId++; s.AuthorId = members[Mathf.Min(2, members.Count - 1)].Id; s.Kind = "deadline"; s.Title = "중간 점검";
            s.StartAt = DateTime.Now.Date.AddDays(days).AddHours(23).AddMinutes(59);
            schedules.Add(s);
            if (ScheduleChanged != null) ScheduleChanged(s);
            Note("마감 추가: " + s.Title + " D-" + days);
        }

        void AddMeeting(int minutesFromNow)
        {
            Schedule s = new Schedule();
            s.Id = nextId++; s.AuthorId = members[Mathf.Min(2, members.Count - 1)].Id; s.Kind = "meeting"; s.Title = "팀 회의";
            s.StartAt = DateTime.Now.AddMinutes(minutesFromNow).AddSeconds(minutesFromNow == 0 ? -1 : 0);
            s.DurationMin = 2;
            schedules.Add(s);
            if (ScheduleChanged != null) ScheduleChanged(s);
            Note("회의 일정: " + s.StartAt.ToString("HH:mm") + "부터 2분");
        }

        void LightBulb(string kind)
        {
            if (bulbs.Count >= 16) { Note("전구 16칸이 다 찼어요."); return; }
            AddBulb(kind, kind == "star" ? 5 : 2, true);
            Note((kind == "star" ? "별 " : "") + "전구 켜짐");
        }

        void DropFake(string name, long mb)
        {
            string path = MakeFakeFile(name, mb);
            if (MaeulLinks.Village != null) MaeulLinks.Village.OnFileDropped(path);
            Note("엘프에게 " + name + " (" + mb + "MB) 놓음");
        }
    }
}
