using System;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class WindowsUpdateQA
    {
        // Exercise the shipping downloader in Unity, without running or installing a release.
        public static async void Verify()
        {
            string cache = Path.Combine(Path.GetTempPath(), "batang-update-qa-" + Guid.NewGuid().ToString("N"));
            try
            {
                const string name = "BatangMaeul-Setup-x64-v1.10.0.exe";
                var asset = new JObject {
                    ["name"] = name, ["size"] = 1, ["digest"] = "sha256:" + new string('0', 64),
                    ["browser_download_url"] = "https://github.com/jaeheumra-prog/batangmaeul-unity/releases/download/v1.10.0/" + name
                };
                var release = new JObject {
                    ["tag_name"] = "v1.10.0", ["draft"] = false, ["prerelease"] = false, ["assets"] = new JArray(asset)
                };
                if (WindowsUpdate.FromRelease(release, "1.9.9") == null ||
                    WindowsUpdate.FromRelease(release, "1.10.0") != null ||
                    WindowsUpdate.FromRelease(release, "2.0.0") != null) throw new Exception("Version comparison failed");
                release["prerelease"] = true;
                if (WindowsUpdate.FromRelease(release, "1.0.0") != null) throw new Exception("Prerelease accepted");
                release["prerelease"] = false;
                asset["digest"] = null;
                if (WindowsUpdate.FromRelease(release, "1.0.0") != null) throw new Exception("Missing digest accepted");

                var candidate = await WindowsUpdate.Check("0.0.0", CancellationToken.None);
                if (candidate == null) throw new Exception("Official installer not found");
                var file = await candidate.Download(cache, null, CancellationToken.None);
                if (!File.Exists(file) || Directory.EnumerateFiles(cache, "*.partial").Any())
                    throw new Exception("Incomplete download");
                long bytes = new FileInfo(file).Length;
                File.Delete(file);
                asset["name"] = candidate.FileName;
                asset["size"] = bytes;
                // Correct URL and length, deliberately incorrect hash. No installer may remain.
                release["tag_name"] = "v" + candidate.VersionText;
                asset["browser_download_url"] = "https://github.com/jaeheumra-prog/batangmaeul-unity/releases/download/v" +
                    candidate.VersionText + "/" + candidate.FileName;
                asset["digest"] = "sha256:" + new string('0', 64);
                var invalid = WindowsUpdate.FromRelease(release, "0.0.0");
                if (invalid == null) throw new Exception("Invalid QA fixture");
                try
                {
                    await invalid.Download(cache, null, CancellationToken.None);
                    throw new Exception("Unverified installer retained");
                }
                catch (InvalidDataException) { }
                if (Directory.EnumerateFiles(cache).Any()) throw new Exception("Partial installer retained");
                Directory.Delete(cache);
                Debug.Log("UPDATE_QA_PASS official release " + candidate.VersionText);
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogError(e); EditorApplication.Exit(1); }
        }
    }
}
