#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace BatangMaeul
{
    static class LegacyProfile
    {
        static readonly IntPtr CurrentUser = new IntPtr(unchecked((int)0x80000001));
        const string OldKey = @"Software\BatangMaeul\BatangMaeul";
        const string NewKey = @"Software\BatangMaeul\옆집엘프";

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegOpenKeyExW(IntPtr root, string path, int options, int access, out IntPtr key);
        [DllImport("advapi32.dll")]
        static extern int RegCloseKey(IntPtr key);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegEnumValueW(IntPtr key, uint index, StringBuilder name, ref uint length,
            IntPtr reserved, out uint type, IntPtr data, out uint bytes);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int SHGetValueW(IntPtr root, string path, string name, out uint type, [Out] byte[] data, ref uint bytes);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int SHSetValueW(IntPtr root, string path, string name, uint type, byte[] data, uint bytes);

        static void CopyPreferences()
        {
            int status = RegOpenKeyExW(CurrentUser, OldKey, 0, 1, out var key);
            if (status == 2) return;
            if (status != 0) throw new Win32Exception(status);
            try
            {
                var buffer = new StringBuilder(16384);
                for (uint index = 0; ; index++)
                {
                    uint length = (uint)buffer.Capacity;
                    status = RegEnumValueW(key, index, buffer, ref length, IntPtr.Zero, out _, IntPtr.Zero, out uint bytes);
                    if (status == 259) break; // ERROR_NO_MORE_ITEMS
                    if (status != 0) throw new Win32Exception(status);
                    string name = buffer.ToString();
                    if (!(name.StartsWith("village.", StringComparison.Ordinal) ||
                          name.StartsWith("maeul.", StringComparison.Ordinal) ||
                          name.StartsWith("BatangMaeul.Deadline.", StringComparison.Ordinal))) continue;
                    uint existingSize = 0;
                    status = SHGetValueW(CurrentUser, NewKey, name, out _, null, ref existingSize);
                    if (status == 0) continue;
                    if (status != 2) throw new Win32Exception(status);
                    var data = new byte[bytes];
                    status = SHGetValueW(CurrentUser, OldKey, name, out uint type, data, ref bytes);
                    if (status != 0) throw new Win32Exception(status);
                    status = SHSetValueW(CurrentUser, NewKey, name, type, data, bytes);
                    if (status != 0) throw new Win32Exception(status);
                }
            }
            finally { RegCloseKey(key); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ImportOnce()
        {
            const string done = "maeul.profileImported";
            if (Application.productName != "옆집엘프" || PlayerPrefs.HasKey(done)) return;
            try
            {
                string destination = Application.persistentDataPath;
                string legacy = Path.Combine(Directory.GetParent(destination).FullName, "BatangMaeul");
                foreach (string name in new[] { "settings.json", "my_log.txt" })
                {
                    string oldFile = Path.Combine(legacy, name), newFile = Path.Combine(destination, name);
                    if (File.Exists(oldFile) && !File.Exists(newFile)) File.Copy(oldFile, newFile);
                }
                CopyPreferences();
                PlayerPrefs.SetInt(done, 1);
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("이전 앱 설정 가져오기: " + e.GetType().Name); }
        }
    }
}
#endif
