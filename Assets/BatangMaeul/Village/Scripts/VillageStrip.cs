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

        float StripHeight { get { return stripHeightPx * MaeulSpace.UiScale / MaeulSpace.PPU; } }
        ITeamLink Team { get { return MaeulLinks.Team; } }

        class House
        {
            public MemberState Member;
            public Transform Root;
            public SpriteRenderer Light, Flag, FlagDown, Box;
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
            public int Seat;
            public bool Moving;
        }

        enum BoardForm { None, Notice, Deadline, Meeting }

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
        int? mailMenuRecipient;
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
        Vector2 boardScroll;
        DateTime boardDate;
        string meetingMinutes = "30";
        string meetingTime = "20:00";
        string meetingEndTime = "20:30";
        bool meetingByEndTime;
        int meetingEndDayOffset;
        DateTime meetingWeek;
        Vector2 meetingFormScroll;
        GUIStyle meetingPrimary, meetingChoice, meetingChip, meetingInput, meetingHeading, meetingLabel;
        Texture2D meetingPrimaryBackground, meetingChoiceBackground, meetingSurface, meetingField;
        float nextDeadlineCheck, deadlineShoutUntil, meetingLettersUntil;
        string deadlineShout;
        Texture2D checkedNoticeIcon, meetingLetterIcon;
        GUIStyle boardTextStyle;
        readonly HashSet<int> announcedMeetings = new HashSet<int>();
        readonly Dictionary<int, MeetingGuest> meetingGuests = new Dictionary<int, MeetingGuest>();
        readonly List<int> departingGuests = new List<int>();
        static readonly float[] seatOffsets = { -1.20f, -0.60f, 0f, 0.60f, 1.20f };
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
            Build(CurrentBounds(), MaeulSpace.UiScale);
            foreach (Schedule schedule in Team.Schedules)
                if (schedule.IsMeeting) announcedMeetings.Add(schedule.Id);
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
            if (mailImeActive) Input.imeCompositionMode = IMECompositionMode.Auto;
            foreach (Texture2D icon in statusIcons.Values) Destroy(icon);
            if (foldedLight != null) Destroy(foldedLight);
            if (checkedNoticeIcon != null) Destroy(checkedNoticeIcon);
            if (meetingLetterIcon != null) Destroy(meetingLetterIcon);
            if (meetingPrimaryBackground != null) Destroy(meetingPrimaryBackground);
            if (meetingChoiceBackground != null) Destroy(meetingChoiceBackground);
            if (meetingSurface != null) Destroy(meetingSurface);
            if (meetingField != null) Destroy(meetingField);
            DisposeDeliveryFeatures();
            DisposeVillageElfArt();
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
            Refresh(house);
        }
        void OnMailboxChanged(int memberId) { House h; if (houses.TryGetValue(memberId, out h)) Refresh(h); }
        void OnParcelChanged(Parcel p) { HandleParcelChange(p); }

        void OnMailArrived(Mail m)
        {
            AutoUnfold();
            string item = m.Kind == "card" ? "엽서" : "쪽지";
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

        void OnNoticeChanged(Notice n)
        {
            Say("공지 확인 " + n.CheckedBy.Count + "/" + Team.Members.Count + ": " + n.Text);
            AutoUnfold();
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
                pickNames.Add(m.Name);
            }
            if (pickIds.Count == 0) { pendingDrop = null; Say("보낼 팀원이 없어요"); return; }

            Vector2 tip;
            if (MaeulLinks.ElfHead == null || !MaeulLinks.ElfHead(out tip))
            {
                tip = new Vector2(g.x, Screen.height - g.y - 110f * MaeulSpace.UiScale);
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
            float scale = MaeulSpace.UiScale;
            Vector3 start = sender.Root.position + Vector3.up * (0.05f * scale);
            Vector3 deliverySpot = carryingParcel ? recipient.BoxClickAnchor : recipient.MailboxClickAnchor;
            Vector3 destination = new Vector3(deliverySpot.x, start.y, start.z);
            Transform walker = CreateWalkingElf(carryingParcel ? "Parcel Delivery Elf" : "Mail Delivery Elf",
                sender.Member, start, scale, visualRoot, out Transform leftShoe, out Transform rightShoe);
            bool isCard = kind == "card";
            Color paperColor = carryingParcel ? new Color(0.78f, 0.45f, 0.25f) :
                (isCard ? new Color(1f, 0.63f, 0.69f) : new Color(1f, 0.95f, 0.78f));
            string itemKind = carryingParcel ? "box" : (isCard ? "card" : "note");
            Sprite itemArt = ElfArtSet.ForSlot(sender.Member.Slot)?.Item(itemKind);
            if (itemArt == null && villageArt != null)
                itemArt = carryingParcel ? villageArt.village_parcel_box :
                    (isCard ? villageArt.village_postcard : villageArt.village_letter);
            string itemName = carryingParcel ? "Parcel Box" : (isCard ? "Postcard" : "Letter");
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
                TileStripSprite("Strip Background", villageArt.village_background, left, g, width, s, 0);
            else
                Quad("Strip Background", left + width / 2f, g + h / 2f, width, h, new Color(0.09f, 0.12f, 0.22f, 1f), 0);
            if (villageArt != null && villageArt.village_ground != null)
                TileStripSprite("Snow Ground", villageArt.village_ground, left, g, width, s, 1);
            else
                Quad("Road", left + width / 2f, g + 0.03f * s, width, 0.06f * s, new Color(0.89f, 0.91f, 0.95f, 1f), 1);
            BuildSnow(left, width, g, h, s);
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
                houses[m.Id] = hs;
                if (!countdowns.ContainsKey(m.Id)) countdowns[m.Id] = m.StatusUntil;
                Refresh(hs);
            }
            visualRoot.gameObject.SetActive(visible && !folded);
            meetingActors.gameObject.SetActive(visible && !folded);
            foreach (MeetingGuest guest in meetingGuests.Values)
                guest.Walker.position = MeetingSeat(guest.Seat);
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
            else NativeSprite("Firewood Art", logs, new Vector3(x, ground, 0f), scale, 4, plaza);
            campfireArtwork = NativeSprite("Campfire Art", null, new Vector3(x, ground, 0f), scale, 6, plaza);
            campfireArtwork.enabled = false;
            flame = Quad("Flame", x, ground + 0.39f * scale, 0.26f * scale, 0.38f * scale,
                new Color(0.93f, 0.38f, 0.18f), 5, plaza).transform;
            flameCore = Quad("Flame Core", x, ground + 0.29f * scale, 0.14f * scale, 0.22f * scale,
                new Color(1f, 0.78f, 0.35f), 6, plaza).transform;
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
                if (activeMeeting == null && meeting != null) AutoUnfold();
                activeMeeting = meeting;

                departingGuests.Clear();
                foreach (KeyValuePair<int, MeetingGuest> entry in meetingGuests)
                {
                    if (entry.Value.Moving) continue;
                    if (activeMeeting == null ||
                        !houses.TryGetValue(entry.Key, out House home) ||
                        !AttendsMeeting(home.Member)) departingGuests.Add(entry.Key);
                }
                foreach (int id in departingGuests)
                    StartCoroutine(WalkMeetingGuestHome(id, meetingGuests[id]));

                if (activeMeeting != null)
                {
                    foreach (House house in houses.Values)
                    {
                        if (!AttendsMeeting(house.Member) || meetingGuests.ContainsKey(house.Member.Id)) continue;
                        if (house.Member.IsMe) TryBringLocalMeetingElf(house.Member.Id);
                        else AddMeetingGuest(house, null);
                    }
                }
            }

            bool lit = activeMeeting != null;
            int frame = Mathf.FloorToInt(clock * 8f) % 4;
            Sprite[] artFrames = villageArt == null ? null : villageArt.village_campfire_on;
            Sprite art = lit && artFrames != null && artFrames.Length > 0 ? artFrames[frame % artFrames.Length] : null;
            campfireArtwork.enabled = art != null;
            flame.gameObject.SetActive(lit && art == null);
            flameCore.gameObject.SetActive(lit && art == null);
            if (!lit) return;
            float scale = MaeulSpace.UiScale;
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

        static bool AttendsMeeting(MemberState member)
        {
            return member.Online && member.Status == "meet";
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
                if (activeMeeting != null && DateTime.Now < activeMeeting.EndAt &&
                    houses.TryGetValue(memberId, out House home) && AttendsMeeting(home.Member))
                    AddMeetingGuest(home, elf);
                else
                    elf.ComeBackToDesktop();
            });
        }

        void AddMeetingGuest(House home, IDesktopElf desktopElf)
        {
            float scale = MaeulSpace.UiScale;
            Vector3 start = home.Root.position + Vector3.up * (0.08f * scale);
            MeetingGuest guest = new MeetingGuest
            {
                DesktopElf = desktopElf,
                Seat = Mathf.Clamp(home.Member.Slot, 0, seatOffsets.Length - 1)
            };
            guest.Walker = CreateWalkingElf("Meeting Elf " + home.Member.Name, home.Member, start, scale,
                meetingActors, out guest.LeftShoe, out guest.RightShoe);
            meetingGuests.Add(home.Member.Id, guest);
            StartCoroutine(WalkMeetingGuestToSeat(guest, start, scale));
        }

        Vector3 MeetingSeat(int seat)
        {
            float scale = MaeulSpace.UiScale;
            return plaza.position + new Vector3(seatOffsets[seat] * scale, (seat == 2 ? 0.48f : 0.10f) * scale, 0f);
        }

        IEnumerator WalkMeetingGuestToSeat(MeetingGuest guest, Vector3 start, float scale)
        {
            guest.Moving = true;
            plazaWalks++;
            try
            {
                Vector3 seat = MeetingSeat(guest.Seat);
                yield return WalkBetween(guest.Walker, guest.LeftShoe, guest.RightShoe, start, seat, scale);
                bool facesLeft = seat.x >= plaza.position.x;
                ElfArtPlayer art = guest.Walker.GetComponentInChildren<ElfArtPlayer>(true);
                if (art != null)
                {
                    art.Play("Sit");
                    art.SetLook(true, facesLeft, 1f);
                }
                else guest.Walker.localScale = new Vector3(facesLeft ? -1f : 1f, 0.7f, 1f);
            }
            finally
            {
                guest.Moving = false;
                plazaWalks--;
            }
        }

        IEnumerator WalkMeetingGuestHome(int id, MeetingGuest guest)
        {
            guest.Moving = true;
            plazaWalks++;
            try
            {
                if (houses.TryGetValue(id, out House home))
                {
                    float scale = MaeulSpace.UiScale;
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
            Vector3 screen = camera.WorldToScreenPoint(plaza.position + Vector3.up * MaeulSpace.UiScale);
            float y = Screen.height - screen.y;
            if (activeMeeting == null)
            {
                DrawBoardSummary("회의 광장", screen.x, y + 8f);
                return;
            }

            int minutes = Mathf.Max(1, Mathf.CeilToInt((float)(activeMeeting.EndAt - DateTime.Now).TotalMinutes));
            DrawBoardSummary("팀 회의 · 남은 " + minutes + "분", screen.x, y - 33f);
            bool wasEnabled = GUI.enabled;
            string url = Team.MeetingUrl;
            GUI.enabled = wasEnabled && !string.IsNullOrWhiteSpace(url);
            bool open = GUI.Button(new Rect(screen.x - 57f, y - 10f, 114f, 28f), "회의방 열기", MaeulGui.Button);
            GUI.enabled = wasEnabled;
            if (open) Application.OpenURL(url);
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
            // 배달 중인 엘프가 사라지지 않도록 복귀한 뒤 새 작업 영역에 맞춘다.
            Rect bounds = CurrentBounds();
            float scale = MaeulSpace.UiScale;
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
            StatusStyle st = StatusStyle.Get(h.Member.Status);
            h.Light.color = st.HasLight ? st.Light : new Color(0.17f, 0.21f, 0.34f, 1f);
            h.Light.enabled = !h.UsesWindowOverlay || (st.HasLight && h.Member.Online);
            h.Flag.enabled = Team.UnreadCount(h.Member.Id) > 0;
            if (h.FlagDown != null) h.FlagDown.enabled = !h.Flag.enabled;
            h.Box.enabled = CountWaitingParcels(h.Member.Id) > 0;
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
            float diameter = Mathf.Clamp(10f * MaeulSpace.UiScale, 10f, 14f);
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
            // 탭 조각은 원래(2배) 크기 그대로 → 100%: 80×24. 배율 150% 이상(K=2)이면 두 배로
            GUI.DrawTexture(tab, MaeulGui.FoldTabTex);
            int K = MaeulGui.K;
            float midY = tab.y + 14f * K;                     // 눈 덮개 아래 나무판 가운데 (화살표)
            if (!folded)
            {
                Texture2D down = MaeulGui.ArrowDown;
                if (down != null)
                {
                    float w = down.width * K, h = down.height * K;
                    GUI.DrawTexture(new Rect(Mathf.Round(tab.center.x - w / 2f), Mathf.Round(midY - h / 2f), w, h), down);
                }
                HandleTabPress(tab);
                return;
            }

            Texture2D up = MaeulGui.ArrowUp;
            if (up != null)
            {
                float w = up.width * K, h = up.height * K;
                GUI.DrawTexture(new Rect(Mathf.Round(tab.center.x - w / 2f), tab.y - 6f * K - h, w, h), up);
            }

            // 팀원 불빛 점 5개: 흰 점(ui_status_dot)에 상태 색을 입힘, 꺼져 있으면(자리 비움·오프라인) 회색
            Texture2D dot = MaeulGui.StatusDot != null ? MaeulGui.StatusDot : foldedLight;
            if (dot != null)
            {
                const int slots = 5;
                float size = (MaeulGui.StatusDot != null ? dot.width : 12f) * K;
                float pitch = size + 1f * K;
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
                        if (members[index].Online && status.HasLight) light = status.Light;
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
            string sender = team.GetMember(mail.FromId)?.Name ?? "팀원";
            mailReadingText = $"“{mail.Text}” · {sender}";
            mailReadingUntil = Time.realtimeSinceStartup + 3f;
            yield return new WaitForSecondsRealtime(3f);
            mailReadingText = null;
            if (!mail.IsRead) team.MarkMailRead(mail.Id);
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
                {
                    mailMenuRecipient = null;
                    ReadOldestMail(ownHouse);
                }
                GUI.Label(new Rect(house.center.x - 18f, house.center.y - 8f, 36f, 18f), "읽기", MaeulGui.Tag);
            }

            if (mailReadingText == null || Time.realtimeSinceStartup >= mailReadingUntil) return;
            if (mailReadingStyle == null)
                mailReadingStyle = new GUIStyle(MaeulGui.Bubble) { wordWrap = true };
            GUIContent text = new GUIContent(mailReadingText);
            float maxWidth = Mathf.Min(360f, Screen.width - 16f);
            if (maxWidth <= 0f) return;
            float width = Mathf.Min(maxWidth, Mathf.Max(88f, mailReadingStyle.CalcSize(text).x));
            float height = mailReadingStyle.CalcHeight(text, width);
            float bubbleX = Mathf.Clamp(x - width / 2f, 8f, Screen.width - width - 8f);
            GUI.Label(new Rect(bubbleX, Mathf.Max(4f, y - height - 50f), width, height), text, mailReadingStyle);
        }

        void DrawHouseMailMenu(Camera camera)
        {
            foreach (House house in houses.Values)
            {
                if (house.Member.IsMe) continue;
                Rect houseRect = HouseScreenRect(camera, house);
                if (GUI.Button(houseRect, GUIContent.none, GUIStyle.none))
                    mailMenuRecipient = mailMenuRecipient == house.Member.Id ? null : (int?)house.Member.Id;
            }

            if (!mailMenuRecipient.HasValue ||
                !houses.TryGetValue(mailMenuRecipient.Value, out House selected)) return;

            Rect anchor = HouseScreenRect(camera, selected);
            const float width = 210f;
            Rect menu = new Rect(Mathf.Clamp(anchor.center.x - width / 2f, 4f, Mathf.Max(4f, Screen.width - width - 4f)),
                Mathf.Max(4f, anchor.y - 134f), width, 66f);
            GUI.Box(menu, "", MaeulGui.Window);
            GUI.Label(new Rect(menu.x + 9f, menu.y + 5f, width - 18f, 22f),
                selected.Member.Name + "에게", MaeulGui.Label);
            if (GUI.Button(new Rect(menu.x + 7f, menu.y + 31f, 83f, 28f), "쪽지 쓰기", MaeulGui.Button))
                OpenMailComposer(selected.Member.Id, "note");
            if (GUI.Button(new Rect(menu.x + 94f, menu.y + 31f, 83f, 28f), "엽서 쓰기", MaeulGui.Button))
                OpenMailComposer(selected.Member.Id, "card");
            if (GUI.Button(new Rect(menu.x + 181f, menu.y + 31f, 22f, 28f), "×", MaeulGui.Button))
                mailMenuRecipient = null;
        }

        static Rect HouseScreenRect(Camera camera, House house)
        {
            float scale = MaeulSpace.UiScale;
            Vector3 bottomLeft = camera.WorldToScreenPoint(house.Root.position + new Vector3(-0.42f * scale, 0f, 0f));
            Vector3 topRight = camera.WorldToScreenPoint(house.Root.position + new Vector3(0.42f * scale, house.RoofHeight, 0f));
            return Rect.MinMaxRect(bottomLeft.x, Screen.height - topRight.y, topRight.x,
                Screen.height - bottomLeft.y);
        }

        void OpenMailComposer(int recipientId, string kind)
        {
            mailMenuRecipient = null;
            mailDraft = new MailDraft { RecipientId = recipientId, Kind = kind };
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

        void SelectNextMailRecipient()
        {
            IReadOnlyList<MemberState> members = Team.Members;
            int currentIndex = -1;
            for (int index = 0; index < members.Count; index++)
            {
                if (members[index].Id == mailDraft.RecipientId) currentIndex = index;
            }
            for (int offset = 1; offset <= members.Count; offset++)
            {
                MemberState member = members[(currentIndex + offset) % members.Count];
                if (member.IsMe || !houses.ContainsKey(member.Id)) continue;
                mailDraft.RecipientId = member.Id;
                break;
            }
        }

        void DrawMailComposer()
        {
            const int maxCharacters = 100;
            const string inputName = "VillageMailText";
            if (mailInputStyle == null)
                mailInputStyle = new GUIStyle(MaeulGui.InputBox) { wordWrap = true };

            float width = Mathf.Min(400f, Screen.width - 16f);
            const float height = 242f;
            if (width < 160f || Screen.height < height) return;
            Rect panel = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            GUI.Box(panel, "", MaeulGui.Window);

            float x = panel.x + 12f;
            float y = panel.y;
            GUI.Label(new Rect(x, y + 4f, width - 24f, 22f),
                mailDraft.Kind == "card" ? "엽서 쓰기" : "쪽지 쓰기", MaeulGui.Label);
            bool hasRecipient = houses.TryGetValue(mailDraft.RecipientId, out House recipient);
            string recipientName = hasRecipient ? recipient.Member.Name : "선택해 주세요";
            if (GUI.Button(new Rect(x, y + 28f, width - 24f, 26f),
                "받는 사람  " + recipientName + "  ▸", MaeulGui.Button))
                SelectNextMailRecipient();

            if (GUI.Button(new Rect(x, y + 60f, width - 24f, 26f),
                mailDraft.Kind == "card" ? "종류  엽서  ▸" : "종류  쪽지  ▸", MaeulGui.Button))
                mailDraft.Kind = mailDraft.Kind == "card" ? "note" : "card";

            GUI.SetNextControlName(inputName);
            mailDraft.Text = GUI.TextArea(new Rect(x, y + 92f, width - 24f, 76f), mailDraft.Text, mailInputStyle);
            if (focusMailInput && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(inputName);
                focusMailInput = false;
            }
            int length = mailDraft.Text.Length;
            string counter = length + "/" + maxCharacters;
            if (length > maxCharacters) counter += "  ·  100자 이내로 줄여 주세요.";
            GUI.Label(new Rect(x, y + 174f, width - 24f, 24f), counter, MaeulGui.Label);

            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && hasRecipient && !string.IsNullOrWhiteSpace(mailDraft.Text) && length <= maxCharacters;
            bool send = GUI.Button(new Rect(panel.xMax - 152f, y + 204f, 68f, 27f), "보내기", MaeulGui.Button);
            GUI.enabled = wasEnabled;
            bool cancel = GUI.Button(new Rect(panel.xMax - 78f, y + 204f, 66f, 27f), "취소", MaeulGui.Button);
            if (cancel || (send && TryStartMailDelivery(mailDraft.RecipientId, mailDraft.Kind, mailDraft.Text)))
                CloseMailComposer();
        }

        void DrawHouseLabels(Camera camera)
        {
            Notice latest = LatestNotice();
            bool showMeetingLetter = Time.realtimeSinceStartup < meetingLettersUntil;
            foreach (House house in houses.Values)
            {
                Vector3 roof = camera.WorldToScreenPoint(house.Root.position +
                    Vector3.up * (house.RoofHeight - 0.025f * MaeulSpace.UiScale));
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
                string statusText = StatusStyle.Get(status).Label + (house.Member.Online ? "" : " (꺼짐)");
                string name = house.Member.Name + (house.Member.IsMe ? "(나)" : "");
                Vector2 nameSize = MaeulGui.Tag.CalcSize(new GUIContent(name));
                Vector2 statusSize = MaeulGui.Tag.CalcSize(new GUIContent(statusText));

                GUI.BeginGroup(new Rect(leftEdge, 0f, width, Screen.height));
                try
                {
                    float statusTop = bottom - statusSize.y;
                    float nameTop = statusTop - nameSize.y;
                    DrawCenteredTag(name, nameSize, centerX, nameTop, width, MaeulGui.Tag);
                    float iconStart = Mathf.Clamp(centerX + 16f, 0f, Mathf.Max(0f, width - 28f));
                    if (latest != null && latest.CheckedBy.Contains(house.Member.Id))
                        GUI.DrawTexture(new Rect(iconStart, bottom + 5f, 12f, 12f),
                            villageArt != null && villageArt.icon_check != null ? villageArt.icon_check : checkedNoticeIcon);
                    if (showMeetingLetter)
                        GUI.DrawTexture(new Rect(iconStart + 14f, bottom + 5f, 12f, 10f), meetingLetterIcon);

                    Texture2D icon = villageArt == null ? null : villageArt.StatusIcon(status);
                    if (icon != null || statusIcons.TryGetValue(status ?? string.Empty, out icon))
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
            Vector3 screen = camera.WorldToScreenPoint(board.position + Vector3.up * (labelHeight * MaeulSpace.UiScale));
            float y = Screen.height - screen.y;
            bool open = GUI.Button(new Rect(screen.x - 48f, y - 12f, 96f, 28f), "팀 게시판", MaeulGui.Button);
            if (artBoard)
                open |= GUI.Button(BoardArtArea(camera, 0f, 36f, 176f, 152f), GUIContent.none, GUIStyle.none);
            if (open)
            {
                mailMenuRecipient = null;
                boardOpen = true;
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

        void SetBoardForm(BoardForm form)
        {
            boardForm = form;
            boardDraft = "";
            boardDate = DateTime.Today;
            if (form == BoardForm.Meeting)
            {
                DateTime now = DateTime.Now;
                DateTime next = now.Date.AddMinutes((Math.Floor(now.TimeOfDay.TotalMinutes / 30) + 1) * 30);
                boardDate = next.Date;
                meetingWeek = DateTime.Today;
                meetingTime = next.ToString("HH:mm");
                meetingMinutes = "30";
                meetingEndTime = next.AddMinutes(30).ToString("HH:mm");
                meetingEndDayOffset = (next.AddMinutes(30).Date - next.Date).Days;
                meetingByEndTime = false;
                meetingFormScroll = Vector2.zero;
            }
            GUI.FocusControl(null);
            SyncMailIme();
        }

        void DrawBoardWindow()
        {
            float width = Mathf.Min(500f, Screen.width - 20f);
            bool choosingMeeting = boardForm == BoardForm.Meeting;
            float height = Mathf.Min(choosingMeeting ? 510f : 440f, Screen.height - 20f);
            if (width < 260f || height < 270f) return;
            Rect panel = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            if (choosingMeeting)
            {
                DrawMeetingForm(panel);
                return;
            }
            GUI.Box(panel, "", MaeulGui.Window);
            GUI.Label(new Rect(panel.x + 12f, panel.y + 7f, width - 90f, 24f), "팀 게시판", MaeulGui.Header);
            if (GUI.Button(new Rect(panel.xMax - 61f, panel.y + 5f, 52f, 28f), "닫기", MaeulGui.Button))
            {
                boardOpen = false;
                SetBoardForm(BoardForm.None);
            }

            if (boardTextStyle == null)
                boardTextStyle = new GUIStyle(MaeulGui.Label) { richText = false };
            if (!boardOpen) return;
            GUILayout.BeginArea(new Rect(panel.x + 12f, panel.y + 39f, width - 24f, height - 50f));
            boardScroll = GUILayout.BeginScrollView(boardScroll);
            if (boardForm == BoardForm.None) DrawBoardEntries();
            else DrawBoardForm();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawBoardEntries()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("공지 올리기", MaeulGui.Button)) SetBoardForm(BoardForm.Notice);
            if (GUILayout.Button("마감 추가", MaeulGui.Button)) SetBoardForm(BoardForm.Deadline);
            if (GUILayout.Button("회의 잡기", MaeulGui.Button)) SetBoardForm(BoardForm.Meeting);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.Label("공지", MaeulGui.Header);
            List<Notice> notices = new List<Notice>(Team.Notices);
            notices.Sort(CompareNotices);
            if (notices.Count == 0) GUILayout.Label("올라온 공지가 없어요.", boardTextStyle);
            foreach (Notice notice in notices)
            {
                string author = Team.GetMember(notice.AuthorId)?.Name ?? "팀원";
                GUILayout.Label(notice.Text, boardTextStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{author} · 확인 {notice.CheckedBy.Count}/{Team.Members.Count}", MaeulGui.Small);
                if (!notice.CheckedBy.Contains(Team.MyId) &&
                    GUILayout.Button("확인했어요", MaeulGui.Button, GUILayout.Width(96f)))
                    Team.CheckNotice(notice.Id);
                GUILayout.EndHorizontal();
                GUILayout.Space(5f);
            }

            GUILayout.Space(8f);
            GUILayout.Label("마감 · 회의 일정", MaeulGui.Header);
            List<Schedule> schedules = new List<Schedule>(Team.Schedules);
            schedules.Sort((a, b) => a.StartAt.CompareTo(b.StartAt));
            bool hasUpcoming = false;
            foreach (Schedule schedule in schedules)
            {
                int days = (schedule.StartAt.Date - DateTime.Today).Days;
                if (schedule.Kind == "deadline" && days >= 0)
                    GUILayout.Label($"{DeadlineLabel(days)}  {schedule.Title} · {schedule.StartAt:M/d}", boardTextStyle);
                else if (schedule.IsMeeting && schedule.EndAt > DateTime.Now)
                    GUILayout.Label($"회의  {schedule.Title} · {schedule.StartAt:M/d HH:mm} ({schedule.DurationMin}분)", boardTextStyle);
                else continue;
                hasUpcoming = true;
            }
            if (!hasUpcoming) GUILayout.Label("다가오는 일정이 없어요.", boardTextStyle);
        }

        void DrawBoardForm()
        {
            bool notice = boardForm == BoardForm.Notice;
            if (mailInputStyle == null)
                mailInputStyle = new GUIStyle(MaeulGui.InputBox) { wordWrap = true };
            GUILayout.Label(notice ? "공지 내용" : "마감 제목", MaeulGui.Header);
            boardDraft = GUILayout.TextArea(boardDraft, mailInputStyle, GUILayout.Height(notice ? 78f : 36f));
            const int limit = 100;
            GUILayout.Label(boardDraft.Length + "/" + limit +
                (boardDraft.Length > limit ? "  ·  100자 이내로 줄여 주세요." : ""), boardTextStyle);

            if (!notice)
            {
                GUILayout.Label($"날짜  {boardDate:M/d (ddd)}", boardTextStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("오늘", MaeulGui.Button)) boardDate = DateTime.Today;
                if (GUILayout.Button("내일", MaeulGui.Button)) boardDate = DateTime.Today.AddDays(1);
                if (GUILayout.Button("+1일", MaeulGui.Button)) boardDate = boardDate.AddDays(1);
                GUILayout.EndHorizontal();
            }
            bool past = !notice && boardDate < DateTime.Today;
            if (past) GUILayout.Label("지나지 않은 날짜를 골라 주세요.", boardTextStyle);
            GUILayout.BeginHorizontal();
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !past && !string.IsNullOrWhiteSpace(boardDraft) && boardDraft.Length <= limit;
            bool save = GUILayout.Button("등록", MaeulGui.Button);
            GUI.enabled = wasEnabled;
            bool cancel = GUILayout.Button("취소", MaeulGui.Button);
            GUILayout.EndHorizontal();
            if (save)
            {
                if (notice) Team.PostNotice(boardDraft.Trim());
                else Team.AddSchedule("deadline", boardDraft.Trim(), boardDate, 0);
            }
            if (save || cancel) SetBoardForm(BoardForm.None);
        }

        void EnsureMeetingStyles()
        {
            if (meetingPrimary != null) return;

            Color ink = new Color(0.12f, 0.17f, 0.25f);
            Color accent = new Color(0.14f, 0.34f, 0.62f);
            meetingSurface = MaeulGui.Solid(new Color(0.98f, 0.985f, 0.995f));
            meetingField = MaeulGui.Solid(new Color(0.90f, 0.93f, 0.96f));
            meetingPrimaryBackground = MaeulGui.Solid(accent);
            meetingChoiceBackground = MaeulGui.Solid(new Color(0.80f, 0.88f, 0.99f));

            meetingLabel = new GUIStyle(MaeulGui.Label) { fontSize = 13, richText = false, wordWrap = false };
            meetingLabel.normal.textColor = ink;
            meetingHeading = new GUIStyle(meetingLabel) { fontSize = 22, fontStyle = FontStyle.Bold };

            meetingChip = new GUIStyle(MaeulGui.Button) { fixedHeight = 0f };
            meetingChip.normal.background = meetingField;
            meetingChip.hover.background = meetingChoiceBackground;
            meetingChip.active.background = meetingChoiceBackground;
            meetingChip.normal.textColor = ink;
            meetingChip.hover.textColor = ink;
            meetingChip.active.textColor = ink;

            meetingChoice = new GUIStyle(meetingChip);
            meetingChoice.normal.background = meetingChoiceBackground;
            meetingChoice.normal.textColor = accent;
            meetingChoice.fontStyle = FontStyle.Bold;

            meetingPrimary = new GUIStyle(meetingChip) { fontSize = 15, fontStyle = FontStyle.Bold };
            meetingPrimary.normal.background = meetingPrimaryBackground;
            meetingPrimary.hover.background = meetingPrimaryBackground;
            meetingPrimary.active.background = meetingPrimaryBackground;
            meetingPrimary.normal.textColor = Color.white;
            meetingPrimary.hover.textColor = Color.white;
            meetingPrimary.active.textColor = Color.white;

            meetingInput = new GUIStyle(GUI.skin.textField)
            {
                font = MaeulGui.Label.font,
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 4, 4)
            };
            meetingInput.normal.background = meetingField;
            meetingInput.focused.background = meetingChoiceBackground;
            meetingInput.hover.background = meetingField;
            meetingInput.normal.textColor = ink;
            meetingInput.focused.textColor = ink;
            meetingInput.hover.textColor = ink;
            meetingInput.active.textColor = ink;

            // 12/11 UI 2차: 단색 배경에 버튼 그림 테두리(9-slice)가 남지 않게, 글자는 갈무리11 격자(12px)에 맞춤
            foreach (GUIStyle st in new[] { meetingChip, meetingChoice, meetingPrimary, meetingInput })
                st.border = new RectOffset(0, 0, 0, 0);
            foreach (GUIStyle st in new[] { meetingLabel, meetingHeading, meetingChip, meetingChoice, meetingPrimary, meetingInput })
            {
                MaeulGui.Pixelize(st);
                st.clipping = TextClipping.Overflow;
            }
        }

        void DrawMeetingForm(Rect panel)
        {
            EnsureMeetingStyles();
            GUI.DrawTexture(panel, meetingSurface);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 13f, panel.width - 95f, 34f), "회의 잡기", meetingHeading);
            if (GUI.Button(new Rect(panel.xMax - 72f, panel.y + 14f, 54f, 29f), "취소", meetingChip))
            {
                SetBoardForm(BoardForm.None);
                return;
            }

            float width = panel.width - 49f;
            Rect body = new Rect(panel.x + 18f, panel.y + 56f, panel.width - 35f, panel.height - 146f);
            meetingFormScroll = GUI.BeginScrollView(body, meetingFormScroll, new Rect(0f, 0f, width, 345f));
            GUI.Label(new Rect(0f, 0f, width, 22f), "회의 제목", meetingLabel);
            boardDraft = GUI.TextField(new Rect(0f, 24f, width, 34f), boardDraft, meetingInput);

            string range = $"{meetingWeek:M/d}–{meetingWeek.AddDays(6):M/d}";
            GUI.Label(new Rect(0f, 69f, width - 65f, 24f), "회의 날짜  ·  " + range, meetingLabel);
            if (GUI.Button(new Rect(width - 63f, 67f, 28f, 28f), "‹", meetingChip))
            {
                DateTime previous = meetingWeek.AddDays(-7);
                meetingWeek = previous < DateTime.Today ? DateTime.Today : previous;
            }
            if (GUI.Button(new Rect(width - 30f, 67f, 28f, 28f), "›", meetingChip))
                meetingWeek = meetingWeek.AddDays(7);

            float dayWidth = (width - 24f) / 7f;
            for (int index = 0; index < 7; index++)
            {
                DateTime date = meetingWeek.AddDays(index);
                if (GUI.Button(new Rect(index * (dayWidth + 4f), 100f, dayWidth, 32f), date.ToString("d일"),
                    boardDate == date ? meetingChoice : meetingChip))
                    boardDate = date;
            }

            GUI.Label(new Rect(0f, 145f, width, 22f), "시작 시각", meetingLabel);
            meetingTime = GUI.TextField(new Rect(0f, 170f, 90f, 32f), meetingTime, 5, meetingInput);
            if (GUI.Button(new Rect(96f, 170f, 55f, 32f), "−30분", meetingChip)) MoveMeetingTime(-30);
            if (GUI.Button(new Rect(156f, 170f, 55f, 32f), "+30분", meetingChip)) MoveMeetingTime(30);

            GUI.Label(new Rect(0f, 214f, width, 22f), "회의 종료", meetingLabel);
            float half = (width - 5f) / 2f;
            if (GUI.Button(new Rect(0f, 239f, half, 32f), "길이로 지정",
                meetingByEndTime ? meetingChip : meetingChoice)) SetMeetingEndMode(false);
            if (GUI.Button(new Rect(half + 5f, 239f, half, 32f), "시각으로 지정",
                meetingByEndTime ? meetingChoice : meetingChip)) SetMeetingEndMode(true);

            if (meetingByEndTime)
            {
                meetingEndTime = GUI.TextField(new Rect(0f, 279f, 90f, 32f), meetingEndTime, 5, meetingInput);
                string endDay = meetingEndDayOffset == 0 ? "시작한 날" : meetingEndDayOffset == 1
                    ? "다음 날" : $"+{meetingEndDayOffset}일";
                if (GUI.Button(new Rect(96f, 279f, 112f, 32f), endDay + " ▸", meetingChip))
                    meetingEndDayOffset = meetingEndDayOffset == 0 ? 1 : 0;
                GUI.Label(new Rect(0f, 316f, width, 22f), "자정을 넘기면 ‘다음 날’을 선택해요.", meetingLabel);
            }
            else
            {
                meetingMinutes = GUI.TextField(new Rect(0f, 279f, 75f, 32f), meetingMinutes, meetingInput);
                GUI.Label(new Rect(82f, 285f, 28f, 22f), "분", meetingLabel);
                float presetWidth = (width - 120f) / 3f;
                for (int index = 0; index < 3; index++)
                {
                    string preset = ((index + 1) * 30).ToString();
                    if (GUI.Button(new Rect(112f + index * (presetWidth + 4f), 279f, presetWidth, 32f), preset,
                        meetingMinutes == preset ? meetingChoice : meetingChip))
                        meetingMinutes = preset;
                }
            }
            GUI.EndScrollView();

            bool validStart = TryMeetingStart(out DateTime start);
            bool validDuration = TryMeetingDuration(start, out int duration);
            bool future = validStart && start > DateTime.Now;
            string summary;
            if (!validStart) summary = "시작 시각을 19:30처럼 입력해 주세요.";
            else if (!future) summary = "지나지 않은 시작 시각을 골라 주세요.";
            else if (!validDuration) summary = meetingByEndTime
                ? "시작보다 늦은 종료 시각을 입력해 주세요." : "회의 길이를 1분 이상 입력해 주세요.";
            else if (boardDraft.Length > 100) summary = "회의 제목은 100자까지 입력할 수 있어요.";
            else
            {
                DateTime end = start.AddMinutes(duration);
                string endLabel = end.ToString(end.Date == start.Date ? "HH:mm" : "M/d HH:mm");
                summary = $"{start:M/d HH:mm} – {endLabel} · {duration}분";
            }
            GUI.Label(new Rect(panel.x + 18f, panel.yMax - 81f, panel.width - 36f, 24f), summary, meetingLabel);

            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && future && validDuration &&
                !string.IsNullOrWhiteSpace(boardDraft) && boardDraft.Length <= 100;
            bool save = GUI.Button(new Rect(panel.x + 18f, panel.yMax - 53f, panel.width - 36f, 40f),
                "회의 등록", meetingPrimary);
            GUI.enabled = wasEnabled;
            if (!save) return;
            Team.AddSchedule("meeting", boardDraft.Trim(), start, duration);
            SetBoardForm(BoardForm.None);
        }

        static readonly string[] meetingTimeFormats = { "H:mm", "HH:mm" };

        static bool TryReadMeetingTime(string value, out DateTime time)
        {
            return DateTime.TryParseExact(value.Trim(), meetingTimeFormats,
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out time);
        }

        bool TryMeetingStart(out DateTime start)
        {
            bool valid = TryReadMeetingTime(meetingTime, out DateTime time);
            start = boardDate.Date + time.TimeOfDay;
            return valid;
        }

        bool TryMeetingDuration(DateTime start, out int minutes)
        {
            minutes = 0;
            if (!meetingByEndTime)
                return int.TryParse(meetingMinutes, out minutes) && minutes > 0 &&
                    minutes <= (DateTime.MaxValue - start).TotalMinutes;
            if (!TryReadMeetingTime(meetingEndTime, out DateTime time)) return false;

            DateTime end = start.Date.AddDays(meetingEndDayOffset) + time.TimeOfDay;
            double interval = (end - start).TotalMinutes;
            if (interval < 1d || interval > int.MaxValue) return false;
            minutes = (int)interval;
            return true;
        }

        void SetMeetingEndMode(bool useEndTime)
        {
            if (useEndTime == meetingByEndTime) return;
            if (TryMeetingStart(out DateTime start) && TryMeetingDuration(start, out int minutes))
            {
                if (useEndTime)
                {
                    DateTime end = start.AddMinutes(minutes);
                    meetingEndTime = end.ToString("HH:mm");
                    meetingEndDayOffset = (end.Date - start.Date).Days;
                }
                else
                    meetingMinutes = minutes.ToString();
            }
            meetingByEndTime = useEndTime;
        }

        void MoveMeetingTime(int minutes)
        {
            if (!TryMeetingStart(out DateTime start)) start = boardDate.AddHours(20);
            DateTime next = start.AddMinutes(minutes);
            if (next.Date < DateTime.Today) return;
            boardDate = next.Date;
            if (boardDate < meetingWeek || boardDate >= meetingWeek.AddDays(7))
                meetingWeek = boardDate;
            meetingTime = next.ToString("HH:mm");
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
                if (mailDraft != null) DrawMailComposer();
                else if (boardOpen) DrawBoardWindow();
                else
                {
                    DrawHouseMailMenu(cam);
                    DrawOwnMailbox(cam);
                    DrawParcelBoxes(cam);
                    DrawBoardMarker(cam);
                    DrawMeetingPlaza(cam);
                }
            }
        }
    }
}
