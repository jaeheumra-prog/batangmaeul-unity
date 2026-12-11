using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class NetworkBuild
    {
        public static void BuildAndVerifyPlayers()
        {
            Windows();
            BuildQA();
        }

        public static void BuildQA()
        {
            bool previous = PlayerSettings.forceSingleInstance;
            var oldHttp = PlayerSettings.insecureHttpOption;
            try
            {
                PlayerSettings.forceSingleInstance = false;
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] {"Assets/BatangMaeul/Scenes/Maeul.unity"},
                    locationPathName = "Builds/PairQA/PairQA.exe",
                    target = BuildTarget.StandaloneWindows64,
                    extraScriptingDefines = new[] {"ELF_NETWORK_QA"}
                });
                if (report.summary.result != BuildResult.Succeeded) throw new Exception("QA build failed");
            }
            finally { PlayerSettings.forceSingleInstance = previous; PlayerSettings.insecureHttpOption = oldHttp; }
        }

        public static void Windows()
        {
            MaeulSetupMenu.ApplyPlayerSettings();
            PlayerSettings.productName = "BatangMaeul";
            PlayerSettings.companyName = "BatangMaeul";
            const string scene = "Assets/BatangMaeul/Scenes/Maeul.unity";
            if (!File.Exists(scene)) MaeulMainMenu.CreateMainScene();
            ElfArtTools.LinkMenu();
            UiArtTools.LinkMenu();
            AssetDatabase.SaveAssets();
            const string target = "Builds/BatangMaeul/BatangMaeul.exe";
            var report = BuildPipeline.BuildPlayer(new[] {scene}, target, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windows build failed");
            string folder = Path.GetDirectoryName(target);
            File.Copy("Assets/BatangMaeul/Art/UI/Galmuri_OFL.txt", Path.Combine(folder, "Galmuri_OFL.txt"), true);
            File.Copy("Assets/Kirurobo/UniWindowController/LICENSE.md", Path.Combine(folder, "UniWindowController_LICENSE.md"), true);
        }
    }
}
