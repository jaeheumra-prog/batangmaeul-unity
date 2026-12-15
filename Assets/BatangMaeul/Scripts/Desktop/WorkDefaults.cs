// ─────────────────────────────────────────────────────────────
// WorkDefaults.cs  —  늘 "작업 중"으로 보는 기본 작업 앱 (12/15)
//
//  · 이 앱이 맨 앞에 있고 3분 안에 입력이 있으면 작업 중 (지금 방식 그대로)
//  · 기본 앱은 빼지 못한다. 그 밖의 앱은 엘프 메뉴 「작업 앱 고르기…」에서 켜 둔 앱을 골라 더할 수 있다
//  · 실행 파일 이름(.exe 뺀 이름)은 작업 관리자 > 세부 정보에서 볼 수 있다. 팀이 자유롭게 늘려도 됨
// ─────────────────────────────────────────────────────────────
using System;

namespace BatangMaeul
{
    public static class WorkDefaults
    {
        public class Entry
        {
            public readonly string Label;
            public readonly string[] Keys;
            public Entry(string label, params string[] keys) { Label = label; Keys = keys; }
        }

        public static readonly Entry[] Entries =
        {
            new Entry("유니티", "Unity", "Unity Hub"),
            new Entry("VS Code", "Code"),
            new Entry("Visual Studio", "devenv"),
            new Entry("JetBrains", "rider64", "idea64", "pycharm64", "webstorm64", "clion64"),
            new Entry("파워포인트", "POWERPNT"),
            new Entry("워드", "WINWORD"),
            new Entry("엑셀", "EXCEL"),
            new Entry("한글", "Hwp"),
            new Entry("포토샵", "Photoshop"),
            new Entry("일러스트레이터", "Illustrator"),
            new Entry("프리미어 프로", "Adobe Premiere Pro"),
            new Entry("애프터 이펙트", "AfterFX"),
            new Entry("블렌더", "blender"),
            new Entry("피그마", "Figma"),
            new Entry("노션", "Notion"),
            new Entry("아크로뱃", "Acrobat"),
            new Entry("옵시디언", "Obsidian"),
            new Entry("클립 스튜디오", "CLIPStudioPaint"),
            new Entry("에이스프라이트", "Aseprite"),
        };

        public static bool Contains(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return false;
            foreach (Entry e in Entries)
                foreach (string k in e.Keys)
                    if (string.Equals(k, processName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>메뉴에 보여 줄 한 줄: "유니티 · VS Code · …"</summary>
        public static string LabelLine()
        {
            string[] names = new string[Entries.Length];
            for (int i = 0; i < Entries.Length; i++) names[i] = Entries[i].Label;
            return string.Join(" · ", names);
        }
    }
}
