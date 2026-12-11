using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class NetworkEditorQA
    {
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
