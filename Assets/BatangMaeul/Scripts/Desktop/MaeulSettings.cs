// ─────────────────────────────────────────────────────────────
// MaeulSettings.cs  —  이 컴퓨터에만 저장하는 설정 (settings.json)
//
//  · 과제 모드 때 내려 둘 앱 목록 (실행 파일 이름)
//  · 내가 더한 작업 앱 목록 (브라우저처럼 기본 목록에 없는 작업 도구)
//  · "컴퓨터 켜면 같이 켜기"를 처음에 물어봤는지
//  · 12/13: 과제 모드 기본 차단 목록(유튜브·게임)을 넣었는지, 마을·엘프 크기 단계, 엘프 꾸미기 창을 처음에 보여 줬는지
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
        public bool defaultBlockedAdded;   // 12/13: 기본 차단 목록을 한 번 넣었는지 (빼도 다시 안 넣음)
        public int sizeStep;               // 12/13: 마을·엘프 크기 -1 작게 · 0 보통 · 1 크게 (예전 파일엔 없음 → 0 = 보통)
        public bool lookAsked;             // 12/13: 처음 켤 때 엘프 꾸미기 창을 보여 줬는지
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
            if (!data.defaultBlockedAdded)
            {
                // 12/13: 처음 한 번 유튜브·게임 등을 막을 목록에 넣어 둔다 (체크된 채로 시작, 고르기 창에서 뺄 수 있음)
                foreach (string key in FocusDefaults.AllKeys())
                    if (!Has(data.blockedApps, key)) data.blockedApps.Add(key);
                data.defaultBlockedAdded = true;
                Save();
            }
        }

        public static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true)); }
            catch (Exception e) { Debug.LogWarning("[마을] 설정 저장 실패: " + e.Message); }
        }

        public static bool IsBlocked(string app) { return Has(Data.blockedApps, app); }

        /// <summary>12/13: 앞에 있는 창이 막을 대상인지. 실행 파일 이름 또는 "title:…" 항목(브라우저 창 제목)으로 본다.
        /// 맞으면 그 항목 이름(보여 주기용)을 돌려주고, 아니면 null</summary>
        public static string BlockedMatch(string app, string title)
        {
            if (IsBlocked(app)) return app;
            List<string> list = Data.blockedApps;
            for (int i = 0; i < list.Count; i++)
                if (FocusDefaults.TitleMatches(list[i], app, title)) return FocusDefaults.Display(list[i]);
            return null;
        }

        /// <summary>기본 목록 한 줄(예: 리그 오브 레전드 = 실행 파일 3개)이 켜져 있는지: 하나라도 막고 있으면 켜짐</summary>
        public static bool IsEntryBlocked(FocusDefaults.Entry e)
        {
            foreach (string k in e.Keys) if (IsBlocked(k)) return true;
            return false;
        }

        public static void SetEntryBlocked(FocusDefaults.Entry e, bool on)
        {
            foreach (string k in e.Keys) Data.blockedApps.RemoveAll(x => string.Equals(x, k, StringComparison.OrdinalIgnoreCase));
            if (on) Data.blockedApps.AddRange(e.Keys);
            Save();
            DesktopState.AddLog("과제 모드 막을 앱 " + (on ? "추가: " : "빼기: ") + e.Label);
        }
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
