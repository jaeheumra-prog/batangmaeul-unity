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

        public static void MeetingLab()
        {
            string product = PlayerSettings.productName;
            var http = PlayerSettings.insecureHttpOption;
            bool single = PlayerSettings.forceSingleInstance;
            try
            {
                PlayerSettings.productName = "옆집엘프 회의 실험실";
                PlayerSettings.forceSingleInstance = false;
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] {"Assets/BatangMaeul/Scenes/Maeul.unity"},
                    locationPathName = "Builds/MeetingLab/ElfMeetingLab.exe",
                    target = BuildTarget.StandaloneWindows64,
                    extraScriptingDefines = new[] {"ELF_MEETING_LAB"}
                });
                if (build.summary.result != BuildResult.Succeeded) throw new Exception("Meeting lab build failed");
                BuildPanel("Builds/MeetingLab/MeetingPanel", true);
            }
            finally
            {
                PlayerSettings.productName = product;
                PlayerSettings.insecureHttpOption = http;
                PlayerSettings.forceSingleInstance = single;
            }
        }

        static void BuildPanel(string output, bool lab)
        {
            using var panelBuild = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                    FileName = "dotnet",
                    Arguments = $"publish Packaging/MeetingPanel/MeetingPanel.csproj -c Release -o \"{output}\" -p:MeetingLab={lab.ToString().ToLowerInvariant()} --nologo",
                    WorkingDirectory = Directory.GetParent(Application.dataPath).FullName,
                    UseShellExecute = false, CreateNoWindow = true
                });
                panelBuild.WaitForExit();
                if (panelBuild.ExitCode != 0) throw new Exception("Meeting panel build failed");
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
            PlayerSettings.productName = "옆집엘프";
            PlayerSettings.companyName = "BatangMaeul";
            const string scene = "Assets/BatangMaeul/Scenes/Maeul.unity";
            if (!File.Exists(scene)) MaeulMainMenu.CreateMainScene();
            ElfArtTools.LinkMenu();
            UiArtTools.LinkMenu();
            AssetDatabase.SaveAssets();
            BuildWindowsPlayer(scene, "Builds/BatangMaeul/BatangMaeul.exe");
        }

        public static void WindowsPackage()
        {
            string release = Environment.GetEnvironmentVariable("BATANGMAEUL_BUILD_VERSION");
            if (!string.IsNullOrEmpty(release))
            {
                if (!Version.TryParse(release, out var version) || version.Build < 0 || version.Revision >= 0)
                    throw new ArgumentException("Expected a three-part Windows release version");
                PlayerSettings.bundleVersion = version.ToString();
            }
            string folder = "Builds/v" + PlayerSettings.bundleVersion + "/BatangMaeul";
            BuildWindowsPlayer("Assets/BatangMaeul/Scenes/Maeul.unity", folder + "/BatangMaeul.exe");
        }

        static void BuildWindowsPlayer(string scene, string target)
        {
            var report = BuildPipeline.BuildPlayer(new[] {scene}, target, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windows build failed");
            string folder = Path.GetDirectoryName(target);
            BuildPanel(Path.Combine(folder, "MeetingPanel"), false);
            File.Copy("Assets/BatangMaeul/Art/UI/Galmuri_OFL.txt", Path.Combine(folder, "Galmuri_OFL.txt"), true);
            File.Copy("Assets/Kirurobo/UniWindowController/LICENSE.md", Path.Combine(folder, "UniWindowController_LICENSE.md"), true);
        }
    }
}
