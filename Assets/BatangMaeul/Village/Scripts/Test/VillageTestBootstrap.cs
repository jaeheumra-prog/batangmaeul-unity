// ─────────────────────────────────────────────────────────────
// VillageTestBootstrap.cs  —  마을 시험 씬 조립 (빈 오브젝트에 이것 하나)
//
//  가짜 팀원(MockTeamLink) + 가짜 바탕화면 엘프(FakeDesktopElf) + 마을 띠(VillageStrip)를 만들고
//  MaeulLinks 에 꽂는다. 본 씬에서는 윤호가 같은 자리에 진짜 것들을 꽂는다.
//  (메뉴 "바탕화면 마을 > 파트너: 마을 시험 씬 만들기" 를 누르면 이게 붙은 씬이 생김)
// ─────────────────────────────────────────────────────────────
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul.Village
{
    [DefaultExecutionOrder(-60)]
    public class VillageTestBootstrap : MonoBehaviour
    {
        public bool showExampleButtons = true;

        void Awake()
        {
            Application.targetFrameRate = 30;
            QualitySettings.vSyncCount = 0;
            Application.runInBackground = true;

            // 화면 크기와 작업 영역 (윈도우가 아니면 1920x1080으로 가정)
            PxRect mon, work;
            int dpi;
            using (Win32.PhysicalPixels()) Win32.PrimaryMonitor(out mon, out work, out dpi);
            MaeulSpace.Monitor = mon;
            MaeulSpace.WorkArea = work;
            MaeulSpace.UiScale = Mathf.Clamp(dpi / 96f, 1f, 3f);

            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>();
            }
            cam.gameObject.AddComponent<VillageTestCamera>();
            FakeTaskbar(work);

            MockTeamLink mock = gameObject.AddComponent<MockTeamLink>();
            mock.Init();
            MaeulLinks.Team = mock;
            gameObject.AddComponent<TogetherClock>();   // 12/11: 함께한 시간 30분 → 전구 (윤호)

            MaeulLinks.DesktopElf = gameObject.AddComponent<FakeDesktopElf>();

            new GameObject("VillageStrip").AddComponent<VillageStrip>();   // Awake에서 MaeulLinks.Village 에 스스로 꽂힘

            if (showExampleButtons) gameObject.AddComponent<VillageExampleButtons>();
        }

        // 작업 표시줄 자리를 어둡게 칠해 두면 띠 위치가 실제와 비슷하게 보인다
        static void FakeTaskbar(PxRect work)
        {
            Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, Color.white); t.Apply();
            GameObject go = new GameObject("Fake Taskbar");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 1f), 1f);
            sr.color = new Color(0.05f, 0.07f, 0.14f, 1f);
            sr.sortingOrder = -1;
            go.transform.position = new Vector3(MaeulSpace.ToWorldX(work.CenterX), MaeulSpace.GroundY, 0f);
            go.transform.localScale = new Vector3(work.Width / MaeulSpace.PPU, 0.48f, 1f);
        }
    }
}
