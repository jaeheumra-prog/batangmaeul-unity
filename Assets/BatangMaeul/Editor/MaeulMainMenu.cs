// ─────────────────────────────────────────────────────────────
// MaeulMainMenu.cs  —  본 앱 씬 만들기 / 본 앱 빌드 (에디터 전용)
//
//  바탕화면 마을 > 본 앱: 씬 만들기          → Assets/BatangMaeul/Scenes/Maeul.unity
//  바탕화면 마을 > 본 앱: 빌드하고 폴더 열기  → Builds/BatangMaeul/BatangMaeul.exe
//  (1주차 시험 씬·빌드 메뉴는 그대로 둠)
// ─────────────────────────────────────────────────────────────
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class MaeulMainMenu
    {
        const string SceneFolder = "Assets/BatangMaeul/Scenes";
        const string ScenePath = SceneFolder + "/Maeul.unity";
        const string BuildPath = "Builds/BatangMaeul/BatangMaeul.exe";

        [MenuItem("바탕화면 마을/본 앱: 씬 만들기", false, 30)]
        public static void CreateMainScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "플레이 중에는 못 만들어요. 먼저 플레이를 멈춰 주세요.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("바탕화면 마을", "Maeul 씬이 이미 있어요. 새로 만들까요?", "새로 만들기", "취소"))
                return;

            if (!AssetDatabase.IsValidFolder(SceneFolder)) AssetDatabase.CreateFolder("Assets/BatangMaeul", "Scenes");

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject root = new GameObject("Maeul");
            root.AddComponent<MaeulMainBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = root;

            // 빌드 목록 맨 앞에 넣기 (다른 씬은 그대로)
            EditorBuildSettingsScene[] old = EditorBuildSettings.scenes;
            if (!Array.Exists(old, x => x.path == ScenePath))
            {
                EditorBuildSettingsScene[] list = new EditorBuildSettingsScene[old.Length + 1];
                list[0] = new EditorBuildSettingsScene(ScenePath, true);
                Array.Copy(old, 0, list, 1, old.Length);
                EditorBuildSettings.scenes = list;
            }
            Debug.Log("[마을] 본 앱 씬을 만들었어요: " + ScenePath + " · ▶ Play 를 누르세요");
        }

        [MenuItem("바탕화면 마을/본 앱: 빌드하고 폴더 열기", false, 31)]
        public static void BuildMain()
        {
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "먼저 '본 앱: 씬 만들기'를 눌러 주세요.", "확인");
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
                // 글꼴(갈무리11) 라이선스는 앱과 함께 배포해야 함 (SIL OFL 1.1) → exe 옆에 복사
                string ofl = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/BatangMaeul/Art/UI/Galmuri_OFL.txt");
                if (File.Exists(ofl))
                    File.Copy(ofl, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(BuildPath)), "Galmuri_OFL.txt"), true);
                EditorUtility.RevealInFinder(Path.GetFullPath(BuildPath));
            }
            else
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "빌드가 실패했어요. Console 창의 빨간 글씨를 캡처해서 보내 주세요.\n결과: " + report.summary.result, "확인");
            }
        }
    }
}
