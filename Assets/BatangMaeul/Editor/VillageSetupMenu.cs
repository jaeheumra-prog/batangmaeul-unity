// ─────────────────────────────────────────────────────────────
// VillageSetupMenu.cs  —  "바탕화면 마을 > 파트너: 마을 시험 씬 만들기" 메뉴 (에디터 전용)
// ─────────────────────────────────────────────────────────────
using System.IO;
using BatangMaeul.Village;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class VillageSetupMenu
    {
        const string SceneFolder = "Assets/BatangMaeul/Village/Scenes";
        const string ScenePath = SceneFolder + "/VillageTest.unity";

        [MenuItem("바탕화면 마을/파트너: 마을 시험 씬 만들기", false, 10)]
        public static void CreateVillageScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "플레이 중에는 못 만들어요. 먼저 플레이를 멈춰 주세요.", "확인");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("바탕화면 마을", "VillageTest 씬이 이미 있어요. 새로 만들까요?", "새로 만들기", "취소"))
                return;

            if (!AssetDatabase.IsValidFolder(SceneFolder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/BatangMaeul/Village")) AssetDatabase.CreateFolder("Assets/BatangMaeul", "Village");
                AssetDatabase.CreateFolder("Assets/BatangMaeul/Village", "Scenes");
            }

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject root = new GameObject("VillageTest");
            root.AddComponent<VillageTestBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = root;
            Debug.Log("[마을] 마을 시험 씬을 만들었어요: " + ScenePath + " · ▶ Play 를 누르세요");
        }
    }
}
