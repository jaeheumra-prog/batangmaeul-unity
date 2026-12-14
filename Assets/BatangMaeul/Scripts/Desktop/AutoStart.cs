// ─────────────────────────────────────────────────────────────
// AutoStart.cs  —  "컴퓨터 켜면 같이 켜기" (윈도우 시작 프로그램 등록)
//
//  · 현재 사용자 레지스트리의 Run 목록에 이 앱의 .exe 경로를 적는다
//    HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run  →  BatangMaeul = "C:\...\BatangMaeul.exe"
//  · 관리자 권한이 필요 없고, 작업 관리자 > 시작 앱 에서도 끌 수 있다
//  · 빌드에서만 동작한다 (에디터에서 켜면 유니티 에디터가 등록돼 버리니까)
//  · 앱 폴더를 옮기면 다음 실행 때 경로를 새로 적는다. 폴더를 지울 거면 먼저 메뉴에서 끄기
// ─────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace BatangMaeul
{
    public static class AutoStart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
#if ELF_MEETING_LAB
        const string ValueName = "ElfMeetingLab";
#else
        const string ValueName = "BatangMaeul";
#endif

        /// <summary>바꿀 수 있는지 (빌드된 앱에서만)</summary>
        public static bool Supported { get { return MaeulSpace.DesktopMode; } }

        public static bool IsOn()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!Supported) return false;
            IntPtr key;
            if (RegOpenKeyExW(HKEY_CURRENT_USER, RunKey, 0, KEY_QUERY_VALUE, out key) != 0) return false;
            try
            {
                int type, size = 0;
                return RegQueryValueExW(key, ValueName, IntPtr.Zero, out type, null, ref size) == 0 && size > 0;
            }
            finally { RegCloseKey(key); }
#else
            return false;
#endif
        }

        /// <summary>켜거나 끈다. 성공하면 true</summary>
        public static bool Set(bool on)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!Supported) return false;
            IntPtr key;
            if (RegOpenKeyExW(HKEY_CURRENT_USER, RunKey, 0, KEY_QUERY_VALUE | KEY_SET_VALUE, out key) != 0)
            {
                DesktopState.AddLog("시작 프로그램: 레지스트리를 못 열었어요");
                return false;
            }
            try
            {
                int result;
                if (on)
                {
                    string exe = ExePath();
                    if (string.IsNullOrEmpty(exe)) return false;
                    byte[] bytes = Encoding.Unicode.GetBytes("\"" + exe + "\"\0");
                    result = RegSetValueExW(key, ValueName, 0, REG_SZ, bytes, bytes.Length);
                }
                else
                {
                    result = RegDeleteValueW(key, ValueName);
                    if (result == ERROR_FILE_NOT_FOUND) result = 0;
                }
                DesktopState.AddLog("시작 프로그램 " + (on ? "등록" : "해제") + (result == 0 ? "" : " 실패 (코드 " + result + ")"));
                return result == 0;
            }
            finally { RegCloseKey(key); }
#else
            return false;
#endif
        }

        /// <summary>켜져 있으면 지금 .exe 경로로 다시 적는다 (폴더를 옮겼을 때 대비)</summary>
        public static void RefreshPath()
        {
            if (IsOn()) Set(true);
        }

        public static string ExePath()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            StringBuilder sb = new StringBuilder(1024);
            uint n = GetModuleFileNameW(IntPtr.Zero, sb, sb.Capacity);
            return n > 0 ? sb.ToString() : null;
#else
            return null;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        static readonly IntPtr HKEY_CURRENT_USER = new IntPtr(unchecked((int)0x80000001));
        const int KEY_QUERY_VALUE = 0x0001, KEY_SET_VALUE = 0x0002, REG_SZ = 1, ERROR_FILE_NOT_FOUND = 2;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegOpenKeyExW(IntPtr hKey, string subKey, int options, int samDesired, out IntPtr result);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryValueExW(IntPtr hKey, string valueName, IntPtr reserved, out int type, byte[] data, ref int dataSize);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegSetValueExW(IntPtr hKey, string valueName, int reserved, int type, byte[] data, int dataSize);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegDeleteValueW(IntPtr hKey, string valueName);

        [DllImport("advapi32.dll")]
        static extern int RegCloseKey(IntPtr hKey);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern uint GetModuleFileNameW(IntPtr module, StringBuilder fileName, int size);
#endif
    }
}
