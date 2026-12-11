// ─────────────────────────────────────────────────────────────
// MaeulSettings.cs  —  이 컴퓨터에만 저장하는 설정 (settings.json)
//
//  · 과제 모드 때 내려 둘 앱 목록 (실행 파일 이름)
//  · 내가 더한 작업 앱 목록 (브라우저처럼 기본 목록에 없는 작업 도구)
//  · "컴퓨터 켜면 같이 켜기"를 처음에 물어봤는지
//  저장 위치: Application.persistentDataPath/settings.json  (팀에 보내지 않음)
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BatangMaeul
{
    [Serializable]
    public class MaeulSettingsData
    {
        public List<string> blockedApps = new List<string>();
        public List<string> workApps = new List<string>();
        public bool autoStartAsked;
    }

    public static class MaeulSettings
    {
        static MaeulSettingsData data;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data = null; }

        public static string FilePath { get { return Path.Combine(Application.persistentDataPath, "settings.json"); } }

        public static MaeulSettingsData Data
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        static void Load()
        {
            try
            {
                if (File.Exists(FilePath)) data = JsonUtility.FromJson<MaeulSettingsData>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[마을] 설정을 못 읽어서 새로 만들어요: " + e.Message);
            }
            if (data == null) data = new MaeulSettingsData();
            if (data.blockedApps == null) data.blockedApps = new List<string>();
            if (data.workApps == null) data.workApps = new List<string>();
        }

        public static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true)); }
            catch (Exception e) { Debug.LogWarning("[마을] 설정 저장 실패: " + e.Message); }
        }

        public static bool IsBlocked(string app) { return Has(Data.blockedApps, app); }
        public static bool IsWork(string app) { return Has(Data.workApps, app); }

        public static void SetBlocked(string app, bool on)
        {
            if (Set(Data.blockedApps, app, on)) DesktopState.AddLog("과제 모드 막을 앱 " + (on ? "추가: " : "빼기: ") + app);
        }

        public static void SetWork(string app, bool on)
        {
            if (Set(Data.workApps, app, on)) DesktopState.AddLog("작업 앱 " + (on ? "추가: " : "빼기: ") + app);
        }

        static bool Has(List<string> list, string app)
        {
            if (string.IsNullOrEmpty(app)) return false;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], app, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool Set(List<string> list, string app, bool on)
        {
            if (string.IsNullOrEmpty(app)) return false;
            list.RemoveAll(x => string.Equals(x, app, StringComparison.OrdinalIgnoreCase));
            if (on) list.Add(app);
            Save();
            return true;
        }
    }
}
