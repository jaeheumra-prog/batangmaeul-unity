// ─────────────────────────────────────────────────────────────
// MaeulMainBootstrap.cs  —  본 앱 조립 (빈 오브젝트에 이것 하나)
//
//  바탕화면 쪽(윤호)   : 창 읽기 · 상태 판단 · 과제 모드 · 창 위치 · 발판 · 엘프 · 문 · 메뉴 · 상태 올리기
//  마을 띠(파트너)     : VillageStrip  (파트너가 보낸 Village 폴더로 바꿔 끼우면 그대로 연결됨)
//  팀 데이터           : 진짜 연결(서버 또는 4대 연결)이 생기기 전까지 MockTeamLink(가짜 팀원)
//
//  메뉴 "바탕화면 마을 > 본 앱: 씬 만들기" 를 누르면 이게 붙은 씬(Maeul.unity)이 생긴다.
// ─────────────────────────────────────────────────────────────
using BatangMaeul.Shared;
using BatangMaeul.Village;
using UnityEngine;

namespace BatangMaeul
{
    [DefaultExecutionOrder(-50)]
    public class MaeulMainBootstrap : MonoBehaviour
    {
        [Header("나")]
        public string myName = "윤호";
        public Color hatColor = new Color32(200, 80, 63, 255);
        public Color tunicColor = new Color32(62, 158, 90, 255);

        [Header("팀 (진짜 연결 전까지 가짜 팀원)")]
        public bool showMockPanel = true;

        [Header("작업 감지 (실행 파일 이름, .exe 빼고)")]
        public string[] workApps = { "Unity", "POWERPNT", "WINWORD", "EXCEL", "Photoshop", "Code", "devenv", "Hwp" };
        [Tooltip("작업 앱이 앞에 있어도 이 시간(초) 입력이 없으면 '쉬는 중'")]
        public float readingGraceSeconds = 180f;
        [Tooltip("이 시간(초) 입력이 없으면 '자리 비움'")]
        public float awaySeconds = 600f;

        [Header("엘프 집과 문")]
        public bool restAtHome = true;
        [Tooltip("쉬는 중이 이 시간(초) 넘게 이어지면 집에 들어감")]
        public float restHomeDelay = 20f;
        [Range(0.03f, 0.97f)] public float doorX = 0.16f;

        [Header("과제 모드")]
        [Tooltip("막는 앱이 앞에 오면 엘프가 미는 동작을 이만큼(초) 보여 주고 창을 내림")]
        public float pushSeconds = 1.2f;

        [Header("기타")]
        public int targetFps = 30;
        public float scanInterval = 0.1f;
        public bool showPlatformLines = false;
        public bool showDebugPanel = false;

        void Awake()
        {
            Application.targetFrameRate = targetFps;
            QualitySettings.vSyncCount = 0;
            Application.runInBackground = true;

            if (!Win32.Supported)
            {
                Debug.LogWarning("[마을] 바탕화면 마을은 윈도우에서만 동작해요.");
                enabled = false;
                return;
            }

#if ELF_NETWORK_QA
            gameObject.AddComponent<NetworkPairQA>();
#else
            gameObject.AddComponent<VillageLogin>().Init(StartVillage);
#endif
        }

        void StartVillage(ServerTeamLink team)
        {
            MaeulLinks.Team = team;
            MemberState self = team.GetMember(team.MyId);
            myName = self.Name;
            hatColor = self.HatColor;
            // 카메라
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>();
            }
            cam.gameObject.AddComponent<PixelCamera>();
            MaeulGizmos gizmos = cam.gameObject.AddComponent<MaeulGizmos>();
            gizmos.showPlatforms = showPlatformLines;

            // 바탕화면 읽기
            DesktopScanner scanner = gameObject.AddComponent<DesktopScanner>();
            scanner.interval = scanInterval;

            FocusGuard guard = gameObject.AddComponent<FocusGuard>();
            guard.useSavedList = true;
            guard.pushSeconds = pushSeconds;

            WorkDetector work = gameObject.AddComponent<WorkDetector>();
            work.workApps = workApps;
            work.readingGrace = readingGraceSeconds;
            work.awaySeconds = awaySeconds;
            work.guard = guard;
            work.useSavedList = true;

            WindowPlacer placer = gameObject.AddComponent<WindowPlacer>();
            PlatformBuilder platforms = gameObject.AddComponent<PlatformBuilder>();

            scanner.ScanNow();   // 화면 크기와 작업 영역을 먼저 읽어 둠 (마을 띠가 이걸 씀)

            // 팀 데이터 (진짜 연결이 생기면 이 세 줄만 바꾼다)
            // 온라인 팀의 첫 스냅샷을 받은 뒤 마을을 만든다.
            gameObject.AddComponent<TogetherClock>();   // 함께한 시간: 둘 이상 같이 30분 → 전구

            // 마을 띠 (파트너 것, Awake에서 MaeulLinks.Village 에 스스로 꽂힘)
            new GameObject("VillageStrip").AddComponent<VillageStrip>();

            // 엘프
            GameObject elfGo = new GameObject("Elf (" + myName + ")");
            ElfController elf = elfGo.AddComponent<ElfController>();
            elf.Init(myName + "(나)", hatColor, tunicColor, platforms);

            MyStatusLink status = gameObject.AddComponent<MyStatusLink>();

            DesktopElf desktopElf = gameObject.AddComponent<DesktopElf>();   // Awake에서 MaeulLinks.DesktopElf 에 꽂힘
            desktopElf.elf = elf;
            desktopElf.platforms = platforms;
            desktopElf.status = status;
            desktopElf.guard = guard;
            desktopElf.doorX = doorX;
            desktopElf.restAtHome = restAtHome;
            desktopElf.restHomeDelay = restHomeDelay;

            // 시험 패널 (엘프 메뉴에서 켜고 끔)
            DebugOverlay overlay = gameObject.AddComponent<DebugOverlay>();
            overlay.scanner = scanner;
            overlay.work = work;
            overlay.guard = guard;
            overlay.platforms = platforms;
            overlay.elf = elf;
            overlay.gizmos = gizmos;
            overlay.placer = placer;
            overlay.enabled = showDebugPanel;

            ElfMenu menu = gameObject.AddComponent<ElfMenu>();
            menu.elf = elf;
            menu.desktopElf = desktopElf;
            menu.status = status;
            menu.guard = guard;
            menu.work = work;
            menu.debugPanel = overlay;

            // 투명 창 + 파일 놓기 (빌드에서만 실제로 켜짐)
            UniWinBridge.Setup(cam);

            // 컴퓨터 켜면 같이 켜기: 켜져 있으면 지금 경로로 다시 적어 둠
            if (AutoStart.Supported) AutoStart.RefreshPath();

            DesktopState.AddLog("본 앱 시작: " + (MaeulSpace.DesktopMode ? "바탕화면 모드(빌드)" : "에디터 미리보기")
                + " · 팀: " + team.TeamName + " · 마을 띠: " + (MaeulLinks.Village != null ? "있음" : "없음"));
            ElfSpeech.Say("안녕! 오른쪽 클릭하면 메뉴가 나와", 3.5f);
        }
    }
}
