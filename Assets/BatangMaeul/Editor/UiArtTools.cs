// ─────────────────────────────────────────────────────────────
// UiArtTools.cs  —  UI 그림 연결 (에디터 전용)
//
//  메뉴 "바탕화면 마을 > UI 그림 연결하기"
//    Art/UI 의 ui_*.png, ui_sizes.json(9-slice 테두리), 갈무리11 글꼴을 읽어서 Resources/UiArtSet.asset 을 만든다.
//    다음 Play부터 창·버튼·말풍선·이름표·메뉴·접기 탭이 에셋팀 그림으로 바뀐다 (MaeulGui).
//  메뉴 "바탕화면 마을 > UI 글꼴: 갈무리11 쓰기 / 맑은 고딕으로" → 글꼴만 따로 켜고 끔 (연결하면 기본은 켜짐)
//  메뉴 "바탕화면 마을 > UI 그림 연결 끊기" → 예전 단색 상자로 돌아감
// ─────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class UiArtTools
    {
        const string UiFolder = "Assets/BatangMaeul/Art/UI";
        const string ResourcesFolder = "Assets/BatangMaeul/Resources";
        const string SetPath = ResourcesFolder + "/UiArtSet.asset";
        const string FontPath = UiFolder + "/Galmuri11.ttf";
        const string BoldFontPath = UiFolder + "/Galmuri11-Bold.ttf";

        // 채영 UI 2차 조각 (12/11). 1차의 ui_nametag·ui_tab·ui_arrow_* 는 ui_nameplate·ui_fold_tab·ui_fold_arrow_* 로 바뀜
        static readonly string[] Expected =
        {
            "ui_panel", "ui_button", "ui_button_hover", "ui_button_on", "ui_bubble", "ui_bubble_tail",
            "ui_nameplate", "ui_input", "ui_fold_tab", "ui_fold_arrow_up", "ui_fold_arrow_down",
            "ui_divider", "ui_submenu_arrow", "ui_status_dot",
            "ui_menu_icon_book", "ui_menu_icon_pencil", "ui_menu_icon_talk",
            // 12/13 팀 게시판·엘프 꾸미기 추가분
            "ui_button_off", "ui_icon_close", "ui_icon_back", "ui_day_today", "ui_day_dot", "ui_chip", "ui_card",
            "ui_menu_icon_calendar", "ui_icon_check", "ui_swatch", "ui_swatch_ring",
        };

        [MenuItem("바탕화면 마을/UI 그림 연결하기", false, 44)]
        public static void LinkMenu()
        {
            if (!AssetDatabase.IsValidFolder(UiFolder))
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "Assets/BatangMaeul/Art/UI 폴더가 없어요.", "확인");
                return;
            }

            MaeulArtImport.FixFolder(UiFolder);   // 읽기 허용·Point 설정이 빠져 있으면 먼저 고침
            string project = Path.GetDirectoryName(Application.dataPath);
            string sizesFile = Path.Combine(project, UiFolder + "/ui_sizes.json");
            string json = File.Exists(sizesFile) ? File.ReadAllText(sizesFile) : "";

            if (!AssetDatabase.IsValidFolder(ResourcesFolder)) AssetDatabase.CreateFolder("Assets/BatangMaeul", "Resources");
            UiArtSet set = AssetDatabase.LoadAssetAtPath<UiArtSet>(SetPath);
            bool fresh = set == null;
            if (fresh)
            {
                set = ScriptableObject.CreateInstance<UiArtSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.pieces.Clear();

            List<string> missing = new List<string>();
            List<string> unreadable = new List<string>();
            foreach (string name in Expected)
            {
                string path = UiFolder + "/" + name + ".png";
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null) { missing.Add(name); continue; }
                if (!tex.isReadable) unreadable.Add(name);
                UiArtSet.Piece piece = new UiArtSet.Piece();
                piece.name = name;
                piece.texture = tex;
                int border = Border(json, name);   // 네 변 같은 값
                piece.left = piece.right = piece.top = piece.bottom = border;
                set.pieces.Add(piece);
            }
            set.bubbleTailOverlap = 2;   // 몸통 아랫변에 화면 1px 겹치기 (2배 그림 기준 2px)
            set.font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            set.boldFont = AssetDatabase.LoadAssetAtPath<Font>(BoldFontPath);
            if (fresh) set.useFont = set.font != null;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("UI 그림 " + set.pieces.Count + "개를 연결했어요. 다음 Play부터 창·버튼·말풍선·이름표·메뉴가 바뀌어요.");
            if (set.font != null)
                sb.AppendLine("\n글꼴 갈무리11: " + (set.useFont ? "켜짐" : "꺼짐") + " (메뉴 'UI 글꼴: …'로 바꿀 수 있어요)");
            if (json.Length == 0) sb.AppendLine("\n※ ui_sizes.json이 없어서 테두리(9-slice)를 0으로 뒀어요. 늘어날 때 모서리가 찌그러질 수 있어요.");
            if (missing.Count > 0) sb.AppendLine("\n없는 그림 (예전 모양으로 그림): " + string.Join(", ", missing.ToArray()));
            if (unreadable.Count > 0)
                sb.AppendLine("\n※ 읽기 허용이 꺼진 그림이 있어요: " + string.Join(", ", unreadable.ToArray()) +
                    "\n메뉴 '그림 설정 다시 맞추기 (Art 폴더)'를 눌러 주세요 (배율 100%에서 반으로 줄일 때 필요).");
            EditorUtility.DisplayDialog("바탕화면 마을", sb.ToString(), "확인");
            Debug.Log("[마을] " + sb.ToString().Replace("\n", " "));
        }

        [MenuItem("바탕화면 마을/UI 글꼴: 갈무리11 쓰기", false, 46)]
        static void FontOn() { SetFont(true); }

        [MenuItem("바탕화면 마을/UI 글꼴: 맑은 고딕으로", false, 47)]
        static void FontOff() { SetFont(false); }

        static void SetFont(bool on)
        {
            UiArtSet set = AssetDatabase.LoadAssetAtPath<UiArtSet>(SetPath);
            if (set == null)
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "먼저 'UI 그림 연결하기'를 눌러 주세요.", "확인");
                return;
            }
            if (set.font == null) set.font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (set.boldFont == null) set.boldFont = AssetDatabase.LoadAssetAtPath<Font>(BoldFontPath);
            if (on && set.font == null)
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "글꼴 파일이 없어요: " + FontPath, "확인");
                return;
            }
            set.useFont = on;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("바탕화면 마을", on
                ? "다음 Play부터 글자가 갈무리11(12px)로 바뀌어요."
                : "다음 Play부터 맑은 고딕으로 돌아가요.", "확인");
        }

        [MenuItem("바탕화면 마을/UI 그림 연결 끊기", false, 45)]
        public static void Unlink()
        {
            if (AssetDatabase.LoadAssetAtPath<UiArtSet>(SetPath) == null)
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "연결된 UI 그림이 없어요.", "확인");
                return;
            }
            AssetDatabase.DeleteAsset(SetPath);
            Debug.Log("[마을] UI 그림 연결을 끊었어요. 다음 Play부터 단색 상자를 써요.");
        }

        // ui_sizes.json: "nine_slice_border_px": { "ui_panel": 16, ... }  (없으면 0 = 늘리지 않는 조각)
        static int Border(string json, string name)
        {
            if (string.IsNullOrEmpty(json)) return 0;
            int at = json.IndexOf("\"nine_slice_border_px\"");
            if (at < 0) return 0;
            Match m = Regex.Match(json.Substring(at), "\"" + name + "\"\\s*:\\s*(\\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }
    }
}
