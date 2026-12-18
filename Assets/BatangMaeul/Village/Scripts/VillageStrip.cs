// ─────────────────────────────────────────────────────────────
// VillageStrip.cs  —  마을 띠 (파트너가 채워 나갈 파일)
//
//  지금은 '돌아가는 빈 틀'이다. 네모 집 5채, 불빛 색, 우편함 깃발, 상자, 접기 탭만 있다.
//  파트너는 이 파일을 시작점으로 진짜 그림·애니메이션·쪽지 창·게시판·광장·전구를 만든다.
//
//  바꾸면 안 되는 것: IVillageStrip 의 이름들 (TopY, Folded, FoldChanged, ShowCountdown,
//                     OnFileDropped, SetVisible). 윤호가 바탕화면 쪽에서 이 이름으로 부른다.
//  팀 데이터는 MaeulLinks.Team (ITeamLink) 으로만 읽고 쓴다.
//  내 엘프가 마을로 오가는 건 MaeulLinks.DesktopElf 로 넘겨받는다 (아래 '문에서 넘겨받기 예시').
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul.Village
{
    public partial class VillageStrip : MonoBehaviour, IVillageStrip
    {
        [Header("띠 크기 (배율 100% 기준 픽셀)")]
        public float stripHeightPx = 160f;
        [SerializeField, Min(1f), Tooltip("마을 엘프 이동 속도 (배율 100% 기준 초당 픽셀)")]
        float elfWalkSpeedPx = 280f;
        [SerializeField] VillageArtSet villageArt;

        [Tooltip("집 5채의 가로 위치 (작업 영역 너비 대비 비율, 체험판과 같음)")]
        public float[] houseX = { 0.07f, 0.175f, 0.75f, 0.845f, 0.94f };

        // ── IVillageStrip ──
        public event Action<bool> FoldChanged;
        public bool Folded { get { return folded; } }
        public float TopY { get { return folded ? MaeulSpace.GroundY : MaeulSpace.GroundY + StripHeight; } }

        float StripHeight { get { return stripHeightPx * MaeulSpace.ArtScale / MaeulSpace.PPU; } }
        ITeamLink Team { get { return MaeulLinks.Team; } }

        class House
        {
            public MemberState Member;
            public Transform Root;
            public SpriteRenderer Light, Flag, FlagDown, Box;
            public SpriteRenderer Roof;        // 12/13 지붕 색 레이어 (내 색을 입힘)
            public string LookSig;             // 12/13 엘프 종류·색이 바뀌었는지 알아보기용
            public Vector3 MailboxClickAnchor, BoxClickAnchor;
            public bool UsesWindowOverlay;
            public float RoofHeight;
        }

        class Snowflake
        {
            public Transform Visual;
            public float HorizontalPosition, VerticalPosition, FallSpeed, Phase;
        }

        class MailDraft
        {
            public int RecipientId;
            public string Kind;
            public string Text = "";
        }

        class MeetingGuest
        {
            public Transform Walker, LeftShoe, RightShoe;
            public IDesktopElf DesktopElf;
            public bool Moving;
            public bool AtWorkbench;
        }

        enum BoardForm { None, Notice, Deadline, Meeting, NoticeList, MeetingLink }

        readonly Dictionary<int, House> houses = new Dictionary<int, House>();
        readonly Dictionary<int, DateTime?> countdowns = new Dictionary<int, DateTime?>();
        readonly Dictionary<string, Texture2D> statusIcons = new Dictionary<string, Texture2D>();
        readonly List<Snowflake> snowflakes = new List<Snowflake>();
        Transform visualRoot;
        Rect snowArea;
        Rect drawnBounds;
        float drawnScale;
        float snowTime;
        bool folded, visible = true;
        bool mailDeliveryInProgress;
        bool mailReadInProgress;
        int activeMailWalks;
        string pendingDrop;           // 엘프에게 놓인 파일 (받는 사람 고르는 중)
        string message = "";
        float messageUntil;
        static Sprite white;
        Texture2D foldedLight;
        MailDraft mailDraft;
        GUIStyle mailInputStyle;
        bool mailImeActive;
        bool focusMailInput;
        GUIStyle mailReadingStyle;
        string mailReadingText;
        float mailReadingUntil;
        Transform board;
        Transform megaphoneElf;
        bool boardOpen;
        BoardForm boardForm;
        string boardDraft = "";
        DateTime boardDate;
        float nextDeadlineCheck, deadlineShoutUntil, meetingLettersUntil;
        string deadlineShout;
        Texture2D checkedNoticeIcon, meetingLetterIcon;
        readonly HashSet<int> announcedMeetings = new HashSet<int>();
        readonly Dictionary<int, MeetingGuest> meetingGuests = new Dictionary<int, MeetingGuest>();
        readonly List<int> departingGuests = new List<int>();
        // 12/15 모여앉기 (지연 에셋 ElfHuddle): 모닥불 뒤 반원. 왼쪽부터 앉은 순서 = 팀원 id
        readonly List<int> huddle = new List<int>();
        Transform workbench;
        Transform plaza, flame, flameCore, meetingActors;
        SpriteRenderer campfireArtwork;
        Schedule activeMeeting;
        bool plazaLocalPending;
        float nextMeetingCheck;
        int plazaWalks;

        void Awake() { MaeulLinks.Village = this; }

        void Start()
        {
            if (Team == null) { Debug.LogError("[마을] MaeulLinks.Team 이 비어 있어요. 시험 씬이면 VillageTestBootstrap이 있는지 확인하세요."); enabled = false; return; }
            if (villageArt == null) villageArt = Resources.Load<VillageArtSet>("VillageArtSet");
            InitializeDeliveryFeatures();
            BuildStatusIcons();
            foldedLight = MakePixelTexture("Folded House Light", new Color32(255, 255, 255, 255),
                "..####..", ".######.", "########", "########",
                "########", "########", ".######.", "..####..");
            checkedNoticeIcon = MakePixelTexture("Notice Checked", new Color32(102, 220, 154, 255),
                "......##", ".....##.", "....##..", "##.##...", ".###....", "..#.....");
            meetingLetterIcon = MakePixelTexture("Meeting Letter", new Color32(246, 222, 173, 255),
                "########", "##....##", "#.####.#", "#..##..#", "#......#", "########");
            meetingActors = new GameObject("Meeting Elves").transform;
            meetingActors.SetParent(transform, false);
            Build(CurrentBounds(), MaeulSpace.ArtScale);
            foreach (Schedule schedule in Team.Schedules)
                if (schedule.IsMeeting) announcedMeetings.Add(schedule.Id);
            foreach (Notice notice in Team.Notices) announcedNotices.Add(notice.Id);
            Team.TeamChanged += OnRosterChanged;
            Team.MemberChanged += OnMemberChanged;
            Team.MailboxChanged += OnMailboxChanged;
            Team.MailArrived += OnMailArrived;
            Team.ParcelChanged += OnParcelChanged;
            Team.NoticeChanged += OnNoticeChanged;
            Team.ScheduleChanged += OnScheduleChanged;
            Team.BulbLit += OnBulbLit;
        }

        void OnDestroy()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            StopPanel();
            CloseWorkPanel();
#endif
            if (mailImeActive) Input.imeCompositionMode = IMECompositionMode.Auto;
            foreach (Texture2D icon in statusIcons.Values) Destroy(icon);
            if (foldedLight != null) Destroy(foldedLight);
            if (checkedNoticeIcon != null) Destroy(checkedNoticeIcon);
            if (meetingLetterIcon != null) Destroy(meetingLetterIcon);
            DisposeDeliveryFeatures();
            DisposeVillageElfArt();
            if (skyMaterial != null) Destroy(skyMaterial);
            if (Team == null) return;
            Team.TeamChanged -= OnRosterChanged;
            Team.MemberChanged -= OnMemberChanged;
            Team.MailboxChanged -= OnMailboxChanged;
            Team.MailArrived -= OnMailArrived;
            Team.ParcelChanged -= OnParcelChanged;
            Team.NoticeChanged -= OnNoticeChanged;
            Team.ScheduleChanged -= OnScheduleChanged;
            Team.BulbLit -= OnBulbLit;
        }

        // ───────────── 알림 받기 ─────────────
        bool rosterDirty;
        void OnRosterChanged() { rosterDirty = true; }

        void OnMemberChanged(MemberState member)
        {
            countdowns[member.Id] = member.StatusUntil;
            if (!houses.TryGetValue(member.Id, out House house)) return;
            house.Member = member;
            // 12/13 엘프 꾸미기: 종류·색이 바뀌면 마을을 다시 그림 (지붕·확성기 엘프·회의 엘프)
            if (house.LookSig != LookSig(member)) rosterDirty = true;
            Refresh(house);
        }

        static string LookSig(MemberState m) { return ElfKinds.Of(m) + "/" + TeamColors.IndexOf(m) + "/" + HouseKinds.IndexFor(m); }
        void OnMailboxChanged(int memberId) { House h; if (houses.TryGetValue(memberId, out h)) Refresh(h); }
        void OnParcelChanged(Parcel p) { HandleParcelChange(p); }

        void OnMailArrived(Mail m)
        {
            AutoUnfold();
            const string item = "쪽지";   // 12/13 엽서 없앰 (예전에 온 엽서도 쪽지로)
            if (!houses.TryGetValue(m.FromId, out House sender) ||
                !houses.TryGetValue(Team.MyId, out House recipient) || sender == recipient)
            {
                Say(item + "가 우편함에 왔어요");
                return;
            }

            StartCoroutine(WalkMailRoute(sender, recipient, m.Kind, () =>
            {
                Say(sender.Member.Name + "의 " + item + "가 우편함에 왔어요");
                return true;
            }));
        }

        readonly HashSet<int> announcedNotices = new HashSet<int>();
        readonly Dictionary<int, string> noticeTexts = new Dictionary<int, string>();   // 12/15 고친 공지 알아보기

        void OnNoticeChanged(Notice n)
        {
            string oldText;
            bool edited = noticeTexts.TryGetValue(n.Id, out oldText) && oldText != n.Text;
            noticeTexts[n.Id] = n.Text;
            if (announcedNotices.Add(n.Id))
            {
                // 12/13: 새 공지 → 게시판 옆 엘프가 확성기로 알림 (공지 올리기 창 안내 문구와 같게)
                deadlineShout = "공지: " + (n.Text.Length > 24 ? n.Text.Substring(0, 24) + "…" : n.Text);
                deadlineShoutUntil = Time.realtimeSinceStartup + 4f;
                if (megaphoneElf != null) megaphoneElf.gameObject.SetActive(true);
                AutoUnfold();
                return;
            }
            if (edited) { Say("공지를 고쳤어요: " + (n.Text.Length > 24 ? n.Text.Substring(0, 24) + "…" : n.Text)); return; }
            Say("공지 확인 " + n.CheckedBy.Count + "/" + Team.Members.Count + ": " + n.Text);
        }

        void OnScheduleChanged(Schedule s)
        {
            Say((s.IsMeeting ? "회의 일정: " : "마감: ") + s.Title + " " + s.StartAt.ToString("M/d HH:mm"));
            if (s.IsMeeting && announcedMeetings.Add(s.Id))
                meetingLettersUntil = Time.realtimeSinceStartup + 3f;
            nextDeadlineCheck = 0f;
            nextMeetingCheck = 0f;
            AutoUnfold();
        }

        void OnBulbLit(Bulb b)
        {
            RefreshBulbs(b);   // 12/11: 30분마다 켜지므로 띠를 저절로 펼치지 않음 (UX: 저절로 펼침은 쪽지·공지·택배만)
        }

        // ───────────── IVillageStrip ─────────────
        public void ShowCountdown(int memberId, DateTime? until)
        {
            countdowns[memberId] = until;
        }

        public void OnFileDropped(string path)
        {
            if (!File.Exists(path)) { Say("파일을 찾을 수 없어요"); return; }
            long size = new FileInfo(path).Length;
            if (size > TeamLimits.MaxFileBytes) { Say((size / (1024 * 1024)) + "MB는 너무 무거워. 50MB까지만 들 수 있어"); return; }
            AutoUnfold();
            pendingDrop = path;     // OnGUI에서 받는 사람을 고른다 (엘프 머리 위 말풍선)
            pendingDropSince = Time.realtimeSinceStartup;
            pendingDropFocused = false;
        }

        float pendingDropSince;
        bool pendingDropFocused;
        public bool PickingParcel { get { return pendingDrop != null; } }
        readonly List<int> pickIds = new List<int>(4);
        readonly List<string> pickNames = new List<string>(4);

        void OnApplicationFocus(bool focused)
        {
            // 받는 사람 고르는 말풍선: 우리 앱을 눌렀다가(포커스) 바깥을 누르면 닫음 (UX: 바깥 클릭 = 닫기)
            if (pendingDrop == null) return;
            if (focused) pendingDropFocused = true;
            else if (pendingDropFocused) CancelDrop();
        }

        void CancelDrop()
        {
            pendingDrop = null;
            Say("택배는 안 보냈어요");
        }

        /// <summary>"누구한테 보낼까?" + 팀원 이름 버튼. 엘프가 보이면 엘프 머리 위, 아니면 내 집 위</summary>
        void DrawParcelPicker(Camera cam, Vector3 g)
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { e.Use(); CancelDrop(); return; }
            if (Time.realtimeSinceStartup - pendingDropSince > 30f) { CancelDrop(); return; }

            pickIds.Clear();
            pickNames.Clear();
            foreach (MemberState m in Team.Members)
            {
                if (m.IsMe) continue;
                pickIds.Add(m.Id);
                pickNames.Add(MaeulPanel.Fit(m.Name, MaeulGui.BubbleText, 128f * MaeulGui.K));   // 12/16 아주 길 때만 줄임표
            }
            if (pickIds.Count == 0) { pendingDrop = null; Say("보낼 팀원이 없어요"); return; }

            Vector2 tip;
            if (MaeulLinks.ElfHead == null || !MaeulLinks.ElfHead(out tip))
            {
                tip = new Vector2(g.x, Screen.height - g.y - 110f * MaeulSpace.ArtScale);
                if (houses.TryGetValue(Team.MyId, out House mine))
                {
                    Vector3 roof = cam.WorldToScreenPoint(mine.Root.position + Vector3.up * mine.RoofHeight);
                    tip = new Vector2(roof.x, Screen.height - roof.y - 44f * MaeulGui.K);   // 이름표 두 줄 위
                }
            }
            string file = Path.GetFileName(pendingDrop);
            string title = file.Length <= 14 ? file + " 누구한테 보낼까?" : "누구한테 보낼까?";
            int hit = MaeulGui.Ask(tip, title, pickNames.ToArray(), null, out Rect body);
            if (hit < 0) return;
            string path = pendingDrop;
            pendingDrop = null;
            TryDispatchParcel(pickIds[hit], path);
        }

        public void SetVisible(bool v)
        {
            visible = v;
            if (visualRoot != null) visualRoot.gameObject.SetActive(v && !folded);
            if (meetingActors != null) meetingActors.gameObject.SetActive(v && !folded);
            SyncMailIme();
        }

        public void SetFolded(bool f)
        {
            if (f == folded) return;
            folded = f;
            if (visualRoot != null) visualRoot.gameObject.SetActive(visible && !folded);
            if (meetingActors != null) meetingActors.gameObject.SetActive(visible && !folded);
            SyncMailIme();
            if (FoldChanged != null) FoldChanged(folded);
        }

        void AutoUnfold() { if (folded) SetFolded(false); }   // 알림이 오면 저절로 펼침

        // ───────────── 문에서 넘겨받기 예시 (쪽지 배달) ─────────────
        public void SendMailWithElf(int toId, string kind, string text)
        {
            TryStartMailDelivery(toId, kind, text);
        }

        /// <summary>마을에서 다른 걸음(배달·편지 읽기·회의 데려오기)이 진행 중이거나 내 엘프가 회의 자리에 있으면 true</summary>
        bool VillageWalkBusy
        {
            get
            {
                return mailDeliveryInProgress || mailReadInProgress || parcelWalkRequested || plazaLocalPending ||
                       (Team != null && meetingGuests.ContainsKey(Team.MyId));
            }
        }

        // 12/11: 쪽지·택배는 어떤 상태든 바로 보낸다 (예전: 엘프가 쉬는 중·회의 중이면 "바빠요"로 막힘)
        //  · 바탕화면 엘프가 나와 있으면(또는 집 안에 있으면) 문으로 들어가서 마을에서 배달
        //  · 바탕화면 엘프를 지금 쓸 수 없으면(잡혀 있음 등) 마을의 내 집에서 바로 출발
        //  · 마을에서 이미 다른 걸음 중이거나 내 엘프가 회의 자리에 있으면 걷는 장면 없이 바로 넣음
        bool TryStartMailDelivery(int toId, string kind, string text)
        {
            ITeamLink team = Team;
            if (team == null || !houses.TryGetValue(team.MyId, out House sender) ||
                !houses.TryGetValue(toId, out House recipient))
            {
                Say("배달할 집을 찾을 수 없어요");
                return false;
            }

            if (VillageWalkBusy)
            {
                bool sentNow = team.SendMail(recipient.Member.Id, kind, text);
                Say(sentNow ? recipient.Member.Name + "의 우편함에 넣었어요" : "보내지 못했어요 (글자 수 확인)");
                return sentNow;
            }

            mailDeliveryInProgress = true;
            IDesktopElf elf = MaeulLinks.DesktopElf;
            bool withDesktopElf = elf != null && elf.IsFree;
            Action walk = () =>
            {
                if (this == null) return;
                AutoUnfold();
                StartCoroutine(WalkMailRoute(sender, recipient, kind, () =>
                {
                    bool sent = team.SendMail(recipient.Member.Id, kind, text);
                    Say(sent ? recipient.Member.Name + "의 우편함에 넣었어요" : "보내지 못했어요 (글자 수 확인)");
                    return sent;
                }, () =>
                {
                    mailDeliveryInProgress = false;
                    if (withDesktopElf) elf.ComeBackToDesktop();
                }));
            };
            if (withDesktopElf) elf.GoIntoVillage(walk);
            else walk();
            return true;
        }

        IEnumerator WalkMailRoute(House sender, House recipient, string kind, Func<bool> deliver,
            Action onReturned = null, Mail openedMail = null, bool carryingParcel = false)
        {
            float scale = MaeulSpace.ArtScale;
            Vector3 start = sender.Root.position + Vector3.up * (0.05f * scale);
            Vector3 deliverySpot = carryingParcel ? recipient.BoxClickAnchor : recipient.MailboxClickAnchor;
            Vector3 destination = new Vector3(deliverySpot.x, start.y, start.z);
            Transform walker = CreateWalkingElf(carryingParcel ? "Parcel Delivery Elf" : "Mail Delivery Elf",
                sender.Member, start, scale, visualRoot, out Transform leftShoe, out Transform rightShoe);
            // 12/13 엽서 없앰 → 손에 드는 건 쪽지 아니면 택배 상자
            Color paperColor = carryingParcel ? new Color(0.78f, 0.45f, 0.25f) : new Color(1f, 0.95f, 0.78f);
            string itemKind = carryingParcel ? "box" : "note";
            Sprite itemArt = ElfArtSet.ForMember(sender.Member)?.Item(itemKind);
            if (itemArt == null && villageArt != null)
                itemArt = carryingParcel ? villageArt.village_parcel_box : villageArt.village_letter;
            string itemName = carryingParcel ? "Parcel Box" : "Letter";
            Vector3 itemAnchor = start + new Vector3(0.15f * scale, 0.22f * scale, 0f);
            SpriteRenderer paper = itemArt != null ? NativeSprite(itemName, itemArt, itemAnchor, scale, 10, walker) :
                Quad(itemName, itemAnchor.x, itemAnchor.y, (carryingParcel ? 0.21f : 0.15f) * scale,
                    (carryingParcel ? 0.18f : 0.10f) * scale, paperColor, 10, walker);
            paper.enabled = openedMail == null;

            activeMailWalks++;
            try
            {
                yield return WalkBetween(walker, leftShoe, rightShoe, start, destination, scale, paper);
                if (openedMail != null)
                {
                    paper.enabled = true;
                    ElfArtPlayer reader = walker.GetComponentInChildren<ElfArtPlayer>(true);
                    if (reader != null)
                    {
                        reader.Play("Talk");
                        PlaceHandItem(reader, paper, destination.x < start.x);
                    }
                    yield return ShowAndReadMail(openedMail);
                    paper.enabled = false;
                }
                else
                {
                    if (deliver()) paper.enabled = false;
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                yield return WalkBetween(walker, leftShoe, rightShoe, destination, start, scale, paper, true);
            }
            finally
            {
                activeMailWalks--;
                if (walker != null)
                {
                    walker.gameObject.SetActive(false);
                    Destroy(walker.gameObject);
                }
                onReturned?.Invoke();
            }
        }

        Transform CreateWalkingElf(string name, MemberState member, Vector3 start, float scale, Transform parent,
            out Transform leftShoe, out Transform rightShoe)
        {
            Transform walker = new GameObject(name).transform;
            walker.SetParent(parent, false);
            walker.position = start;
            if (AttachElfArt(walker, member, scale, "SideIdle") != null)
            {
                leftShoe = rightShoe = null;
                return walker;
            }
            Color shoe = new Color(0.18f, 0.14f, 0.20f);
            Quad("Coat", start.x, start.y + 0.20f * scale, 0.22f * scale, 0.19f * scale,
                new Color(0.26f, 0.56f, 0.40f), 6, walker);
            Quad("Face", start.x, start.y + 0.35f * scale, 0.17f * scale, 0.14f * scale,
                new Color(1f, 0.83f, 0.65f), 7, walker);
            Quad("Hat", start.x, start.y + 0.45f * scale, 0.22f * scale, 0.09f * scale, member.HatColor, 8, walker);
            leftShoe = Quad("Left Shoe", start.x - 0.055f * scale, start.y + 0.06f * scale,
                0.08f * scale, 0.10f * scale, shoe, 7, walker).transform;
            rightShoe = Quad("Right Shoe", start.x + 0.055f * scale, start.y + 0.06f * scale,
                0.08f * scale, 0.10f * scale, shoe, 7, walker).transform;
            return walker;
        }

        IEnumerator WalkBetween(Transform walker, Transform leftShoe, Transform rightShoe,
            Vector3 start, Vector3 destination, float scale, SpriteRenderer item = null, bool enteringHome = false)
        {
            float worldSpeed = Mathf.Max(1f, elfWalkSpeedPx) * scale / MaeulSpace.PPU;
            float duration = Mathf.Max(0.4f, Vector3.Distance(start, destination) / worldSpeed);
            bool faceLeft = destination.x < start.x;
            ElfArtPlayer art = walker.GetComponentInChildren<ElfArtPlayer>(true);
            if (art != null)
            {
                walker.localScale = Vector3.one;
                art.SetLook(true, faceLeft, 1f);
                art.Play(item != null && item.enabled ? "Carry" : "SideWalk");
            }
            else walker.localScale = new Vector3(faceLeft ? -1f : 1f, 1f, 1f);

            float elapsed = 0f;
            Vector3 leftRest = leftShoe == null ? Vector3.zero : leftShoe.localPosition;
            Vector3 rightRest = rightShoe == null ? Vector3.zero : rightShoe.localPosition;
            while (elapsed < duration)
            {
                float progress = elapsed / duration;
                Vector3 position = Vector3.Lerp(start, destination, progress);
                if (art != null)
                {
                    walker.position = position;
                    if (item != null && item.enabled) PlaceHandItem(art, item, faceLeft);
                    else if (enteringHome && progress >= 0.82f)
                    {
                        art.Play("BackWalk");
                        art.SetLook(true, false, 1f);
                    }
                }
                else
                {
                    float step = Mathf.Sin(elapsed * 18f);
                    position.y += Mathf.Abs(step) * (0.04f * scale);
                    walker.position = position;
                    leftShoe.localPosition = leftRest + Vector3.up * (Mathf.Max(0f, step) * 0.05f * scale);
                    rightShoe.localPosition = rightRest + Vector3.up * (Mathf.Max(0f, -step) * 0.05f * scale);
                }
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            walker.position = destination;
            if (art != null)
            {
                if (item != null && item.enabled) PlaceHandItem(art, item, faceLeft);
                else art.Play(enteringHome ? "BackIdle" : "SideIdle");
            }
            else
            {
                leftShoe.localPosition = leftRest;
                rightShoe.localPosition = rightRest;
            }
        }

        public void SendParcelWithElf(int toId, string path)
        {
            TryDispatchParcel(toId, path);
        }

        // ───────────── 임시 그림 ─────────────
        Rect CurrentBounds()
        {
            PxRect area = MaeulSpace.WorkArea;
            return new Rect(MaeulSpace.ToWorldX(area.Left), MaeulSpace.GroundY,
                area.Width / MaeulSpace.PPU, StripHeight);
        }

        void Build(Rect bounds, float scale)
        {
            if (white == null)
            {
                Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                t.SetPixel(0, 0, Color.white); t.Apply();
                white = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            }
            if (visualRoot != null)
            {
                visualRoot.gameObject.SetActive(false);
                Destroy(visualRoot.gameObject);
            }
            houses.Clear();
            snowflakes.Clear();
            visualRoot = new GameObject("Visuals").transform;
            visualRoot.SetParent(transform, false);

            drawnBounds = bounds;
            drawnScale = scale;
            float left = bounds.x, width = bounds.width;
            float g = bounds.y, h = bounds.height, s = scale;

            if (villageArt != null && villageArt.village_background != null)
                SetSkyRenderer(TileStripSprite("Strip Background", villageArt.village_background, left, g, width, s, 0));
            else
                Quad("Strip Background", left + width / 2f, g + h / 2f, width, h, new Color(0.09f, 0.12f, 0.22f, 1f), 0);
            if (villageArt != null && villageArt.village_ground != null)
                TileStripSprite("Snow Ground", villageArt.village_ground, left, g, width, s, 1);
            else
                Quad("Road", left + width / 2f, g + 0.03f * s, width, 0.06f * s, new Color(0.89f, 0.91f, 0.95f, 1f), 1);
            BuildSnow(left, width, g, h, s);
            BuildWorkbench(left + width * (Team.TeamSize > 5 ? 0.342f : 0.286f), g, s);
            BuildBoard(left + width * 0.40f, g, s);
            BuildPlaza(left + width * 0.61f, g, s);
            BuildTimeDisplay(left, width, g, h, s);

            IReadOnlyList<MemberState> members = Team.Members;
            rosterDirty = false;
            for (int slot = 0; slot < Team.TeamSize; slot++)
            {
                MemberState m = null;
                foreach (var person in members) if (person.Slot == slot) { m = person; break; }
                float fraction = slot < houseX.Length ? houseX[slot] : 0.28f;
                float x = left + width * fraction;
                if (m == null)
                {
                    Sprite emptyArt = villageArt == null ? null : Variant(villageArt.village_houses, slot);
                    if (emptyArt != null) NativeSprite("빈 집", emptyArt, new Vector3(x, g), s, 2, visualRoot);
                    else Quad("빈 집", x, g + 0.3f*s, 0.7f*s, 0.6f*s, Color.gray, 2, visualRoot);
                    continue;
                }
                House hs = new House();
                hs.Member = m;
                hs.Root = new GameObject("House " + m.Name).transform;
                hs.Root.SetParent(visualRoot, false);
                hs.Root.position = new Vector3(x, g, 0f);
                BuildHouseArt(hs, s);
                hs.LookSig = LookSig(m);
                houses[m.Id] = hs;
                if (!countdowns.ContainsKey(m.Id)) countdowns[m.Id] = m.StatusUntil;
                Refresh(hs);
            }
            visualRoot.gameObject.SetActive(visible && !folded);
            meetingActors.gameObject.SetActive(visible && !folded);
            RelayoutHuddle();
        }

        void BuildSnow(float left, float width, float ground, float height, float scale)
        {
            float margin = 0.06f * scale;
            snowArea = new Rect(left + margin, ground + margin,
                Mathf.Max(0f, width - 2f * margin), Mathf.Max(0f, height - 2f * margin));
            var random = new System.Random(1209);
            int count = Mathf.Clamp(Mathf.RoundToInt(width / (0.34f * scale)), 12, 84);
            for (int index = 0; index < count; index++)
            {
                float size = (0.015f + (float)random.NextDouble() * 0.025f) * scale;
                float opacity = 0.27f + (float)random.NextDouble() * 0.47f;
                Snowflake flake = new Snowflake
                {
                    HorizontalPosition = (float)random.NextDouble(),
                    VerticalPosition = (float)random.NextDouble(),
                    FallSpeed = 0.13f + (float)random.NextDouble() * 0.19f,
                    Phase = (float)random.NextDouble() * Mathf.PI * 2f,
                    Visual = Quad("Snowflake", left, ground, size, size,
                        new Color(0.85f, 0.91f, 1f, opacity), 1).transform
                };
                snowflakes.Add(flake);
            }
            UpdateSnow(0f);
        }

        void BuildBoard(float x, float ground, float scale)
        {
            board = new GameObject("Team Board").transform;
            board.SetParent(visualRoot, false);
            board.position = new Vector3(x, ground, 0f);
            Color wood = new Color(0.43f, 0.26f, 0.20f);
            Sprite art = villageArt == null ? null : villageArt.village_board;
            if (art == null)
            {
                Quad("Board Post", x, ground + 0.20f * scale, 0.12f * scale, 0.40f * scale, wood, 2, board);
                Quad("Board Sign", x, ground + 0.46f * scale, 1.65f * scale, 0.39f * scale, wood, 3, board);
            }
            else NativeSprite("Board Art", art, board.position, scale, 3, board);

            float elfX = x - 1.0f * scale;
            megaphoneElf = new GameObject("Megaphone Elf").transform;
            megaphoneElf.SetParent(board, false);
            megaphoneElf.position = new Vector3(elfX, ground, 0f);
            if (AttachElfArt(megaphoneElf, Team.GetMember(Team.MyId), scale, "Megaphone") == null)
            {
                Quad("Coat", elfX, ground + 0.16f * scale, 0.20f * scale, 0.24f * scale,
                    new Color(0.30f, 0.55f, 0.39f), 6, megaphoneElf);
                Quad("Face", elfX, ground + 0.34f * scale, 0.15f * scale, 0.15f * scale,
                    new Color(1f, 0.83f, 0.65f), 7, megaphoneElf);
                Quad("Hat", elfX, ground + 0.44f * scale, 0.20f * scale, 0.09f * scale,
                    new Color(0.81f, 0.35f, 0.30f), 8, megaphoneElf);
                Quad("Megaphone", elfX + 0.15f * scale, ground + 0.32f * scale,
                    0.16f * scale, 0.09f * scale, new Color(0.94f, 0.75f, 0.38f), 9, megaphoneElf);
            }
            megaphoneElf.gameObject.SetActive(false);
        }

        void BuildWorkbench(float x, float ground, float scale)
        {
            workbench = new GameObject("Village Workbench").transform;
            workbench.SetParent(visualRoot, false);
            workbench.position = new Vector3(x, ground, 0);
            NativeSprite("Workbench Art", Resources.Load<Sprite>("VillageWorkbench"), workbench.position, scale, FireOrder, workbench);
        }

        void DrawWorkbench(Camera cam)
        {
            if (workbench == null) return;
            var center = cam.WorldToScreenPoint(workbench.position);
            float unit = cam.WorldToScreenPoint(workbench.position + Vector3.up * MaeulSpace.ArtScale).y - center.y;
            float floor = Screen.height - center.y;
            var hit = new Rect(center.x-unit*.42f, floor-unit*.56f, unit*.84f, unit*.56f);
            var label = new Rect(center.x-36f, floor-unit*.52f-23f, 72f, 23f);
            bool open = GUI.Button(label, "작업대", MaeulGui.Button);
            open |= GUI.Button(hit, new GUIContent("", "내 체크리스트 열기"), GUIStyle.none);
            if (!open) return;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (Team is ServerTeamLink online) OpenWorkBoard(online);
#else
            Say("작업대에서 내 할 일을 확인해요");
#endif
        }

        void BuildPlaza(float x, float ground, float scale)
        {
            plaza = new GameObject("Meeting Plaza").transform;
            plaza.SetParent(visualRoot, false);
            plaza.position = new Vector3(x, ground + 0.10f * scale, 0f);
            Color log = new Color(0.40f, 0.26f, 0.19f);
            Sprite logs = villageArt == null ? null : villageArt.village_campfire_off;
            if (logs == null)
            {
                Quad("Firewood", x, ground + 0.13f * scale, 0.48f * scale, 0.10f * scale, log, 3, plaza);
                Quad("Crossed Log", x, ground + 0.20f * scale, 0.34f * scale, 0.11f * scale,
                    new Color(0.55f, 0.35f, 0.24f), 4, plaza).transform.rotation = Quaternion.Euler(0f, 0f, 12f);
            }
            else NativeSprite("Firewood Art", logs, new Vector3(x, ground, 0f), scale, FireOrder, plaza);
            // 12/15 모닥불은 늘 맨 앞 (엘프들이 그 뒤에 모여 앉음)
            campfireArtwork = NativeSprite("Campfire Art", null, new Vector3(x, ground, 0f), scale, FireOrder + 1, plaza);
            campfireArtwork.enabled = false;
            flame = Quad("Flame", x, ground + 0.39f * scale, 0.26f * scale, 0.38f * scale,
                new Color(0.93f, 0.38f, 0.18f), FireOrder + 1, plaza).transform;
            flameCore = Quad("Flame Core", x, ground + 0.29f * scale, 0.14f * scale, 0.22f * scale,
                new Color(1f, 0.78f, 0.35f), FireOrder + 2, plaza).transform;
            flame.gameObject.SetActive(activeMeeting != null);
            flameCore.gameObject.SetActive(activeMeeting != null);
        }

        void UpdateMeetingPlaza()
        {
            if (plaza == null || Team == null) return;
            float clock = Time.realtimeSinceStartup;
            if (clock >= nextMeetingCheck)
            {
                nextMeetingCheck = clock + 1f;
                DateTime now = DateTime.Now;
                Schedule meeting = null;
                foreach (Schedule schedule in Team.Schedules)
                {
                    if (schedule.IsMeeting && schedule.StartAt <= now && now < schedule.EndAt &&
                        (meeting == null || schedule.StartAt < meeting.StartAt))
                        meeting = schedule;
                }
                // 12/15 회의 패널로 모인 사람 수 (정해 둔 회의가 없어도 이 사람들이 있으면 모닥불을 켬)
                int calling = 0;
                foreach (House house in houses.Values) if (MyMeeting.IsCalling(house.Member)) calling++;
                bool wasOpen = MeetingOpen;
                activeMeeting = meeting;
                callers = calling;
                if (!wasOpen && MeetingOpen) AutoUnfold();

                departingGuests.Clear();
                foreach (KeyValuePair<int, MeetingGuest> entry in meetingGuests)
                {
                    if (entry.Value.Moving) continue;
                    if (!houses.TryGetValue(entry.Key, out House home) ||
                        (!AtMeeting(home.Member) && !AtWorkbench(home.Member)) ||
                        entry.Value.AtWorkbench != AtWorkbench(home.Member)) departingGuests.Add(entry.Key);
                }
                foreach (int id in departingGuests)
                    StartCoroutine(WalkMeetingGuestHome(id, meetingGuests[id]));

                {
                    foreach (House house in houses.Values)
                    {
                        if ((!AtMeeting(house.Member) && !AtWorkbench(house.Member)) || meetingGuests.ContainsKey(house.Member.Id)) continue;
                        if (house.Member.IsMe) TryBringLocalMeetingElf(house.Member.Id);
                        else AddMeetingGuest(house, null);
                    }
                }
            }

            bool lit = MeetingOpen;
            int frame = Mathf.FloorToInt(clock * 8f) % 4;
            Sprite[] artFrames = villageArt == null ? null : villageArt.village_campfire_on;
            Sprite art = lit && artFrames != null && artFrames.Length > 0 ? artFrames[frame % artFrames.Length] : null;
            campfireArtwork.enabled = art != null;
            flame.gameObject.SetActive(lit && art == null);
            flameCore.gameObject.SetActive(lit && art == null);
            if (!lit) return;
            float scale = MaeulSpace.ArtScale;
            if (art != null)
            {
                campfireArtwork.sprite = art;
                return;
            }
            float rise = frame == 0 ? 0.30f : frame == 1 ? 0.43f : frame == 2 ? 0.35f : 0.39f;
            flame.localScale = new Vector3((0.30f - frame * 0.017f) * scale, rise * scale, 1f);
            flame.localPosition = new Vector3((frame - 1.5f) * 0.025f * scale, (0.10f + rise / 2f) * scale, 0f);
            flameCore.localScale = new Vector3(0.14f * scale, rise * 0.55f * scale, 1f);
        }

        /// <summary>12/15 정해 둔 회의(일정) 중이거나, 누군가 회의 패널을 띄워 둔 동안 = 모닥불이 켜짐</summary>
        bool MeetingOpen { get { return activeMeeting != null || callers > 0; } }
        int callers;

        /// <summary>모닥불에 앉을 사람: 일정 회의 중이면 "회의 중"인 사람 모두, 패널 회의만 있으면 패널을 띄운 사람만</summary>
        bool AtWorkbench(MemberState member) => member.WorkRoom && !AtMeeting(member);

        bool AtMeeting(MemberState member)
        {
            if (activeMeeting != null) return member.Online && member.Status == "meet";
            return MyMeeting.IsCalling(member);
        }

        void TryBringLocalMeetingElf(int memberId)
        {
            IDesktopElf elf = MaeulLinks.DesktopElf;
            if (plazaLocalPending || mailDeliveryInProgress || mailReadInProgress || parcelWalkRequested ||
                elf == null || !elf.IsFree) return;
            plazaLocalPending = true;
            elf.GoIntoVillage(() =>
            {
                if (this == null) return;
                plazaLocalPending = false;
                if (houses.TryGetValue(memberId, out House home) && (AtMeeting(home.Member) || AtWorkbench(home.Member)))
                    AddMeetingGuest(home, elf);
                else
                    elf.ComeBackToDesktop();
            });
        }

        void AddMeetingGuest(House home, IDesktopElf desktopElf)
        {
            float scale = MaeulSpace.ArtScale;
            Vector3 start = home.Root.position + Vector3.up * (0.08f * scale);
            MeetingGuest guest = new MeetingGuest { DesktopElf = desktopElf, AtWorkbench = AtWorkbench(home.Member) };
            guest.Walker = CreateWalkingElf("Meeting Elf " + home.Member.Name, home.Member, start, scale,
                meetingActors, out guest.LeftShoe, out guest.RightShoe);
            meetingGuests.Add(home.Member.Id, guest);
            // 12/15 새로 온 사람만 아무 자리에나 끼어든다 (앉아 있던 사람 순서는 그대로)
            huddle.Remove(home.Member.Id);
            huddle.Insert(UnityEngine.Random.Range(0, huddle.Count + 1), home.Member.Id);
            RelayoutHuddle();
            StartCoroutine(WalkMeetingGuestToSeat(home.Member.Id, guest, start, scale));
        }

        // ───────────── 12/15 모여앉기 자리 공식 (지연 ElfHuddle.cs와 같은 값, 단위 = 2배 그림 px) ─────────────
        //  · 가운데 기준 좌우 대칭, 옆 사람 간격 48 (9명부터 1명당 2씩 좁힘, 최소 36)
        //  · 모두 30 올려서 불 뒤로 + 가운데로 갈수록 한 칸에 8씩 더 (최대 24) → 반원
        //  · 왼쪽 자리만 좌우 뒤집기 (모자 방울이 바깥을 향함). 뒤에 앉은 사람부터 그림, 모닥불은 맨 앞
        const int FireOrder = 80;           // 모닥불·장작 (엘프보다 앞)
        const int HuddleBaseOrder = 20;     // 앉은 엘프 몸 = 20 + 순위 × 3 (옷 +1, 모자 +2)

        struct HuddleSlot { public int X, Y, Rank; public bool FlipX; }

        static int FloorDiv(int a, int b) { return (a - ((a % b) + b) % b) / b; }

        static HuddleSlot[] HuddleSlots(int n)
        {
            int space = n <= 8 ? 48 : Math.Max(36, 48 - 2 * (n - 8));
            HuddleSlot[] slots = new HuddleSlot[n];
            for (int i = 0; i < n; i++)
            {
                int c2 = 2 * i - (n - 1);                    // 가운데로부터 반 칸 단위 거리
                int x = FloorDiv(c2 * space, 2);
                x -= ((x % 2) + 2) % 2;
                int depth2 = (n - 1) - Math.Abs(c2);         // 가운데일수록 큼
                int y = 30 + Math.Min(24, depth2 * 8 / 2 / 2 * 2);
                slots[i] = new HuddleSlot { X = x, Y = y, FlipX = x < 0 };
            }
            List<int> order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => slots[a].Y != slots[b].Y ? slots[b].Y.CompareTo(slots[a].Y)
                                                          : Math.Abs(slots[b].X).CompareTo(Math.Abs(slots[a].X)));
            for (int r = 0; r < n; r++) slots[order[r]].Rank = r;
            return slots;
        }

        /// <summary>자리 → 월드 위치 (기준점 = 모닥불 아래 가운데)</summary>
        Vector3 HuddlePosition(HuddleSlot slot, bool working)
        {
            float scale = MaeulSpace.ArtScale;
            float ground = plaza.position.y - 0.10f * scale;
            return new Vector3((working ? workbench.position.x : plaza.position.x) + slot.X / 200f * scale, ground + slot.Y / 200f * scale, 0f);
        }

        bool TryHuddleSlot(int id, out HuddleSlot slot)
        {
            slot = default(HuddleSlot);
            if (!meetingGuests.TryGetValue(id, out var guest)) return false;
            var occupants = huddle.FindAll(person => meetingGuests[person].AtWorkbench == guest.AtWorkbench);
            int index = occupants.IndexOf(id);
            if (index < 0) return false;
            slot = HuddleSlots(occupants.Count)[index];
            return true;
        }

        void SeatGuest(MeetingGuest guest, HuddleSlot slot)
        {
            guest.Walker.position = HuddlePosition(slot, guest.AtWorkbench);
            ElfArtPlayer art = guest.Walker.GetComponentInChildren<ElfArtPlayer>(true);
            if (art != null)
            {
                string clip = guest.AtWorkbench ? "Work" : "Sit";
                if (!string.Equals(art.ClipName, clip, StringComparison.OrdinalIgnoreCase)) art.Play(clip);
                art.SetLook(true, slot.FlipX, 1f);
                art.SetSortingOrder(HuddleBaseOrder + slot.Rank * 3);
            }
            else guest.Walker.localScale = new Vector3(slot.FlipX ? -1f : 1f, 0.7f, 1f);
        }

        /// <summary>앉아 있는 사람들을 지금 인원에 맞는 자리로 (걷는 중인 사람은 도착하면 앉음)</summary>
        void RelayoutHuddle()
        {
            if (plaza == null) return;
            for (int i = 0; i < huddle.Count; i++)
                if (meetingGuests.TryGetValue(huddle[i], out MeetingGuest guest) && !guest.Moving && guest.Walker != null)
                    if (TryHuddleSlot(huddle[i], out var slot)) SeatGuest(guest, slot);
        }

        IEnumerator WalkMeetingGuestToSeat(int id, MeetingGuest guest, Vector3 start, float scale)
        {
            guest.Moving = true;
            plazaWalks++;
            try
            {
                HuddleSlot slot;
                Vector3 seat = TryHuddleSlot(id, out slot) ? HuddlePosition(slot, guest.AtWorkbench) : start;
                yield return WalkBetween(guest.Walker, guest.LeftShoe, guest.RightShoe, start, seat, scale);
            }
            finally
            {
                guest.Moving = false;
                plazaWalks--;
            }
            HuddleSlot now;
            if (guest.Walker != null && TryHuddleSlot(id, out now)) SeatGuest(guest, now);
        }

        IEnumerator WalkMeetingGuestHome(int id, MeetingGuest guest)
        {
            guest.Moving = true;
            plazaWalks++;
            // 12/15 자리에서 빠지고 남은 사람은 자리를 다시 맞춤. 걸어갈 때는 다시 보통 순서로
            huddle.Remove(id);
            RelayoutHuddle();
            ElfArtPlayer walkingArt = guest.Walker != null ? guest.Walker.GetComponentInChildren<ElfArtPlayer>(true) : null;
            if (walkingArt != null) walkingArt.SetSortingOrder(6);
            try
            {
                if (houses.TryGetValue(id, out House home))
                {
                    float scale = MaeulSpace.ArtScale;
                    Vector3 door = home.Root.position + Vector3.up * (0.08f * scale);
                    yield return WalkBetween(guest.Walker, guest.LeftShoe, guest.RightShoe, guest.Walker.position, door, scale, enteringHome: true);
                }
            }
            finally
            {
                plazaWalks--;
                if (guest.Walker != null)
                {
                    guest.Walker.gameObject.SetActive(false);
                    Destroy(guest.Walker.gameObject);
                }
                meetingGuests.Remove(id);
                guest.DesktopElf?.ComeBackToDesktop();
            }
        }

        void DrawMeetingPlaza(Camera camera)
        {
            if (plaza == null) return;
            Vector3 screen = camera.WorldToScreenPoint(plaza.position + Vector3.up * MaeulSpace.ArtScale);
            float y = Screen.height - screen.y;
            float k = MaeulGui.K;
            // 12/15 일정이 없어도 회의 패널로 모인 사람이 있으면 "회의 중 · n명"
            string calling = activeMeeting == null && callers > 0 ? "회의 중 · " + callers + "명" : null;
            // 12/15 회의 광장 시안: 마을 모닥불을 누르면 회의실(회의 패널)이 열림
            float artScale = MaeulSpace.ArtScale;
            Vector3 fireLow = camera.WorldToScreenPoint(plaza.position + new Vector3(-0.32f * artScale, -0.10f * artScale, 0f));
            Vector3 fireHigh = camera.WorldToScreenPoint(plaza.position + new Vector3(0.32f * artScale, 0.55f * artScale, 0f));
            Rect fireArea = Rect.MinMaxRect(fireLow.x, Screen.height - fireHigh.y, fireHigh.x, Screen.height - fireLow.y);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (Team is ServerTeamLink online)
            {
                if (panel == null && !openingPanel && FireClicked(fireArea)) TogglePanel(online);
                string label = openingPanel ? "회의실 여는 중…" : panel != null ? "회의 패널 닫기" : calling != null ? "회의 참여하기" : "회의 광장 열기";
                float panelY = activeMeeting == null ? y - 10f : y + 24f * MaeulGui.K;
                if (GUI.Button(new Rect(screen.x - 68f, panelY, 136f, 28f), label, MaeulGui.Button))
                    TogglePanel(online);
                if (activeMeeting == null)
                {
                    if (calling != null) DrawBoardSummary(calling, screen.x, y - 33f * k);
                    return;
                }
            }
#elif UNITY_EDITOR
            // 12/15 에디터 시험용: 회의 패널(윈도우 빌드에만 있음) 대신 "패널을 띄운 것처럼" 켜고 끄기
            if (Team is ServerTeamLink)
            {
                if (!MyMeeting.InCall && FireClicked(fireArea)) { MyMeeting.SetInCall(true); nextMeetingCheck = 0f; }
                string label = MyMeeting.InCall ? "회의 나가기 (에디터)" : "회의 참여 (에디터 시험)";
                float panelY = activeMeeting == null ? y - 10f : y + 24f * k;
                if (GUI.Button(new Rect(screen.x - 74f * k, panelY, 148f * k, 28f * k), label, MaeulPanel.NoFixed(MaeulGui.Button)))
                {
                    MyMeeting.SetInCall(!MyMeeting.InCall);
                    nextMeetingCheck = 0f;
                }
                if (activeMeeting == null)
                {
                    if (calling != null) DrawBoardSummary(calling, screen.x, y - 33f * k);
                    return;
                }
            }
#endif
            if (activeMeeting == null)
            {
                DrawBoardSummary(calling ?? "회의 광장", screen.x, y + 8f);
                return;
            }

            int minutes = Mathf.Max(1, Mathf.CeilToInt((float)(activeMeeting.EndAt - DateTime.Now).TotalMinutes));
            DrawBoardSummary("팀 회의 · 남은 " + minutes + "분", screen.x, y - 33f * k);

            // 12/15 [회의방 열기] (링크가 없으면 [회의방 링크 넣기] → 링크 창) + 나 혼자 [회의 나가기] / [다시 참여]
            string url = Team.MeetingUrl;
            bool hasUrl = !string.IsNullOrWhiteSpace(url);
            MemberState me = Team.GetMember(Team.MyId);
            bool left = MyMeeting.HasLeft(activeMeeting);
            bool attending = me != null && me.Status == StatusCode.Meet && !left;
            string first = hasUrl ? "회의방 열기" : "회의방 링크 넣기";
            string second = left ? "다시 참여" : attending ? "회의 나가기" : null;
            GUIStyle plain = MaeulPanel.NoFixed(MaeulGui.Button), green = MaeulPanel.NoFixed(MaeulGui.ButtonOn);
            float bh = 28f * k, gap = 6f * k;
            float w1 = Mathf.Max(96f * k, plain.CalcSize(new GUIContent(first)).x + 16f * k);
            float w2 = second == null ? 0f : Mathf.Max(84f * k, plain.CalcSize(new GUIContent(second)).x + 16f * k);
            float total = w1 + (second == null ? 0f : gap + w2);
            float x0 = Mathf.Round(Mathf.Clamp(screen.x - total / 2f, 6f * k, Mathf.Max(6f * k, Screen.width - total - 6f * k)));
            float by = Mathf.Round(y - 10f * k);
            if (GUI.Button(new Rect(x0, by, w1, bh), first, hasUrl ? green : plain))
            {
                if (hasUrl) Application.OpenURL(url);
                else OpenMeetingLink(BoardForm.None);
            }
            if (second != null && GUI.Button(new Rect(x0 + w1 + gap, by, w2, bh), second, plain))
            {
                if (left) { MyMeeting.Rejoin(); Say("회의에 다시 들어가요"); }
                else
                {
                    MyMeeting.Leave(activeMeeting);
                    LeaveCall();   // 회의 패널도 띄워 뒀으면 같이 닫음 (안 그러면 계속 "회의 중")
                    Say("회의에서 나왔어요 · 다시 들어가려면 [다시 참여]");
                }
                nextMeetingCheck = 0f;
            }
        }

        /// <summary>12/15 모닥불 누르기 (마우스를 올리면 "회의실 열기")</summary>
        bool FireClicked(Rect fireArea)
        {
            if (fireArea.Contains(Event.current.mousePosition))
            {
                Vector2 size = MaeulGui.Tag.CalcSize(new GUIContent("회의실 열기"));
                GUI.Label(new Rect(fireArea.center.x - size.x / 2f, fireArea.yMin - size.y - 2f * MaeulGui.K, size.x, size.y), "회의실 열기", MaeulGui.Tag);
            }
            return GUI.Button(fireArea, new GUIContent("", "회의실 열기"), GUIStyle.none);
        }

        /// <summary>12/15 회의 패널(통화)에서 나가기: 윈도우 빌드는 패널을 닫고, 에디터는 시험 표시만 끔</summary>
        void LeaveCall()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            StopPanel();
#else
            MyMeeting.SetInCall(false);
#endif
        }

        void UpdateDeadlineAlerts()
        {
            float now = Time.realtimeSinceStartup;
            bool shouting = now < deadlineShoutUntil;
            if (megaphoneElf != null && megaphoneElf.gameObject.activeSelf != shouting)
                megaphoneElf.gameObject.SetActive(shouting);
            if (!visible || shouting || now < nextDeadlineCheck || Team == null) return;

            nextDeadlineCheck = now + 1f;
            DateTime today = DateTime.Today;
            foreach (Schedule schedule in Team.Schedules)
            {
                if (schedule.Kind != "deadline") continue;
                int days = (schedule.StartAt.Date - today).Days;
                if (days != 3 && days != 1 && days != 0) continue;
                string key = $"BatangMaeul.Deadline.{Team.TeamName}.{schedule.Id}.{schedule.StartAt:yyyyMMdd}";
                string date = today.ToString("yyyyMMdd");
                if (PlayerPrefs.GetString(key) == date) continue;

                PlayerPrefs.SetString(key, date);
                PlayerPrefs.Save();
                deadlineShout = schedule.Title + " " + DeadlineLabel(days) + "!";
                deadlineShoutUntil = now + 4f;
                AutoUnfold();
                megaphoneElf.gameObject.SetActive(true);
                break;
            }
        }

        static string DeadlineLabel(int days)
        {
            return days == 0 ? "D-DAY" : $"D-{days}";
        }

        static int CompareNotices(Notice a, Notice b)
        {
            int newest = b.CreatedAt.CompareTo(a.CreatedAt);
            return newest != 0 ? newest : b.Id.CompareTo(a.Id);
        }

        Notice LatestNotice()
        {
            Notice latest = null;
            foreach (Notice notice in Team.Notices)
                if (latest == null || CompareNotices(notice, latest) < 0) latest = notice;
            return latest;
        }

        void Update()
        {
            UpdateSky();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            UpdatePanel();
#endif
            // 배달 중인 엘프가 사라지지 않도록 복귀한 뒤 새 작업 영역에 맞춘다.
            Rect bounds = CurrentBounds();
            float scale = MaeulSpace.ArtScale;
            if (!mailDeliveryInProgress && !mailReadInProgress && !parcelWalkRequested && activeMailWalks == 0 && plazaWalks == 0 &&
                (rosterDirty || bounds != drawnBounds || !Mathf.Approximately(scale, drawnScale)))
                Build(bounds, scale);
            if (visible && !folded) UpdateSnow(Time.unscaledDeltaTime);
            UpdateDeadlineAlerts();
            UpdateMeetingPlaza();
            if (visible && !folded) AnimateTimeDisplay();
            UpdateTabDrag();
        }

        // ── 접기 탭 옮기기: 탭을 누르고 양옆으로 끌면 옮겨지고, 그냥 눌렀다 떼면 접기/펼치기 ──
        bool tabPressed, tabMoved;
        float tabPressWorldX, tabStartCenterX;
        const float TabDragPx = 5f;

        /// <summary>OnGUI: 탭 위에서 왼쪽 버튼을 누르면 끌기 시작 (따라가는 건 Update에서 윈도우 마우스로)</summary>
        void HandleTabPress(Rect tab)
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !tab.Contains(e.mousePosition)) return;
            bool left, right;
            Vector2 world;
            if (!MaeulPointer.Read(out left, out right, out world)) return;
            tabPressed = true;
            tabMoved = false;
            tabPressWorldX = world.x;
            tabStartCenterX = FoldTab.CenterWorldX;
            e.Use();
        }

        void UpdateTabDrag()
        {
            if (!tabPressed) return;
            bool left, right;
            Vector2 world;
            if (!MaeulPointer.Read(out left, out right, out world)) { tabPressed = false; return; }
            float dx = world.x - tabPressWorldX;
            if (!tabMoved && Mathf.Abs(dx) * MaeulSpace.PPU > TabDragPx) tabMoved = true;
            if (tabMoved) FoldTab.MoveTo(tabStartCenterX + dx, !left);
            if (left) return;
            tabPressed = false;
            if (!tabMoved) SetFolded(!folded);     // 끌지 않고 눌렀다 뗌 → 접기/펼치기
        }

        void UpdateSnow(float deltaTime)
        {
            snowTime = Mathf.Repeat(snowTime + deltaTime, Mathf.PI * 2f);
            foreach (Snowflake flake in snowflakes)
            {
                flake.VerticalPosition = Mathf.Repeat(flake.VerticalPosition - flake.FallSpeed * deltaTime, 1f);
                float drift = Mathf.Sin(snowTime + flake.Phase) * 0.012f;
                float x = snowArea.x + Mathf.Repeat(flake.HorizontalPosition + drift, 1f) * snowArea.width;
                float y = snowArea.y + flake.VerticalPosition * snowArea.height;
                flake.Visual.position = new Vector3(x, y, 0f);
            }
        }

        SpriteRenderer Quad(string name, float x, float y, float w, float h, Color c, int order,
            Transform parent = null, Sprite asset = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : visualRoot, false);
            go.transform.position = new Vector3(x, y, 0f);
            go.transform.localScale = new Vector3(w, h, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = asset != null ? asset : white;
            sr.color = asset != null ? Color.white : c;
            sr.sortingOrder = order;
            if (asset != null)
            {
                Vector2 units = asset.bounds.size;
                go.transform.localScale = new Vector3(w / Mathf.Max(0.0001f, units.x),
                    h / Mathf.Max(0.0001f, units.y), 1f);
                Vector3 center = asset.bounds.center;
                go.transform.position -= Vector3.Scale(center, go.transform.localScale);
            }
            return sr;
        }

        void Refresh(House h)
        {
            // 12/15 창문 색: 상태마다 다른 색, 앱이 꺼진 사람은 검정
            StatusStyle st = StatusStyle.Get(h.Member.Status);
            h.Light.color = h.Member.Online ? st.Window : StatusStyle.OffWindow;
            h.Light.enabled = true;
            h.Flag.enabled = Team.UnreadCount(h.Member.Id) > 0;
            if (h.FlagDown != null) h.FlagDown.enabled = !h.Flag.enabled;
            h.Box.enabled = CountWaitingParcels(h.Member.Id) > 0;
            if (h.Roof != null) h.Roof.color = h.Member.HatColor;
        }

        void Say(string text) { message = text; messageUntil = Time.realtimeSinceStartup + 4f; Debug.Log("[마을] " + text); }

        void BuildStatusIcons()
        {
            // #은 아이콘, .은 투명 배경이다. 위쪽 줄부터 읽는다.
            statusIcons.Add("work", MakeStatusIcon("Laptop",
                "..........", ".########.", ".#......#.", ".#......#.", ".#......#.",
                ".#......#.", ".########.", "##########", ".########.", ".........."));
            statusIcons.Add("read", MakeStatusIcon("Book",
                "..........", "####..####", "#...##...#", "#....#...#", "#.##.#.#.#",
                "#....#...#", "#.##.#.#.#", "#...##...#", "####..####", ".........."));
            statusIcons.Add("offline", MakeStatusIcon("Pencil",
                "......##..", ".....####.", "....##.###", "...##.###.", "..##.###..",
                ".##.###...", ".#.###....", ".####.....", ".##.......", ".........."));
            statusIcons.Add("meet", MakeStatusIcon("Chat",
                "..........", ".########.", "##......##", "#.......##", "#.#.#.#.##",
                "#.......##", "#########.", "..###.....", "..##......", ".........."));
            statusIcons.Add("rest", MakeStatusIcon("Mug",
                "...#.#....", "..#.#.....", "..........", ".######...", ".#....###.",
                ".#....#.#.", ".#....###.", "..####....", "..........", "########.."));
            statusIcons.Add("away", MakeStatusIcon("Empty Chair",
                "..#####...", "..#...#...", "..#...#...", "..#...#...", "..#####...",
                ".#######..", ".#.....#..", ".#.....#..", ".##...##..", ".........."));
        }

        static Texture2D MakeStatusIcon(string name, params string[] rows)
        {
            return MakePixelTexture(name, new Color32(247, 236, 207, 255), rows);
        }

        static Texture2D MakePixelTexture(string name, Color32 foreground, params string[] rows)
        {
            int width = rows[0].Length;
            int height = rows.Length;
            Color32[] pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    if (rows[row][column] == '#')
                        pixels[(height - 1 - row) * width + column] = foreground;
                }
            }

            Texture2D icon = new Texture2D(width, height, TextureFormat.RGBA32, false);
            icon.name = name;
            icon.filterMode = FilterMode.Point;
            icon.wrapMode = TextureWrapMode.Clamp;
            icon.SetPixels32(pixels);
            icon.Apply(false, true);
            return icon;
        }

        GUIStyle foldArrowStyle;

        void DrawFoldTab(Rect tab)
        {
            // 12/11 채영 UI 2차 그림: 펼침 = 탭 안 ▼, 접힘 = 탭 안 팀원 불빛 점 5개 + 탭 위 4px ▲
            if (MaeulGui.FoldTabTex != null)
            {
                DrawFoldTabArt(tab);
                return;
            }

            if (!folded)
            {
                GUI.Label(tab, "▼ 마을 접기", MaeulGui.Button);
                HandleTabPress(tab);
                return;
            }

            GUI.Label(tab, GUIContent.none, MaeulGui.Button);
            HandleTabPress(tab);
            if (foldedLight == null) return;

            const int slots = 5;
            const float spacing = 7f;
            const float arrowSize = 12f;
            float diameter = Mathf.Clamp(10f * MaeulSpace.ArtScale, 10f, 14f);
            float groupWidth = arrowSize + spacing + slots * diameter + (slots - 1) * spacing;
            float startX = tab.center.x - groupWidth / 2f;
            float dotY = tab.center.y - diameter / 2f;

            // 점 앞의 작은 ▲ : 눌러서 펼칠 수 있다는 표시
            Rect arrow = new Rect(startX, tab.center.y - arrowSize / 2f, arrowSize, arrowSize);
            if (foldArrowStyle == null)
            {
                foldArrowStyle = new GUIStyle(MaeulGui.Label) { fontSize = 10, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                foldArrowStyle.padding = new RectOffset(0, 0, 0, 0);
                foldArrowStyle.normal.textColor = MaeulGui.Button.normal.textColor;
            }
            GUI.Label(arrow, "▲", foldArrowStyle);
            startX += arrowSize + spacing;
            IReadOnlyList<MemberState> members = Team.Members;
            Color originalColor = GUI.color;
            Color unlitColor = new Color(0.37f, 0.41f, 0.50f);
            for (int index = 0; index < slots; index++)
            {
                Color lightColor = unlitColor;
                if (index < members.Count)
                {
                    StatusStyle status = StatusStyle.Get(members[index].Status);
                    if (members[index].Online && status.HasLight) lightColor = status.Light;
                }
                GUI.color = originalColor * lightColor;
                GUI.DrawTexture(new Rect(startX + index * (diameter + spacing), dotY, diameter, diameter), foldedLight);
            }
            GUI.color = originalColor;
        }

        void DrawFoldTabArt(Rect tab)
        {
            // 12/13: 탭 그림 1px = 화면 ts px (화면 크기 기준 ArtScale, 1920×1080 보통이면 1.25 → 100×30)
            GUI.DrawTexture(tab, MaeulGui.FoldTabTex);
            float K = tab.height / Mathf.Max(1f, MaeulGui.FoldTabTex.height);
            float midY = tab.y + 14f * K;                     // 눈 덮개 아래 나무판 가운데 (화살표)
            if (!folded)
            {
                Texture2D down = MaeulGui.ArrowDown;
                if (down != null)
                {
                    float w = Mathf.Round(down.width * K), h = Mathf.Round(down.height * K);
                    GUI.DrawTexture(new Rect(Mathf.Round(tab.center.x - w / 2f), Mathf.Round(midY - h / 2f), w, h), down);
                }
                HandleTabPress(tab);
                return;
            }

            Texture2D up = MaeulGui.ArrowUp;
            if (up != null)
            {
                float w = Mathf.Round(up.width * K), h = Mathf.Round(up.height * K);
                GUI.DrawTexture(new Rect(Mathf.Round(tab.center.x - w / 2f), Mathf.Round(tab.y - 6f * K - h), w, h), up);
            }

            // 팀원 불빛 점 5개: 흰 점(ui_status_dot)에 팀원 색(12/13 꾸미기에서 고른 색)을 입힘, 불이 꺼져 있으면(자리 비움·오프라인) 회색
            Texture2D dot = MaeulGui.StatusDot != null ? MaeulGui.StatusDot : foldedLight;
            if (dot != null)
            {
                const int slots = 5;
                float size = Mathf.Round((MaeulGui.StatusDot != null ? dot.width : 12f) * K);
                float pitch = size + Mathf.Max(1f, Mathf.Round(1f * K));
                float startX = Mathf.Round(tab.center.x - pitch * (slots - 1) / 2f - size / 2f);
                float y = Mathf.Round(midY + 1f * K - size / 2f);   // 점은 1px 아래 (눈 덮개에 안 걸리게)
                IReadOnlyList<MemberState> members = Team.Members;
                Color originalColor = GUI.color;
                Color unlit = new Color(0.62f, 0.64f, 0.70f, 1f);
                for (int index = 0; index < slots; index++)
                {
                    Color light = unlit;
                    if (index < members.Count)
                    {
                        StatusStyle status = StatusStyle.Get(members[index].Status);
                        if (members[index].Online && status.HasLight) light = members[index].HatColor;
                    }
                    GUI.color = originalColor * light;
                    GUI.DrawTexture(new Rect(startX + index * pitch, y, size, size), dot);
                }
                GUI.color = originalColor;
            }
            HandleTabPress(tab);
        }

        void ReadOldestMail(House ownHouse)
        {
            if (mailReadInProgress) return;

            Mail oldest = null;
            foreach (Mail mail in Team.MyMailbox)
            {
                if (mail == null || mail.IsRead) continue;
                if (oldest == null || mail.SentAt < oldest.SentAt ||
                    (mail.SentAt == oldest.SentAt && mail.Id < oldest.Id))
                    oldest = mail;
            }
            if (oldest == null) return;

            mailReadInProgress = true;
            IDesktopElf elf = MaeulLinks.DesktopElf;
            if (elf == null || !elf.IsFree || mailDeliveryInProgress || plazaLocalPending || parcelWalkRequested)
            {
                StartCoroutine(ReadWhileElfIsBusy(oldest));
                return;
            }

            elf.GoIntoVillage(() =>
            {
                if (this == null) return;
                AutoUnfold();
                StartCoroutine(WalkMailRoute(ownHouse, ownHouse, oldest.Kind, null, () =>
                {
                    mailReadInProgress = false;
                    elf.ComeBackToDesktop();
                }, oldest));
            });
        }

        IEnumerator ReadWhileElfIsBusy(Mail mail)
        {
            try
            {
                yield return ShowAndReadMail(mail);
            }
            finally
            {
                mailReadInProgress = false;
            }
        }

        IEnumerator ShowAndReadMail(Mail mail)
        {
            ITeamLink team = Team;
            ShowMailBubble(mail);
            // 12/15 글이 길면 더 오래 (3~12초). 말풍선을 누르면 바로 닫힘
            while (mailReadingText != null && Time.realtimeSinceStartup < mailReadingUntil) yield return null;
            mailReadingText = null;
            if (!mail.IsRead) team.MarkMailRead(mail.Id);
            rereadIndex = 0;
        }

        void ShowMailBubble(Mail mail)
        {
            string sender = Team.GetMember(mail.FromId)?.Name ?? "팀원";
            mailReadingText = $"“{mail.Text}” · {sender}";
            int length = mail.Text != null ? mail.Text.Length : 0;
            mailReadingUntil = Time.realtimeSinceStartup + Mathf.Clamp(3f + length * 0.08f, 3f, 12f);
        }

        // 12/15 쪽지 다시 보기: 안 읽은 쪽지가 없을 때 내 집을 누르면 최근 쪽지부터 하나씩 다시 띄움
        int rereadIndex;

        Mail RereadMail()
        {
            List<Mail> read = new List<Mail>();
            foreach (Mail mail in Team.MyMailbox) if (mail != null && mail.IsRead) read.Add(mail);
            if (read.Count == 0) return null;
            read.Sort((a, b) => b.SentAt != a.SentAt ? b.SentAt.CompareTo(a.SentAt) : b.Id.CompareTo(a.Id));
            Mail pick = read[rereadIndex % read.Count];
            rereadIndex = (rereadIndex + 1) % read.Count;
            return pick;
        }

        /// <summary>읽는 쪽지 말풍선. 게시판·쪽지 창이 열려 있어도 보이게 맨 마지막에 그림 (12/15)</summary>
        void DrawMailReading(Camera camera)
        {
            if (mailReadingText == null || Time.realtimeSinceStartup >= mailReadingUntil) return;
            if (!houses.TryGetValue(Team.MyId, out House ownHouse)) return;
            Vector3 flag = camera.WorldToScreenPoint(ownHouse.MailboxClickAnchor);
            float x = flag.x;
            float y = Screen.height - flag.y;
            if (mailReadingStyle == null)
                mailReadingStyle = new GUIStyle(MaeulGui.Bubble) { wordWrap = true };
            GUIContent text = new GUIContent(mailReadingText);
            float maxWidth = Mathf.Min(360f * MaeulGui.K, Screen.width - 16f);
            if (maxWidth <= 0f) return;
            float width = Mathf.Min(maxWidth, Mathf.Max(88f, mailReadingStyle.CalcSize(text).x));
            float height = mailReadingStyle.CalcHeight(text, width);
            float bubbleX = Mathf.Clamp(x - width / 2f, 8f, Screen.width - width - 8f);
            Rect bubble = new Rect(bubbleX, Mathf.Max(4f, y - height - 50f), width, height);
            GUI.Label(bubble, text, mailReadingStyle);
            if (GUI.Button(bubble, new GUIContent("", "눌러서 닫기"), GUIStyle.none)) mailReadingUntil = 0f;
        }

        void DrawOwnMailbox(Camera camera)
        {
            if (!houses.TryGetValue(Team.MyId, out House ownHouse)) return;
            Vector3 flag = camera.WorldToScreenPoint(ownHouse.MailboxClickAnchor);
            float x = flag.x;
            float y = Screen.height - flag.y;
            if (ownHouse.Flag.enabled && !mailReadInProgress)
            {
                Rect house = HouseScreenRect(camera, ownHouse);
                Rect mailboxArea = Rect.MinMaxRect(Mathf.Min(house.xMin, x - 9f),
                    Mathf.Min(house.yMin, y - 10f), Mathf.Max(house.xMax, x + 9f),
                    Mathf.Max(house.yMax, y + 10f));
                if (GUI.Button(mailboxArea, new GUIContent("", "내 우편함 읽기"), GUIStyle.none))
                    ReadOldestMail(ownHouse);
                GUI.Label(new Rect(house.center.x - 18f, house.center.y - 8f, 36f, 18f), "읽기", MaeulGui.Tag);
            }
            else if (!ownHouse.Flag.enabled && !mailReadInProgress)
            {
                // 12/15 다 읽었으면: 내 집을 누르면 지난 쪽지를 최근 것부터 다시 보기 (마우스를 올리면 안내)
                Rect house = HouseScreenRect(camera, ownHouse);
                bool hasRead = false;
                foreach (Mail mail in Team.MyMailbox) if (mail != null && mail.IsRead) { hasRead = true; break; }
                if (hasRead)
                {
                    if (house.Contains(Event.current.mousePosition))
                    {
                        Vector2 size = MaeulGui.Tag.CalcSize(new GUIContent("쪽지 다시 보기"));
                        GUI.Label(new Rect(house.center.x - size.x / 2f, house.center.y - 8f * MaeulGui.K, size.x, size.y), "쪽지 다시 보기", MaeulGui.Tag);
                    }
                    if (GUI.Button(house, new GUIContent("", "쪽지 다시 보기"), GUIStyle.none))
                    {
                        Mail again = RereadMail();
                        if (again != null) ShowMailBubble(again);
                    }
                }
            }
        }

        static Rect HouseScreenRect(Camera camera, House house)
        {
            float scale = MaeulSpace.ArtScale;
            Vector3 bottomLeft = camera.WorldToScreenPoint(house.Root.position + new Vector3(-0.42f * scale, 0f, 0f));
            Vector3 topRight = camera.WorldToScreenPoint(house.Root.position + new Vector3(0.42f * scale, house.RoofHeight, 0f));
            return Rect.MinMaxRect(bottomLeft.x, Screen.height - topRight.y, topRight.x,
                Screen.height - bottomLeft.y);
        }

        void OpenMailComposer(int recipientId, string kind)
        {
            mailDraft = new MailDraft { RecipientId = recipientId, Kind = "note" };   // 12/13 엽서 없앰 → 늘 쪽지
            focusMailInput = true;
            SyncMailIme();
        }

        void CloseMailComposer()
        {
            mailDraft = null;
            GUI.FocusControl(null);
            SyncMailIme();
        }

        void SyncMailIme()
        {
            bool editing = mailDraft != null || (boardOpen && boardForm != BoardForm.None);
            bool needsIme = editing && visible && !folded && pendingDrop == null;
            if (mailImeActive == needsIme) return;
            Input.imeCompositionMode = needsIme ? IMECompositionMode.On : IMECompositionMode.Auto;
            mailImeActive = needsIme;
            if (needsIme) focusMailInput = true;
        }

        void DrawHouseLabels(Camera camera)
        {
            Notice latest = LatestNotice();
            bool showMeetingLetter = Time.realtimeSinceStartup < meetingLettersUntil;
            // 12/16 이름이 자리보다 길어 줄였을 때, 마우스를 올리면 전체 이름을 맨 위에 (이웃 집 칸에 잘리지 않게 루프 뒤에 그림)
            string hoverName = null;
            Rect hoverAt = default(Rect);
            // 12/16 이름표·상태 칸 높이를 실제 그려지는 높이로 맞추고 사이를 띄움 (크게 했을 때 겹치던 것)
            float tagH = Mathf.Max(MaeulGui.Tag.fixedHeight, MaeulGui.Tag.CalcSize(new GUIContent("가")).y);
            float tagGap = 2f * MaeulGui.K;
            foreach (House house in houses.Values)
            {
                Vector3 roof = camera.WorldToScreenPoint(house.Root.position +
                    Vector3.up * (house.RoofHeight - 0.025f * MaeulSpace.ArtScale));
                float leftEdge = 0f;
                float rightEdge = Screen.width;
                foreach (House neighbor in houses.Values)
                {
                    float neighborX = camera.WorldToScreenPoint(neighbor.Root.position).x;
                    float midpoint = (roof.x + neighborX) / 2f;
                    if (neighborX < roof.x) leftEdge = Mathf.Max(leftEdge, midpoint);
                    if (neighborX > roof.x) rightEdge = Mathf.Min(rightEdge, midpoint);
                }

                const float gap = 4f;
                float width = rightEdge - leftEdge - gap;
                if (width <= 0f) continue;
                leftEdge += gap / 2f;
                float centerX = roof.x - leftEdge;
                float bottom = Screen.height - roof.y;
                string status = house.Member.Status;
                // 12/15 앱이 꺼진 사람은 상태 대신 "꺼짐"만 (아이콘 없이)
                string statusText = house.Member.Online ? StatusStyle.Get(status).Label : StatusStyle.OffLabel;
                // 12/16 자리가 넉넉하면 아이디 전체, 모자랄 때만 줄이고 "…" (마우스를 올리면 전체)
                if (!string.IsNullOrEmpty(house.Member.WorkTitle))
                {
                    var elapsed = house.Member.WorkSince.HasValue ? DateTime.Now - house.Member.WorkSince.Value.ToLocalTime() : TimeSpan.Zero;
                    var label = string.IsNullOrEmpty(house.Member.WorkHelp) ? house.Member.WorkTitle : "도움 필요 · " + house.Member.WorkHelp;
                    statusText = MaeulPanel.Fit(label + " · " + Mathf.Max(0, (int)elapsed.TotalMinutes) + "분", MaeulGui.Tag, Mathf.Max(32f, width - 20f));
                }
                string suffix = house.Member.IsMe ? "(나)" : "";
                string fullName = (house.Member.Name ?? "") + suffix;
                string name = fullName;
                if (MaeulGui.Tag.CalcSize(new GUIContent(fullName)).x > width)
                {
                    float suffixW = suffix.Length > 0 ? MaeulGui.Tag.CalcSize(new GUIContent(suffix)).x - MaeulGui.Tag.padding.horizontal : 0f;
                    name = MaeulPanel.Fit(house.Member.Name ?? "", MaeulGui.Tag, Mathf.Max(24f * MaeulGui.K, width - suffixW)) + suffix;
                }
                Vector2 nameSize = MaeulGui.Tag.CalcSize(new GUIContent(name));
                Vector2 statusSize = MaeulGui.Tag.CalcSize(new GUIContent(statusText));
                nameSize.y = statusSize.y = tagH;

                GUI.BeginGroup(new Rect(leftEdge, 0f, width, Screen.height));
                try
                {
                    float statusTop = bottom - statusSize.y;
                    float nameTop = statusTop - tagGap - nameSize.y;
                    DrawCenteredTag(name, nameSize, centerX, nameTop, width, MaeulGui.Tag);
                    if (name != fullName)
                    {
                        float nameX = Mathf.Clamp(centerX - nameSize.x / 2f, 0f, Mathf.Max(0f, width - nameSize.x));
                        Rect tagRect = new Rect(nameX, nameTop, nameSize.x, nameSize.y);
                        if (tagRect.Contains(Event.current.mousePosition) || HouseScreenRect(camera, house).Contains(Event.current.mousePosition + new Vector2(leftEdge, 0f)))
                        {
                            hoverName = fullName;
                            hoverAt = new Rect(leftEdge + centerX, nameTop, 0f, nameSize.y);
                        }
                    }
                    float cs = MaeulGui.IconCheck != null ? MaeulGui.IconCheck.width : 12f;
                    float iconStart = Mathf.Clamp(centerX + 16f, 0f, Mathf.Max(0f, width - cs - 16f));
                    float letterX = iconStart;
                    if (latest != null && latest.CheckedBy.Contains(house.Member.Id))
                    {
                        letterX = iconStart + cs + 2f;
                        // 12/13: 공지 확인 체크는 짙은 외곽선 판(ui_icon_check, 20×20)
                        Texture2D check = MaeulGui.IconCheck != null ? MaeulGui.IconCheck :
                            villageArt != null && villageArt.icon_check != null ? villageArt.icon_check : checkedNoticeIcon;
                        GUI.DrawTexture(new Rect(iconStart, bottom + 3f, cs, cs), check);
                    }
                    if (showMeetingLetter)
                        GUI.DrawTexture(new Rect(letterX, bottom + 5f, 12f, 10f), meetingLetterIcon);

                    Texture2D icon = villageArt == null || !house.Member.Online ? null : villageArt.StatusIcon(status);
                    if (house.Member.Online && (icon != null || statusIcons.TryGetValue(status ?? string.Empty, out icon)))
                    {
                        const float iconGap = 4f;
                        float iconSize = Mathf.Min(width, Mathf.Max(14f, statusSize.y - 3f));
                        float pairWidth = iconSize + iconGap + statusSize.x;
                        float pairStart = Mathf.Clamp(centerX - pairWidth / 2f, 0f,
                            Mathf.Max(0f, width - pairWidth));
                        GUI.DrawTexture(new Rect(pairStart, statusTop + (statusSize.y - iconSize) / 2f,
                            iconSize, iconSize), icon);
                        GUI.Label(new Rect(pairStart + iconSize + iconGap, statusTop, statusSize.x, statusSize.y),
                            statusText, MaeulGui.Tag);
                    }
                    else
                    {
                        DrawCenteredTag(statusText, statusSize, centerX, statusTop, width, MaeulGui.Tag);
                    }

                    bool hasOffComputerTimer = status == "read" || status == "offline" ||
                        (status == "meet" && activeMeeting == null);
                    if (house.Member.Online && hasOffComputerTimer &&
                        countdowns.TryGetValue(house.Member.Id, out DateTime? until) && until.HasValue)
                    {
                        double minutes = Math.Ceiling((until.Value - DateTime.Now).TotalMinutes);
                        if (minutes > 0)
                        {
                            string timer = $"남은 {minutes}분";
                            string timerWithStatus = statusText + " · " + timer;
                            Vector2 timerSize = MaeulGui.Bubble.CalcSize(new GUIContent(timerWithStatus));
                            if (timerSize.x <= width) timer = timerWithStatus;
                            else timerSize = MaeulGui.Bubble.CalcSize(new GUIContent(timer));
                            DrawCenteredTag(timer, timerSize, centerX, nameTop - timerSize.y - 3f,
                                width, MaeulGui.Bubble);
                        }
                    }
                }
                finally
                {
                    GUI.EndGroup();
                }
            }

            if (hoverName != null)
            {
                Vector2 full = MaeulGui.Tag.CalcSize(new GUIContent(hoverName));
                full.y = tagH;
                DrawCenteredTag(hoverName, full, hoverAt.x, hoverAt.y, Screen.width, MaeulGui.Tag);
            }
        }

        static void DrawCenteredTag(string text, Vector2 size, float centerX, float y, float width, GUIStyle style)
        {
            float startX = Mathf.Clamp(centerX - size.x / 2f, 0f, Mathf.Max(0f, width - size.x));
            GUI.Label(new Rect(startX, y, size.x, size.y), text, style);
        }

        void DrawBoardMarker(Camera camera)
        {
            if (board == null) return;
            bool artBoard = villageArt != null && villageArt.village_board != null;
            float labelHeight = artBoard ? 0.96f : 0.68f;
            Vector3 screen = camera.WorldToScreenPoint(board.position + Vector3.up * (labelHeight * MaeulSpace.ArtScale));
            float y = Screen.height - screen.y;
            bool open = GUI.Button(new Rect(screen.x - 48f, y - 12f, 96f, 28f), "팀 게시판", MaeulGui.Button);
            if (artBoard)
                open |= GUI.Button(BoardArtArea(camera, 0f, 36f, 176f, 152f), GUIContent.none, GUIStyle.none);
            if (open)
            {
                boardOpen = true;
                SetBoardForm(BoardForm.None);
            }

            Schedule deadline = null;
            Schedule meeting = null;
            foreach (Schedule schedule in Team.Schedules)
            {
                if (schedule.Kind == "deadline" && schedule.StartAt.Date >= DateTime.Today &&
                    (deadline == null || schedule.StartAt < deadline.StartAt))
                    deadline = schedule;
                if (schedule.IsMeeting && schedule.EndAt > DateTime.Now &&
                    (meeting == null || schedule.StartAt < meeting.StartAt))
                    meeting = schedule;
            }
            if (artBoard)
            {
                Notice notice = LatestNotice();
                if (notice != null) DrawBoardInk(camera, notice.Text, 24f, 48f, 108f, 128f);
                if (deadline != null)
                    DrawBoardInk(camera, DeadlineLabel((deadline.StartAt.Date - DateTime.Today).Days), 116f, 48f, 152f, 84f);
                if (meeting != null)
                    DrawBoardInk(camera, meeting.StartAt.ToString("HH:mm"), 116f, 92f, 152f, 128f);
            }
            if (deadline != null)
                DrawBoardSummary(deadline.Title + " " + DeadlineLabel((deadline.StartAt.Date - DateTime.Today).Days),
                    screen.x, y - 34f);
            if (meeting != null)
                DrawBoardSummary("회의 " + meeting.StartAt.ToString("M/d HH:mm"), screen.x, y - 54f);
            if (Time.realtimeSinceStartup < deadlineShoutUntil)
            {
                Vector2 size = MaeulGui.Bubble.CalcSize(new GUIContent(deadlineShout));
                DrawCenteredTag(deadlineShout, size, screen.x, y - 80f, Screen.width, MaeulGui.Bubble);
            }
        }

        static void DrawBoardSummary(string summary, float centerX, float y)
        {
            Vector2 size = MaeulGui.Tag.CalcSize(new GUIContent(summary));
            size.x = Mathf.Min(185f, size.x);
            DrawCenteredTag(summary, size, centerX, y, Screen.width, MaeulGui.Tag);
        }

        // ───────────── 이름표·접기 탭·받는 사람 고르기 (임시 IMGUI) ─────────────
        void OnGUI()
        {
            Camera cam = Camera.main;
            if (cam == null || Team == null) return;
            if (!visible) return;   // SetVisible(false)(전체 화면 앱)면 접기 탭·말풍선·받는 사람 고르기까지 전부 숨김
            MaeulGui.Ensure();

            if (!folded) DrawHouseLabels(cam);
            if (!folded) DrawTimeDisplay(cam);

            // 접기 탭: 펼치면 띠 윗면(천장) 위 가운데, 접으면 작업 표시줄 바로 위 (자리는 Shared/FoldTab이 정함 → 바탕화면 엘프가 장애물로 보고 뛰어넘음)
            Vector3 g = cam.WorldToScreenPoint(new Vector3(MaeulSpace.ToWorldX(MaeulSpace.WorkArea.CenterX), MaeulSpace.GroundY, 0f));
            DrawFoldTab(FoldTab.Gui(cam, folded, TopY));

            if (Time.realtimeSinceStartup < messageUntil)
            {
                Vector2 ms = MaeulGui.Bubble.CalcSize(new GUIContent(message));
                GUI.Label(new Rect(g.x - ms.x / 2f, Screen.height - g.y - 70f - ms.y, ms.x, ms.y), message, MaeulGui.Bubble);
            }

            if (pendingDrop != null) DrawParcelPicker(cam, g);

            if (!folded && pendingDrop == null)
            {
                if (mailDraft != null || boardOpen)
                {
                    // 12/15 게시판·쪽지 창은 화면이 넉넉하면 1.5배·2배로 (MaeulPanel.BeginScaled)
                    Matrix4x4 old = MaeulPanel.BeginScaled(mailDraft != null ? "mail" : "board");   // 12/15 머리 줄을 끌어 옮길 수 있음
                    try
                    {
                        if (mailDraft != null) DrawMailComposer(cam);
                        else DrawBoardWindow(cam);
                    }
                    finally { MaeulPanel.EndScaled(old); }
                }
                else
                {
                    DrawHouseClicks(cam);
                    DrawOwnMailbox(cam);
                    DrawParcelBoxes(cam);
                    DrawWorkbench(cam);
                    DrawBoardMarker(cam);
                    DrawMeetingPlaza(cam);
                }
            }
            // 12/15 읽는 쪽지는 게시판·쪽지 창이 열려 있어도 보이게 맨 위에
            if (!folded) DrawMailReading(cam);
        }
    }
}
