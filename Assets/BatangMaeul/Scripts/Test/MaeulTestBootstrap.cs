// ─────────────────────────────────────────────────────────────
// MaeulTestBootstrap.cs  —  빈 오브젝트에 이것 하나만 붙이면 시험 장면이 다 만들어진다
//
//  만드는 것: 창 읽기 · 상태 판단 · 과제 모드 · 창 위치 맞추기 · 발판 · 엘프 · 카메라 설정 · 시험 패널
//  (메뉴 "옆집엘프 > 2. 시험 씬 만들기"를 누르면 이 컴포넌트가 붙은 씬이 자동으로 생김)
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul
{
    [DefaultExecutionOrder(-50)]
    public class MaeulTestBootstrap : MonoBehaviour
    {
        [Header("나")]
        public string myName = "윤호";
        public Color hatColor = new Color32(217, 74, 61, 255);
        public Color tunicColor = new Color32(62, 158, 90, 255);

        [Header("작업 감지 (실행 파일 이름, .exe 빼고)")]
        public string[] workApps = { "Unity", "POWERPNT", "WINWORD", "Photoshop" };
        [Tooltip("작업 앱이 앞에 있어도 이 시간(초) 입력이 없으면 '쉬는 중'")]
        public float readingGraceSeconds = 180f;
        [Tooltip("이 시간(초) 입력이 없으면 '자리 비움'")]
        public float awaySeconds = 600f;

        [Header("과제 모드 (시험용: 메모장을 내림)")]
        public string[] blockedApps = { "Notepad" };
        [Tooltip("막는 앱이 앞에 오면 엘프가 미는 동작을 이만큼(초) 보여 주고 창을 내림")]
        public float pushSeconds = 1.2f;

        [Header("기타")]
        public int targetFps = 30;
        public float scanInterval = 0.1f;
        public bool showPlatformLines = true;

        void Awake()
        {
            Application.targetFrameRate = targetFps;
            QualitySettings.vSyncCount = 0;
            Application.runInBackground = true;

            if (!Win32.Supported)
            {
                Debug.LogWarning("[마을] 이 시험 키트는 윈도우에서만 동작해요.");
                enabled = false;
                return;
            }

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

            WorkDetector work = gameObject.AddComponent<WorkDetector>();
            work.workApps = workApps;
            work.readingGrace = readingGraceSeconds;
            work.awaySeconds = awaySeconds;

            FocusGuard guard = gameObject.AddComponent<FocusGuard>();
            guard.blockedApps = blockedApps;
            guard.pushSeconds = pushSeconds;

            WindowPlacer placer = gameObject.AddComponent<WindowPlacer>();
            PlatformBuilder platforms = gameObject.AddComponent<PlatformBuilder>();

            scanner.ScanNow();   // 첫 읽기 → 마을 길과 발판부터 만들어 둠

            // 엘프
            GameObject elfGo = new GameObject("Elf (" + myName + ")");
            ElfController elf = elfGo.AddComponent<ElfController>();
            elf.Init(myName + "(나)", hatColor, tunicColor, platforms);
            elf.UseDesktopBoost = true;   // 12/15 바탕화면 엘프 크기

            // 시험 패널
            DebugOverlay overlay = gameObject.AddComponent<DebugOverlay>();
            overlay.scanner = scanner;
            overlay.work = work;
            overlay.guard = guard;
            overlay.platforms = platforms;
            overlay.elf = elf;
            overlay.gizmos = gizmos;
            overlay.placer = placer;

            // 투명 창 (빌드에서만 실제로 켜짐)
            UniWinBridge.Setup(cam);

            DesktopState.AddLog("시작: " + (MaeulSpace.DesktopMode ? "바탕화면 모드(빌드)" : "에디터 미리보기")
                + " · 창 " + DesktopState.Current.Windows.Count + "개");
            ElfSpeech.Say("안녕! 여기가 우리 마을이야", 3f);
        }
    }
}
