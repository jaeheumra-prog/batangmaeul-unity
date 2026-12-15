using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class NetworkEditorQA
    {
        public static async void VerifySessionRenewal()
        {
            try
            {
                var api = new VillageApi("http://127.0.0.1:18091");
                var user = new { username = Guid.NewGuid().ToString("N").Substring(0, 8), password = Guid.NewGuid().ToString("N") };
                await api.Json("POST", "/auth/register", user);
                var auth = await api.Json("POST", "/auth/login", new { user.username, user.password, renewable = true });
                if (string.IsNullOrEmpty((string)auth["refresh_token"])) throw new Exception("No renewal token");
                int prompts = 0;
                api.LoginExpired += () => prompts++;
                // Simulate waking after expiry, then a rejected token before the local deadline.
                foreach (var seconds in new[] {0, 1800})
                {
                    auth["access_token"] = "expired-test-access";
                    auth["expires_in"] = seconds;
                    api.SetSession(auth);
                    var profiles = await Task.WhenAll(api.Json("GET", "/users/me"), api.Json("GET", "/users/me"));
                    foreach (var profile in profiles)
                        if ((string)profile["username"] != user.username) throw new Exception("Wrong renewed identity");
                }
                if (prompts != 0) throw new Exception("Valid session prompted for login");
                auth["refresh_token"] = "expired-test-session";
                api.SetSession(auth);
                try { await api.Json("GET", "/users/me"); throw new Exception("Expired session accepted"); }
                catch (System.IO.IOException) { }
                if (prompts != 1) throw new Exception("Expected one login prompt");
                Debug.Log("SESSION_RENEWAL_QA_PASS");
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex); EditorApplication.Exit(1); }
        }

        public static async void Verify()
        {
            try {
                string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "elf-pair-" + Guid.NewGuid().ToString("N"));
                System.IO.Directory.CreateDirectory(folder);
                Environment.SetEnvironmentVariable("ELF_QA_DIR", folder);
                var first = new GameObject("QA A").AddComponent<NetworkPairQA>();
                var second = new GameObject("QA B").AddComponent<NetworkPairQA>();
                await Task.WhenAll(first.Run("A"), second.Run("B"));
                Debug.Log("Unity client pair passed");
                EditorApplication.Exit(0);
            } catch (Exception ex) {
                Debug.LogError(ex);
                EditorApplication.Exit(1);
            }
        }
    }
}
