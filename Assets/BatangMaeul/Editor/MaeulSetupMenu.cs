// ─────────────────────────────────────────────────────────────
// MaeulSetupMenu.cs  —  유니티 위쪽 메뉴에 "바탕화면 마을"을 추가 (에디터 전용)
//
//  1. 플레이어 설정 맞추기 : 투명 창에 필요한 설정을 한 번에 (DX11, DXGI 플립 끄기, 창 모드 등)
//  2. 시험 씬 만들기       : MaeulTest 씬을 만들고 빌드 목록에 넣음
//  3. 빌드하고 폴더 열기   : Builds/MaeulTest/BatangMaeulTest.exe 를 만들고 폴더를 열어 줌
//  설정 상태 보기          : 지금 설정이 맞는지 Console에 출력
// ─────────────────────────────────────────────────────────────
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BatangMaeul.EditorTools
{
    public static class MaeulSetupMenu
    {
        const string SceneFolder = "Assets/BatangMaeul/Scenes";
        const string ScenePath = SceneFolder + "/MaeulTest.unity";
        const string BuildPath = "Builds/MaeulTest/BatangMaeulTest.exe";

        [MenuItem("바탕화면 마을/1. 플레이어 설정 맞추기", false, 1)]
        public static void ApplyPlayerSettings()
        {
            StringBuilder log = new StringBuilder("[마을] 플레이어 설정을 맞췄어요\n");

            if (PlayerSettings.productName == "New Unity Project" || string.IsNullOrEmpty(PlayerSettings.productName))
                PlayerSettings.productName = "BatangMaeulTest";

            PlayerSettings.runInBackground = true;              log.AppendLine("· Run In Background = 켬");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; log.AppendLine("· Fullscreen Mode = Windowed");
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;              log.AppendLine("· Resizable Window = 켬");
            PlayerSettings.allowFullscreenSwitch = false;       log.AppendLine("· Allow Fullscreen Switch = 끔");
            PlayerSettings.forceSingleInstance = true;          log.AppendLine("· Force Single Instance = 켬 (두 번 켜지지 않게)");
            SetIfExists("visibleInBackground", true, log);
            SetIfExists("useFlipModelSwapchain", false, log);   // 이게 켜져 있으면 배경이 검게 나옴

            // DirectX 12는 투명 창이 안 됨 → DirectX 11만 쓰기
            BuildTarget[] targets = { BuildTarget.StandaloneWindows64, BuildTarget.StandaloneWindows };
            for (int i = 0; i < targets.Length; i++)
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(targets[i], false);
                PlayerSettings.SetGraphicsAPIs(targets[i], new[] { GraphicsDeviceType.Direct3D11 });
            }
            log.AppendLine("· Graphics API (Windows) = Direct3D11 만");

            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
            EditorUtility.DisplayDialog("바탕화면 마을", "투명 창에 필요한 플레이어 설정을 맞췄어요.\n(자세한 내용은 Console 창)", "확인");
        }

        [MenuItem("바탕화면 마을/2. 시험 씬 만들기", false, 2)]
        public static void CreateTestScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "플레이 중에는 못 만들어요. 먼저 플레이를 멈춰 주세요.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("바탕화면 마을", "MaeulTest 씬이 이미 있어요. 새로 만들까요?", "새로 만들기", "취소"))
                return;

            if (!AssetDatabase.IsValidFolder(SceneFolder))
                AssetDatabase.CreateFolder("Assets/BatangMaeul", "Scenes");

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject maeul = new GameObject("Maeul");
            maeul.AddComponent<MaeulTestBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);

            // 빌드 목록: 기존 씬은 그대로 두고, 없을 때만 맨 앞에 추가
            EditorBuildSettingsScene[] old = EditorBuildSettings.scenes;
            bool listed = Array.Exists(old, x => x.path == ScenePath);
            if (!listed)
            {
                EditorBuildSettingsScene[] list = new EditorBuildSettingsScene[old.Length + 1];
                list[0] = new EditorBuildSettingsScene(ScenePath, true);
                Array.Copy(old, 0, list, 1, old.Length);
                EditorBuildSettings.scenes = list;
            }
            Selection.activeGameObject = maeul;
            Debug.Log("[마을] 시험 씬을 만들었어요: " + ScenePath + " (빌드는 메뉴 3번이 이 씬만 따로 만듦)");
        }

        [MenuItem("바탕화면 마을/3. 빌드하고 폴더 열기", false, 3)]
        public static void BuildAndReveal()
        {
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "먼저 '2. 시험 씬 만들기'를 눌러 주세요.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = new[] { ScenePath };
            options.locationPathName = BuildPath;
            options.target = BuildTarget.StandaloneWindows64;
            options.options = BuildOptions.None;

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[마을] 빌드 성공: " + Path.GetFullPath(BuildPath));
                EditorUtility.RevealInFinder(Path.GetFullPath(BuildPath));
            }
            else
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "빌드가 실패했어요. Console 창의 빨간 글씨를 캡처해서 보내 주세요.\n결과: " + report.summary.result, "확인");
            }
        }

        [MenuItem("바탕화면 마을/설정 상태 보기", false, 20)]
        public static void ShowStatus()
        {
            StringBuilder b = new StringBuilder("[마을] 지금 설정\n");
            b.AppendLine("· Unity " + Application.unityVersion);
            b.AppendLine("· 투명 창 라이브러리(UniWindowController): " + (UniWinBridge.FindType() != null ? "있음" : "없음 ← Assets/Kirurobo 폴더 확인"));
            b.AppendLine("· Run In Background: " + PlayerSettings.runInBackground);
            b.AppendLine("· Fullscreen Mode: " + PlayerSettings.fullScreenMode);
            b.AppendLine("· DXGI 플립 모델(꺼져야 함): " + GetIfExists("useFlipModelSwapchain"));
            b.AppendLine("· 기본 그래픽 API 자동(꺼져야 함): " + PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64));
            b.AppendLine("· 그래픽 API: " + string.Join(", ", Array.ConvertAll(PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64), g => g.ToString())));
            b.AppendLine("· 빌드 대상: " + EditorUserBuildSettings.activeBuildTarget);
            Debug.Log(b.ToString());
        }

        // 유니티 버전에 따라 없을 수도 있는 설정은 이름으로 찾아서 바꾼다 (없으면 건너뜀)
        static void SetIfExists(string property, object value, StringBuilder log)
        {
            PropertyInfo p = typeof(PlayerSettings).GetProperty(property, BindingFlags.Public | BindingFlags.Static);
            if (p != null && p.CanWrite)
            {
                p.SetValue(null, value, null);
                log.AppendLine("· " + property + " = " + value);
            }
            else
            {
                log.AppendLine("· " + property + " 설정이 이 버전에 없어서 건너뜀");
            }
        }

        static string GetIfExists(string property)
        {
            PropertyInfo p = typeof(PlayerSettings).GetProperty(property, BindingFlags.Public | BindingFlags.Static);
            return p != null ? Convert.ToString(p.GetValue(null, null)) : "(이 버전엔 없음)";
        }
    }
}
