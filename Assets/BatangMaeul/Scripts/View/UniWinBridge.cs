// ─────────────────────────────────────────────────────────────
// UniWinBridge.cs  —  투명 창 라이브러리(UniWindowController)를 켜 주는 연결부
//
//  · 라이브러리가 프로젝트에 없어도 컴파일 에러가 나지 않도록 "이름으로 찾아서" 쓴다.
//  · 빌드에서만 켠다. 에디터에서 켜면 유니티 에디터 창이 맨 위에 고정돼 버려서 일부러 끔.
//  · 켜는 설정: 투명 ON, 항상 위 ON, 클릭 통과 자동 판정 = 불투명도(Opacity), 기준 0.5
//    → 엘프·패널처럼 진하게 그려진 곳만 클릭되고, 나머지는 뒤의 창으로 클릭이 넘어간다.
//  · 2주차: 파일 놓기 켜기. 엘프(진하게 그려진 곳)에 파일을 끌어다 놓으면 FilesDropped 알림
// ─────────────────────────────────────────────────────────────
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Scripting;

namespace BatangMaeul
{
    public static class UniWinBridge
    {
        public const string TypeName = "Kirurobo.UniWindowController";

        public static string Status = "확인 전";
        public static bool Found { get; private set; }
        public static bool Active { get; private set; }

        static Component instance;

        /// <summary>우리 창에 파일을 끌어다 놓았을 때 (파일 경로들)</summary>
        public static event Action<string[]> FilesDropped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Status = "확인 전"; Found = false; Active = false; instance = null; FilesDropped = null; }

        public static Type FindType()
        {
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                Type t = all[i].GetType(TypeName, false);
                if (t != null) return t;
            }
            return null;
        }

        public static void Setup(Camera cam)
        {
            Type t = FindType();
            if (t == null)
            {
                Status = "없음 → 투명 창이 안 돼요 (Assets/Kirurobo 폴더가 있는지 확인)";
                DesktopState.AddLog("UniWindowController " + Status);
                return;
            }
            Found = true;

            if (Application.isEditor)
            {
                Status = "있음 (에디터에서는 일부러 꺼 둠, 빌드에서 켜짐)";
                return;
            }

            // 새 오브젝트에 붙인다. (장면에 프리팹이 이미 있으면 그쪽이 남고 이건 스스로 지워짐)
            GameObject go = new GameObject("UniWindowController (자동)");
            Component added = go.AddComponent(t);
            PropertyInfo currentProp = t.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            Component current = currentProp != null ? currentProp.GetValue(null, null) as Component : null;
            instance = current != null ? current : added;
            if (instance == null)
            {
                Status = "붙이기 실패";
                DesktopState.AddLog("UniWindowController " + Status);
                return;
            }

            MethodInfo setCamera = t.GetMethod("SetCamera", BindingFlags.Public | BindingFlags.Instance);
            if (setCamera != null && cam != null) setCamera.Invoke(instance, new object[] { cam });

            Set("isHitTestEnabled", true);
            SetEnum("hitTestType", "Opacity");
            Set("opacityThreshold", 0.5f);
            Set("isTopmost", true);
            Set("isTransparent", true);
            HookFileDrop(t);

            Active = true;
            Status = "켜짐 (투명 · 항상 위 · 클릭 통과)";
            DesktopState.AddLog("UniWindowController " + Status);
        }

        static void HookFileDrop(Type t)
        {
            try
            {
                EventInfo ev = t.GetEvent("OnDropFiles", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo handler = typeof(UniWinBridge).GetMethod("HandleDrop", BindingFlags.NonPublic | BindingFlags.Static);
                if (ev == null || handler == null)
                {
                    DesktopState.AddLog("UniWindowController 파일 놓기 알림을 못 찾음");
                    return;
                }
                ev.AddEventHandler(instance, Delegate.CreateDelegate(ev.EventHandlerType, handler));
                Set("allowDropFiles", true);
            }
            catch (Exception e)
            {
                DesktopState.AddLog("파일 놓기 연결 실패: " + e.Message);
            }
        }

        [Preserve]
        static void HandleDrop(string[] files)
        {
            if (files == null || files.Length == 0) return;
            DesktopState.AddLog("파일 놓기: " + files.Length + "개");
            if (FilesDropped != null) FilesDropped(files);
        }

        static void Set(string name, object value)
        {
            Type t = instance.GetType();
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(instance, value, null); return; }
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) { f.SetValue(instance, value); return; }
            DesktopState.AddLog("UniWindowController 설정 이름을 못 찾음: " + name);
        }

        static void SetEnum(string name, string valueName)
        {
            Type t = instance.GetType();
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null && f.FieldType.IsEnum) { f.SetValue(instance, Enum.Parse(f.FieldType, valueName)); return; }
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite && p.PropertyType.IsEnum) { p.SetValue(instance, Enum.Parse(p.PropertyType, valueName), null); return; }
            DesktopState.AddLog("UniWindowController 설정 이름을 못 찾음: " + name);
        }
    }
}
