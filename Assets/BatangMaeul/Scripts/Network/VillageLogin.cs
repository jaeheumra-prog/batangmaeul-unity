using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BatangMaeul
{
    public class VillageLogin : MonoBehaviour
    {
        readonly VillageApi api = new VillageApi();
        Action<ServerTeamLink> enter;
        string username = "", password = "", villageName = "", invite = "", message = "";
        int size = 5;
        JArray teams;
        bool busy, expired, entered;
        Vector2 scroll;
        ServerTeamLink link;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        WindowsUpdate update;
        float downloadProgress;
        bool downloading;
        string updateError = "";
        public bool CanPublish { get; private set; }
        bool releasePanel;
        JToken release;
        float nextReleasePoll;
        const string ReleasePath = "/admin/windows-release";

        public void Init(Action<ServerTeamLink> start)
        {
            enter = start;
            username = PlayerPrefs.GetString("village.user", "");
            api.LoginExpired += () => { expired = true; CanPublish = false; releasePanel = false; };
#if !ELF_MEETING_LAB
            if (!Application.isEditor) CheckForUpdate();
#endif
        }

        async void CheckForUpdate()
        {
            try { update = await WindowsUpdate.Check(Application.version, lifetime.Token); }
            catch (Exception ex) { Debug.LogWarning("업데이트 확인을 건너뜁니다. " + ex.GetType().Name); }
        }

        void OnDestroy() { lifetime.Cancel(); lifetime.Dispose(); }

        async void InstallUpdate()
        {
            if (downloading || update == null) return;
            downloading = true;
            updateError = "";
            downloadProgress = 0;
            var token = lifetime.Token;
            try
            {
                string cache = Path.Combine(Application.temporaryCachePath, "Updates");
                string file = await update.Download(cache, new Progress<float>(v => downloadProgress = v), token);
                token.ThrowIfCancellationRequested();
                var installer = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                    FileName = file, UseShellExecute = true, WorkingDirectory = cache
                });
                if (installer == null) throw new IOException("설치 프로그램을 열 수 없습니다.");
                installer.Dispose();
                Application.Quit();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("업데이트 설치 중단: " + ex.GetType().Name);
                updateError = "설치를 시작하지 못했어요. 다시 시도하거나 현재 버전을 사용해 주세요.";
                downloading = false;
            }
        }

        async void Run(Func<Task> action)
        {
            if (busy) return;
            busy = true;
            message = "";
            try { await action(); }
            catch (Exception e) { message = e.Message; }
            finally { busy = false; }
        }

        async Task Login(bool signup)
        {
            var credentials = new { username = username.Trim(), password };
            if (credentials.username.Length == 0 || string.IsNullOrEmpty(password))
            {
                message = credentials.username.Length == 0
                    ? (string.IsNullOrEmpty(password) ? "아이디와 비밀번호를 입력해 주세요." : "아이디를 입력해 주세요.")
                    : "비밀번호를 입력해 주세요.";
                return;
            }
            // 12/15 아이디 = 마을 이름표에 뜨는 이름 → 가입할 때 8글자까지 (쪽지·택배 이름 칸을 넘지 않게)
            if (signup && credentials.username.Length > BatangMaeul.Shared.TeamText.MaxNameLength)
            {
                message = "아이디는 " + BatangMaeul.Shared.TeamText.MaxNameLength + "글자까지 쓸 수 있어요. (마을 이름표에 그대로 떠요)";
                return;
            }
            if (signup) await api.Json("POST", "/auth/register", credentials);
            var auth = await api.Json("POST", "/auth/login", new { credentials.username, credentials.password, renewable = true });
            api.SetSession(auth);
            CanPublish = (bool?)auth["is_admin"] == true;
            password = "";
            expired = false;
            PlayerPrefs.SetString("village.user", credentials.username);
            if (!entered) teams = (JArray)await api.Json("GET", "/teams");
        }

        async Task Enter(int id, string code)
        {
            if (!link) link = gameObject.AddComponent<ServerTeamLink>();
            await link.Connect(api, id, code);
            if (!string.IsNullOrEmpty(code)) GUIUtility.systemCopyBuffer = code;
            entered = true;
            enter(link);
        }

        public void OpenReleasePanel()
        {
            if (!CanPublish || busy) return;
            releasePanel = true;
            release = null;
            Run(() => ReadRelease("GET"));
        }

        async Task ReadRelease(string method)
        {
            try { release = await api.Json(method, ReleasePath); }
            finally { nextReleasePoll = Time.realtimeSinceStartup + 5; }
        }

        bool ReleasePending => (string)release?["status"] == "queued" || (string)release?["status"] == "building";

        void Update()
        {
            if (releasePanel && !busy && !expired && ReleasePending && Time.realtimeSinceStartup >= nextReleasePoll)
                Run(() => ReadRelease("GET"));
        }

        void DrawReleasePanel()
        {
            GUILayout.Label("관리자 · GitHub 업데이트");
            GUILayout.Label("main의 최신 커밋을 Windows 앱으로 빌드해 팀원에게 배포합니다.");
            string version = (string)release?["version"];
            string status = (string)release?["status"];
            string commit = (string)release?["source_commit"];
            string text = status switch {
                "queued" => "빌드 PC 대기 중",
                "building" => "빌드 및 패키징 중 " + version,
                "published" => "배포 완료 " + version,
                "unchanged" => "이미 최신 버전입니다. " + version,
                "failed" => "배포 실패 · " + (string)release["detail"],
                "idle" => "배포 요청 없음",
                _ => "상태 확인 중"
            };
            GUILayout.Label(text);
            if (commit != null && commit.Length == 40) GUILayout.Label("커밋 " + commit.Substring(0, 8));
            GUI.enabled = !busy && release != null && !ReleasePending;
            if (GUILayout.Button("main 업데이트 배포")) Run(() => ReadRelease("POST"));
            GUI.enabled = !busy;
            if (GUILayout.Button("상태 새로고침")) Run(() => ReadRelease("GET"));
            if (status == "published" || status == "unchanged")
                if (GUILayout.Button("이 PC 업데이트 확인")) Run(async () => {
                    update = await WindowsUpdate.Check(Application.version, lifetime.Token);
                    if (update == null) message = "설치된 앱이 최신 버전이에요.";
                });
            if (GUILayout.Button("닫기")) { releasePanel = false; message = ""; }
        }

        void OnGUI()
        {
            if (update != null && !busy)
            {
                MaeulGui.Ensure();
                float width = Mathf.Min(440, Screen.width - 12);
                var font = GUI.skin.font;
                GUI.skin.font = MaeulGui.SystemFont;
                GUILayout.BeginArea(new Rect((Screen.width - width) / 2, Mathf.Max(4, (Screen.height - 190) / 2), width, 186), GUI.skin.box);
                GUILayout.Label("옆집엘프 " + update.VersionText + " 업데이트");
                GUILayout.Label(downloading ? "설치 파일 다운로드 중 · " + Mathf.RoundToInt(downloadProgress * 100) + "%" :
                    "현재 버전 " + Application.version + " · 업데이트하면 앱이 닫히고 설치 화면이 열립니다.");
                if (updateError.Length > 0) GUILayout.Label(updateError);
                GUI.enabled = !downloading;
                if (GUILayout.Button("업데이트")) InstallUpdate();
                if (GUILayout.Button("나중에")) update = null;
                GUI.enabled = true;
                GUILayout.EndArea();
                GUI.skin.font = font;
                return;
            }
            if (entered && !expired && !releasePanel) return;
            float w = Mathf.Min(Screen.width - 12, 480);
            MaeulGui.Ensure();
            var previousFont = GUI.skin.font;
            GUI.skin.font = MaeulGui.SystemFont;
            if (releasePanel) GUI.depth = -50;
            GUILayout.BeginArea(new Rect((Screen.width-w)/2, Mathf.Max(4, (Screen.height-480)/2), w, 475), GUI.skin.window);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(expired ? "다시 로그인해 주세요" : "옆집엘프");
            GUI.enabled = !busy;
            if (releasePanel) DrawReleasePanel();
            else if (teams == null || expired)
            {
                GUILayout.Label("아이디 (새로 가입할 때는 8글자까지)");
                GUI.enabled = !busy && !expired;
                username = GUILayout.TextField(username, 50);
                GUI.enabled = !busy;
                GUILayout.Label("비밀번호");
                password = GUILayout.PasswordField(password, '●');
                if (GUILayout.Button("로그인")) Run(() => Login(false));
                if (!expired && GUILayout.Button("가입하고 로그인")) Run(() => Login(true));
            }
            else
            {
                if (CanPublish && GUILayout.Button("관리자 · GitHub 업데이트")) OpenReleasePanel();
                GUILayout.Label("내 마을");
                foreach (var team in teams)
                {
                    int id = (int)team["team_id"];
                    if (GUILayout.Button((string)team["team_name"])) Run(() => Enter(id, ""));

                    if ((bool)team["is_owner"] && GUILayout.Button("이 마을 초대 코드 재발급·복사"))
                        Run(async () => {
                            var row = await api.Json("POST", "/teams/" + id + "/invite");
                            GUIUtility.systemCopyBuffer = (string)row["invite_code"];
                            message = "새 초대 코드를 복사했어요.";
                        });
                }
                GUILayout.Label("초대 코드로 참가");
                invite = GUILayout.TextField(invite, 24);
                if (GUILayout.Button("참가")) Run(async () => {
                    var row = await api.Json("POST", "/teams/join", new { invite_code = invite.Trim() });
                    await Enter((int)row["team_id"], invite.Trim());
                });
                GUILayout.Label("새 마을 이름");
                villageName = GUILayout.TextField(villageName, 50);
                GUILayout.Label("집 수   " + size);
                size = Mathf.RoundToInt(GUILayout.HorizontalSlider(size, 2, 6));
                if (GUILayout.Button("마을 만들기 · 초대 코드 복사")) Run(async () => {
                    var row = await api.Json("POST", "/teams", new { team_name = villageName.Trim(), size });
                    await Enter((int)row["team_id"], (string)row["invite_code"]);
                });
            }
            GUI.enabled = true;
            GUILayout.Label(busy ? "연결 중…" : message);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.skin.font = previousFont;
        }
    }
}
