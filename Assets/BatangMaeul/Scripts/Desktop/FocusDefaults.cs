// ─────────────────────────────────────────────────────────────
// FocusDefaults.cs  —  과제 모드 기본 차단 목록 (12/13)
//
//  · 처음 켜면 아래 목록이 전부 "막음"으로 체크된 채 시작한다 (MaeulSettings가 한 번만 넣음).
//    엘프 메뉴 '막을 앱 고르기…'에서 하나씩 뺄 수 있고, 뺀 건 다시 넣지 않는다.
//  · 두 가지 방법으로 알아본다
//     - 실행 파일 이름 (게임·런처): "LeagueClientUx" 처럼 .exe 뺀 이름
//     - 창 제목 (영상 사이트): "title:YouTube" → 브라우저 창 제목에 YouTube가 들어 있으면 막음
//       (브라우저 자체는 과제에도 쓰니까 통째로 막지 않는다. 다른 탭으로 바꾸면 안 막힘)
//  · 목록은 팀이 자유롭게 고쳐도 된다. 실행 파일 이름은 작업 관리자 > 세부 정보에서 볼 수 있다.
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace BatangMaeul
{
    public static class FocusDefaults
    {
        public const string TitlePrefix = "title:";

        public class Entry
        {
            public readonly string Label;
            public readonly string[] Keys;
            public Entry(string label, params string[] keys) { Label = label; Keys = keys; }
        }

        public static readonly Entry[] Entries =
        {
            new Entry("유튜브 (브라우저 탭)", "title:YouTube"),
            new Entry("넷플릭스 (브라우저 탭)", "title:Netflix"),
            new Entry("치지직 (브라우저 탭)", "title:치지직", "title:CHZZK"),
            new Entry("트위치 (브라우저 탭)", "title:Twitch"),
            new Entry("스팀", "steam", "steamwebhelper"),
            new Entry("리그 오브 레전드", "LeagueClient", "LeagueClientUx", "League of Legends"),
            new Entry("발로란트 · 라이엇", "VALORANT-Win64-Shipping", "Riot Client", "RiotClientUx"),
            new Entry("배틀넷 · 오버워치", "Battle.net", "Overwatch"),
            new Entry("메이플스토리", "MapleStory"),
            new Entry("로스트아크", "LOSTARK"),
            new Entry("배틀그라운드", "TslGame"),
            new Entry("서든어택", "SuddenAttack"),
            new Entry("마인크래프트", "Minecraft.Windows", "MinecraftLauncher"),
            new Entry("로블록스", "RobloxPlayerBeta"),
            new Entry("에픽게임즈", "EpicGamesLauncher"),
            new Entry("원신 · 스타레일", "GenshinImpact", "YuanShen", "StarRail"),
        };

        /// <summary>창 제목으로 알아보는 항목을 확인할 브라우저 (실행 파일 이름)</summary>
        static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "whale", "opera", "brave", "vivaldi", "iexplore", "naverwhale"
        };

        public static IEnumerable<string> AllKeys()
        {
            foreach (Entry e in Entries)
                foreach (string k in e.Keys) yield return k;
        }

        /// <summary>이 실행 파일 이름이 기본 목록의 어느 항목인지 (없으면 null)</summary>
        public static Entry EntryOf(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return null;
            foreach (Entry e in Entries)
                foreach (string k in e.Keys)
                    if (string.Equals(k, processName, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public static bool IsTitleKey(string key)
        {
            return key != null && key.StartsWith(TitlePrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>"title:YouTube" 항목이 이 창에 맞는지: 브라우저이고 제목에 그 글자가 있음 (YouTube Music은 공부 음악이라 뺌)</summary>
        public static bool TitleMatches(string key, string processName, string title)
        {
            if (!IsTitleKey(key) || string.IsNullOrEmpty(title) || !Browsers.Contains(processName ?? "")) return false;
            string word = key.Substring(TitlePrefix.Length);
            if (word.Length == 0) return false;
            if (word == "YouTube" && title.Contains("YouTube Music")) return false;
            return title.IndexOf(word, StringComparison.Ordinal) >= 0;
        }

        /// <summary>목록 키를 사람이 읽는 이름으로 ("title:YouTube" → "YouTube 창")</summary>
        public static string Display(string key)
        {
            if (IsTitleKey(key)) return key.Substring(TitlePrefix.Length) + " 창";
            return key;
        }
    }
}
