// ─────────────────────────────────────────────────────────────
// DesktopElf.cs  —  바탕화면 엘프의 '문' 담당 (IDesktopElf 진짜 버전)
//
//  · 문: 마을 띠 윗면(바닥) 왼쪽에 있는 작은 문. 엘프가 이 문으로 마을과 집을 드나든다.
//  · 바닥 높이: 마을 띠가 펼쳐져 있으면 띠 윗면, 접혀 있으면 작업 표시줄 바로 위
//  · 집에 들어가는 때: 자리 비움, 쉬는 중이 restHomeDelay초 넘게 이어질 때, 컴퓨터 밖 상태, 숨기기
//    다시 작업하면 문에서 나온다. 과제 모드 경고 중에는 꼭 나와 있는다.
//  · 마을 쪽(파트너)이 부르는 함수: IsFree, GoIntoVillage(onEntered), ComeBackToDesktop()
//  · 전체 화면 앱(슬라이드쇼 등)이 앞에 있으면 문과 마을을 숨긴다 (엘프는 ElfController가 숨김)
//  · 엘프에게 파일을 끌어다 놓으면 크기를 보고 마을 쪽 OnFileDropped(path)로 넘긴다
// ─────────────────────────────────────────────────────────────
using System;
using System.IO;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul
{
    public class DesktopElf : MonoBehaviour, IDesktopElf
    {
        public ElfController elf;
        public PlatformBuilder platforms;
        public MyStatusLink status;
        public FocusGuard guard;

        [Header("문")]
        [Range(0.03f, 0.97f), Tooltip("문의 가로 위치 (작업 영역 너비 대비 비율)")]
        public float doorX = 0.16f;

        [Header("집에 들어가기")]
        [Tooltip("쉬는 중일 때도 집에 들어갈지 (체험판과 같음)")]
        public bool restAtHome = true;
        [Tooltip("쉬는 중이 이 시간(초) 넘게 이어지면 집에 들어간다")]
        public float restHomeDelay = 20f;
        [Tooltip("집에 있을 때 문을 누르면 이 시간(초) 동안은 나와 있는다")]
        public float peekSeconds = 30f;

        // ── IDesktopElf ──
        /// <summary>마을 일(배달·회의)을 맡길 수 있으면 true.
        /// 12/11: 집에 들어가 있거나(쉬는 중·자리 비움·컴퓨터 밖), 집으로 가는 중이거나, 메뉴·질문 때문에 서 있어도 OK
        ///        → 집 안에 있으면 바로 마을로, 집으로 가는 중이면 들어가자마자 마을로 간다.
        ///        안 되는 때: 이미 마을에 있음, 잡혀서 끌려가는 중</summary>
        public bool IsFree
        {
            get
            {
                if (elf == null || inVillage || goingVillage) return false;
                if (atHome || goingHome) return true;
                return elf.OnDesktop && !elf.Dragging && (!elf.Busy || elf.Frozen);
            }
        }

        /// <summary>바탕화면에 나와서 메뉴·질문을 받을 수 있으면 true (집·마을에 있거나 문으로 가는 중이면 false)</summary>
        public bool CanTalk
        {
            get
            {
                return elf != null && !inVillage && !goingVillage && !goingHome && !atHome &&
                       elf.OnDesktop && !elf.Dragging && (!elf.Busy || elf.Frozen);
            }
        }

        /// <summary>문의 월드 x</summary>
        public float DoorX
        {
            get { PxRect w = MaeulSpace.WorkArea; return MaeulSpace.ToWorldX(w.Left + w.Width * doorX); }
        }

        /// <summary>엘프가 지금 어디 있는지 (시험 패널·로그용)</summary>
        public string Where
        {
            get
            {
                if (inVillage) return "마을";
                if (goingVillage) return "마을로 가는 중";
                if (goingHome) return "집으로 가는 중";
                if (atHome) return "집";
                return "바탕화면";
            }
        }

        public bool UserHidden { get; private set; }
        public bool AtHome { get { return atHome; } }

        bool inVillage, goingVillage, goingHome, atHome, fullscreen, mouseWas;
        float peekUntil, tick, lastFloor = float.NaN, doorMsgUntil;
        string doorMsg, homeReason;
        SpriteRenderer door;
        Sprite doorShut, doorOpen;     // 에셋팀 문 그림: 닫힌 문 / 엘프가 지나갈 때 열린 문

        bool Folded { get { return MaeulLinks.Village != null && MaeulLinks.Village.Folded; } }
        float FloorY { get { return MaeulLinks.Village != null ? MaeulLinks.Village.TopY : MaeulSpace.GroundY; } }

        void Awake()
        {
            MaeulLinks.DesktopElf = this;
            MaeulLinks.ElfHead = ElfHeadGui;
        }

        bool ElfHeadGui(out Vector2 gui)
        {
            gui = Vector2.zero;
            return elf != null && elf.Visible && elf.GuiHead(out gui);
        }

        void Start()
        {
            door = MakeDoor();
            ElfArtSet art = ElfArtSet.Current;
            doorShut = door != null ? door.sprite : null;
            doorOpen = art != null ? ElfArtSet.Crisp(art.doorOpen) : null;
            UniWinBridge.FilesDropped += OnFilesDropped;
        }

        void OnDestroy()
        {
            UniWinBridge.FilesDropped -= OnFilesDropped;
            if (MaeulLinks.ElfHead == (MaeulLinks.GuiAnchor)ElfHeadGui) MaeulLinks.ElfHead = null;
        }

        // 12/15 파일 끌기 알아보기: 우리 창 밖에서 왼쪽 버튼을 누른 채 0.15초 넘게 → 엘프 제자리
        bool mouseWasDown, pressOnUs;
        float pressAt, holdUntil;

        /// <summary>12/15: 문도 엘프와 같이 키움 (엘프가 문보다 크면 들어갈 때 어색함)</summary>
        static float DoorScale { get { return MaeulSpace.ArtScale * ElfController.DesktopBoost; } }

        void UpdateHoldStill()
        {
            float now = Time.unscaledTime;
            bool down = Win32.IsLeftMouseDown();
            bool ours = Input.GetMouseButton(0) || elf.Dragging;   // 엘프·마을을 누른 건 유니티도 안다
            if (down && !mouseWasDown) { pressAt = now; pressOnUs = ours; }
            if (down && ours) pressOnUs = true;
            if (down && !pressOnUs && now - pressAt > 0.15f) holdUntil = now + 0.5f;   // 놓은 뒤 0.5초까지 기다림
            elf.HoldStill = now < holdUntil;
            mouseWasDown = down;
        }

        void Update()
        {
            if (elf == null) return;
            elf.UseDesktopBoost = true;
            UpdateHoldStill();
            elf.WarningActive = guard != null && guard.SecondsLeft >= 0f;   // 과제 모드로 창을 미는 중 → Push 동작
            FollowFloor();
            PlaceTabObstacle();
            PlaceDoor();
            HandleDoorClick();

            tick += Time.unscaledDeltaTime;
            if (tick < 0.25f) return;
            tick = 0f;
            DecideHome();
            HideForFullscreen();
            elf.StatusLabel = StatusText();
            elf.StatusCodeNow = StatusCodeNow();
        }

        // ───────────── IDesktopElf ─────────────

        public void GoIntoVillage(Action onEntered)
        {
            if (!IsFree)
            {
                DesktopState.AddLog("문: 엘프가 지금 " + Where + "라서 마을로 못 감 (부르기 전에 IsFree 확인)");
                return;
            }
            if (atHome)
            {
                atHome = false;                 // 집 안에 있던 엘프 → 걸어 나오지 않고 바로 마을로
                EnterVillage(onEntered, "문: 집에서 바로 마을로 감");
                return;
            }
            if (goingHome)
            {
                villageAfterHome = onEntered;   // 집으로 들어가는 중 → 들어가자마자 마을로
                DesktopState.AddLog("문: 집에 들어가면 바로 마을로 감");
                return;
            }
            goingVillage = true;
            DesktopState.AddLog("문: 마을로 가는 중");
            elf.GoInThroughDoor(DoorX, !Folded, () =>
            {
                goingVillage = false;
                EnterVillage(onEntered, "문: 마을에 들어감");
            });
        }

        Action villageAfterHome;

        void EnterVillage(Action onEntered, string log)
        {
            inVillage = true;
            elf.SetCarry(null);
            DesktopState.AddLog(log);
            if (onEntered == null) return;
            try { onEntered(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>집으로 들어가는 길이 끝났을 때 (마을 일이 기다리고 있으면 바로 마을로)</summary>
        void ArrivedHome()
        {
            goingHome = false;
            Action next = villageAfterHome;
            villageAfterHome = null;
            if (next != null) EnterVillage(next, "문: 집에 들어가자마자 마을로 감");
            else atHome = true;
        }

        public void ComeBackToDesktop()
        {
            if (!inVillage) return;
            inVillage = false;
            elf.SetCarry(null);
            if (WantsHome())
            {
                atHome = true;
                homeReason = Reason();
                DesktopState.AddLog("문: 마을에서 바로 집으로 들어감");
                return;
            }
            DesktopState.AddLog("문: 바탕화면으로 돌아옴");
            ComeOut(null);
        }

        // ───────────── 집에 들어가고 나오기 ─────────────

        bool WantsHome()
        {
            if (guard != null && (guard.SecondsLeft >= 0f || guard.Asking)) return false;   // 과제 모드: 엘프가 직접 창을 밀고 물어봄
            if (UserHidden) return true;
            if (status != null && status.OffActive) return true;
            if (Time.time < peekUntil) return false;
            DesktopState s = DesktopState.Current;
            if (s.Status == WorkStatus.Away) return true;
            if (restAtHome && s.Status == WorkStatus.Resting && Time.realtimeSinceStartup - s.StatusSince >= restHomeDelay) return true;
            return false;
        }

        string Reason()
        {
            if (UserHidden) return "hidden";
            if (status != null && status.OffActive) return "off";
            return DesktopState.Current.Status == WorkStatus.Away ? "away" : "rest";
        }

        void DecideHome()
        {
            if (inVillage || goingVillage) return;      // 마을 쪽이 데리고 있는 동안은 건드리지 않음

            if (WantsHome())
            {
                if (atHome || goingHome) return;
                if (!elf.OnDesktop) { atHome = true; return; }
                if (elf.Busy) return;                     // 잡혀 있거나 메뉴 중이면 기다림
                goingHome = true;
                homeReason = Reason();
                SayGoingHome();
                elf.GoInThroughDoor(DoorX, !Folded, ArrivedHome);
            }
            else
            {
                if (goingHome)
                {
                    if (villageAfterHome != null) return;          // 마을 일이 기다리는 중 → 그대로 들어감
                    if (elf.CancelDoor()) { goingHome = false; elf.SetCarry(null); }
                    return;
                }
                if (atHome)
                {
                    atHome = false;
                    string why = homeReason;
                    ComeOut(why == "away" ? "왔구나! 나도 나왔어" : why == "hidden" ? "불렀어?" : why == "off" ? null : "다시 해 볼까?");
                }
            }
        }

        void SayGoingHome()
        {
            switch (homeReason)
            {
                case "off":
                    string k = status.OffKind;
                    elf.SetCarry(k == StatusCode.Read ? "book" : k == StatusCode.Offline ? "pencil" : null);
                    ElfSpeech.Say(k == StatusCode.Read ? "책 읽으러 다녀올게" : k == StatusCode.Offline ? "종이 자료로 작업하고 올게" : "대면 회의 다녀올게", 2.5f);
                    break;
                case "hidden": ElfSpeech.Say("필요하면 문을 눌러 줘!", 2.5f); break;
                case "away": ElfSpeech.Say("집에 가서 기다릴게", 2f); break;
                default: ElfSpeech.Say("나도 좀 쉬다 올게~", 2f); break;
            }
        }

        void ComeOut(string line)
        {
            elf.SetCarry(null);
            float x = Folded ? DoorX + 0.5f * DoorScale : DoorX;
            elf.ComeOutAt(x);
            if (!string.IsNullOrEmpty(line)) ElfSpeech.Say(line, 2f);
        }

        /// <summary>메뉴의 '엘프 숨기기'. 문을 누르면 다시 나온다.</summary>
        public void HideByUser()
        {
            UserHidden = true;
            peekUntil = 0f;
            DesktopState.AddLog("엘프 숨기기");
        }

        // ───────────── 문 ─────────────

        void OnDoorClicked()
        {
            if (inVillage || goingVillage || goingHome) return;
            if (atHome && status != null && status.OffActive)
            {
                AskBackEarly();          // 문 위 "벌써 돌아왔어?" [응](초록) [아직]
                return;
            }
            if (atHome)
            {
                UserHidden = false;
                peekUntil = Time.time + peekSeconds;
                return;
            }
            DoorSay("마을로 가는 문이야", 2f);
        }

        void AskBackEarly()
        {
            if (ElfQuestion.IsOpen("door")) return;
            ElfQuestion q = ElfQuestion.Ask("door", "벌써 돌아왔어?", new[] { "응", "아직" }, new[] { true, false }, i =>
            {
                if (i == 0 && status != null) status.BackEarly();
            });
            q.Anchor = DoorTip;
        }

        /// <summary>문 윗변 위 4px 가운데 (IMGUI). 문이 안 보이면 false</summary>
        bool DoorTip(out Vector2 tip)
        {
            tip = Vector2.zero;
            if (door == null || !door.enabled) return false;
            Vector2 top;
            if (!MaeulPointer.ToGui(new Vector3(DoorX, FloorY + 0.58f * DoorScale, 0f), out top)) return false;
            tip = new Vector2(top.x, top.y - 4f * MaeulGui.K);
            return true;
        }

        void DoorSay(string text, float secs)
        {
            doorMsg = text;
            doorMsgUntil = Time.realtimeSinceStartup + secs;
        }

        /// <summary>엘프가 나와 있으면 엘프가, 아니면 문이 말한다</summary>
        void Say(string text, float secs)
        {
            if (elf != null && elf.Visible) ElfSpeech.Say(text, secs);
            else DoorSay(text, secs);
        }

        void HandleDoorClick()
        {
            bool left, right;
            Vector2 p;
            if (!MaeulPointer.Read(out left, out right, out p)) return;
            bool click = left && !mouseWas;
            mouseWas = left;
            if (!click || door == null || !door.enabled) return;
            if (DoorWorldRect().Contains(p)) OnDoorClicked();
        }

        Rect DoorWorldRect()
        {
            float s = DoorScale;
            float w = 0.40f * s, h = 0.56f * s;
            return new Rect(DoorX - w / 2f, FloorY, w, h);
        }

        void PlaceDoor()
        {
            if (door == null) return;
            door.transform.position = new Vector3(DoorX, FloorY, 0f);
            door.transform.localScale = new Vector3(DoorScale, DoorScale, 1f);
            door.enabled = !Folded && !fullscreen;
            if (doorOpen != null) door.sprite = elf != null && elf.PassingDoor ? doorOpen : doorShut;
        }

        void FollowFloor()
        {
            float floor = FloorY;
            if (!float.IsNaN(lastFloor) && Mathf.Abs(floor - lastFloor) < 0.001f) return;
            lastFloor = floor;
            if (platforms != null) platforms.SetFloorY(floor);
            elf.SnapAboveFloor(floor);
        }

        /// <summary>마을 접기 탭 자리에 장애물을 둔다 (엘프가 걷다가 뛰어넘음). 마을이 없거나 전체 화면이면 없앰</summary>
        void PlaceTabObstacle()
        {
            if (platforms == null) return;
            float doorHalf = 0.40f * DoorScale / 2f;
            FoldTab.KeepOut(DoorX - doorHalf, DoorX + doorHalf);   // 탭을 옮겨도 문과 겹치지 않게
            IVillageStrip v = MaeulLinks.Village;
            if (v == null || fullscreen) { platforms.SetObstacle(new Rect()); return; }
            platforms.SetObstacle(FoldTab.World(v.Folded, v.TopY));
        }

        void HideForFullscreen()
        {
            bool fs = DesktopState.Current.FullscreenAppInFront;
            if (fs == fullscreen) return;
            fullscreen = fs;
            if (MaeulLinks.Village != null) MaeulLinks.Village.SetVisible(!fs);
            DesktopState.AddLog(fs ? "전체 화면 앱 → 엘프와 마을 숨김" : "전체 화면 끝 → 다시 보임");
        }

        string StatusCodeNow()
        {
            if (status != null && status.OffActive) return status.OffKind;
            ITeamLink t = MaeulLinks.Team;
            MemberState me = t != null ? t.GetMember(t.MyId) : null;
            if (me != null && me.Status == StatusCode.Meet) return StatusCode.Meet;
            return MyStatusLink.Code(DesktopState.Current.Status);
        }

        string StatusText()
        {
            if (status != null && status.OffActive) return MyStatusLink.OffName(status.OffKind);
            ITeamLink t = MaeulLinks.Team;
            MemberState me = t != null ? t.GetMember(t.MyId) : null;
            if (me != null && me.Status == StatusCode.Meet) return "회의 중";
            return DesktopState.Korean(DesktopState.Current.Status);
        }

        // ───────────── 파일 놓기 ─────────────

        void OnFilesDropped(string[] files)
        {
            if (files == null || files.Length == 0) return;
            string path = files[0];
            if (Directory.Exists(path)) { Say("폴더는 못 들어. 파일 하나만 줘!", 2.5f); return; }
            if (!File.Exists(path)) return;

            long size = new FileInfo(path).Length;
            if (size > TeamLimits.MaxFileBytes)
            {
                Say((size / (1024 * 1024)) + "MB는 너무 무거워. 50MB까지만 들 수 있어", 3f);
                return;
            }
            if (elf != null && elf.Dragging) { Say("잡혀 있어서 못 들어. 놓고 다시 줘", 2.5f); return; }
            if (MaeulLinks.Village == null) { Say("마을이 아직 없어", 2f); return; }
            if (files.Length > 1) ElfSpeech.Say("한 번에 하나씩! 첫 번째 파일만 들게", 2.5f);
            MaeulLinks.Village.OnFileDropped(path);
        }

        /// <summary>에디터 시험용: 가짜 파일을 엘프에게 놓은 것처럼</summary>
        public void TestDrop()
        {
            string fake = MockTeamLink.MakeFakeFile("시험자료.pptx", 2);
            OnFilesDropped(new[] { fake });
        }

        // ───────────── 문 말풍선 ─────────────

        void OnGUI()
        {
            if (door == null || !door.enabled) return;
            if (Time.realtimeSinceStartup >= doorMsgUntil || string.IsNullOrEmpty(doorMsg)) return;
            Vector2 tip;
            if (!DoorTip(out tip)) return;
            MaeulGui.Ensure();
            MaeulGui.Say(tip, doorMsg);
        }

        // ───────────── 문 그림 (임시 픽셀 그림, 나중에 에셋으로 교체) ─────────────

        static SpriteRenderer MakeDoor()
        {
            // 에셋팀 문 그림(door.png, 80×116, 2배)이 연결돼 있으면 그걸 쓴다
            ElfArtSet art = ElfArtSet.Current;
            if (art != null && art.door != null)
            {
                GameObject real = new GameObject("Door (마을로 가는 문)");
                SpriteRenderer rs = real.AddComponent<SpriteRenderer>();
                rs.sprite = ElfArtSet.Crisp(art.door);
                rs.sortingOrder = 5;
                return rs;
            }

            string[] rows =
            {
                "....FFFFFFFFFF....",
                "..FFFDDDDDDDDFFF..",
                ".FFDDDDDDDDDDDDFF.",
                ".FDDDWWWWWWWWDDDF.",
                ".FDDWWWWWWWWWWDDF.",
                ".FDDWWWWWWWWWWDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDGGGGGGDDDDF.",
                ".FDDDGG....GGDDDF.",
                ".FDDDG......GDDDF.",
                ".FDDDGG....GGDDDF.",
                ".FDDDDGGRRGGDDDDF.",
                ".FDDDDDDRRDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDYYDF.",
                ".FDDDDDDDDDDDYYDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                ".FDDDDDDDDDDDDDDF.",
                "SSSSSSSSSSSSSSSSSS",
                "SSSSSSSSSSSSSSSSSS",
            };
            int w = rows[0].Length, h = rows.Length;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int x = 0; x < w; x++)
                {
                    Color32 c;
                    switch (rows[row][x])
                    {
                        case 'F': c = new Color32(74, 46, 32, 255); break;      // 문틀
                        case 'D': c = new Color32(138, 90, 60, 255); break;     // 문
                        case 'W': c = new Color32(255, 211, 122, 255); break;   // 창 불빛
                        case 'G': c = new Color32(62, 138, 92, 255); break;     // 리스
                        case 'R': c = new Color32(200, 80, 63, 255); break;     // 리본
                        case 'Y': c = new Color32(233, 169, 59, 255); break;    // 손잡이
                        case 'S': c = new Color32(185, 169, 143, 255); break;   // 문턱
                        default: c = new Color32(0, 0, 0, 0); break;
                    }
                    px[(h - 1 - row) * w + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();

            GameObject go = new GameObject("Door (마을로 가는 문)");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 45f);   // 18x26칸 → 약 40x58px
            sr.sortingOrder = 5;
            return sr;
        }
    }
}
