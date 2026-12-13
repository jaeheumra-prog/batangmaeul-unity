// ─────────────────────────────────────────────────────────────
// VillageArtRepair.cs  —  마을 그림이 안 보일 때 고치는 도구 (에디터 전용)
//
//  팀원이 만든 마을 그림 묶음(Village/Resources/VillageArtSet)은 그림을 '파일 번호 + Sprite 번호'로 가리킨다.
//  컴퓨터에 따라 유니티가 그 Sprite를 만들어 두지 않으면 칸이 비어(Missing) 마을이 네모로 그려진다.
//  메뉴 "바탕화면 마을 > 마을 그림 다시 연결하기"는 비어 있는 칸만 Art/Village 그림으로 다시 채운다.
//  유니티가 Sprite를 안 만들어 둔 그림은 도구가 직접 만들어 묶음 안에 넣는다. 이미 잘 연결된 칸은 건드리지 않는다.
//  ("엘프 그림 연결하기"를 누를 때도 마지막에 저절로 한 번 돈다)
// ─────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using BatangMaeul.Village;
using UnityEditor;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public static class VillageArtRepair
    {
        const string SetPath = "Assets/BatangMaeul/Village/Resources/VillageArtSet.asset";
        const string V = "Assets/BatangMaeul/Art/Village/";
        const string E = "Assets/BatangMaeul/Art/Elf/";
        static readonly string[] Houses = { "red", "log", "mushroom", "timber" };

        static int filled, made;
        static List<string> missing;
        static VillageArtSet owner;

        [MenuItem("바탕화면 마을/마을 그림 다시 연결하기 (그림이 안 보일 때)", false, 48)]
        static void Menu()
        {
            EditorUtility.DisplayDialog("바탕화면 마을", Repair(), "확인");
        }

        /// <summary>비어 있는 칸만 채운다. 결과 문장을 돌려준다 (마을 묶음이 없으면 빈 문자열)</summary>
        public static string Repair()
        {
            VillageArtSet set = AssetDatabase.LoadAssetAtPath<VillageArtSet>(SetPath);
            if (set == null) return "마을 그림 묶음(Village/Resources/VillageArtSet)이 없어요. 팀원의 Village 폴더가 들어 있는지 확인해 주세요.";

            MaeulArtImport.FixFolder("Assets/BatangMaeul/Art/Village");
            owner = set;
            filled = 0; made = 0; missing = new List<string>();

            set.village_background = Fix(set.village_background, V + "village_band_bg.png");
            set.village_ground = Fix(set.village_ground, V + "village_ground.png");
            set.village_houses = FixArray(set.village_houses, Houses, "village_house_", "");
            set.village_house_lights = FixArray(set.village_house_lights, Houses, "village_house_", "_light");
            set.village_house_roofs = FixArray(set.village_house_roofs, Houses, "village_house_", "_roof");
            set.village_mailbox = Fix(set.village_mailbox, V + "village_mailbox.png");
            set.village_mailbox_flag_down = Fix(set.village_mailbox_flag_down, V + "village_mailbox_flag_down.png");
            set.village_mailbox_flag_up = Fix(set.village_mailbox_flag_up, V + "village_mailbox_flag_up.png");
            set.village_parcel_box = Fix(set.village_parcel_box, V + "village_parcel.png");
            set.village_bulb_wire = Fix(set.village_bulb_wire, V + "village_bulb_wire.png");
            set.village_bulb = Fix(set.village_bulb, V + "village_bulb_on.png");
            set.village_bulb_off = Fix(set.village_bulb_off, V + "village_bulb_off.png");
            set.village_bulb_star = Fix(set.village_bulb_star, V + "village_bulb_star.png");
            set.village_tree_sprout = Fix(set.village_tree_sprout, V + "village_tree_1.png");
            set.village_tree_grown = Fix(set.village_tree_grown, V + "village_tree_2.png");
            set.village_tree_decorated = Fix(set.village_tree_decorated, V + "village_tree_3.png");
            set.village_tree_star = Fix(set.village_tree_star, V + "village_tree_4.png");
            set.village_campfire_off = Fix(set.village_campfire_off, V + "village_fire_out.png");
            set.village_campfire_on = FixArray(set.village_campfire_on, new[] { "01", "02", "03", "04" }, "village_fire_", "");
            set.village_board = Fix(set.village_board, V + "village_board.png");
            set.village_letter = Fix(set.village_letter, E + "item_note.png");
            set.village_postcard = Fix(set.village_postcard, E + "item_card.png");

            set.icon_laptop = FixTex(set.icon_laptop, V + "icon_laptop.png");
            set.icon_book = FixTex(set.icon_book, V + "icon_book.png");
            set.icon_pencil = FixTex(set.icon_pencil, V + "icon_pencil.png");
            set.icon_chat = FixTex(set.icon_chat, V + "icon_talk.png");
            set.icon_mug = FixTex(set.icon_mug, V + "icon_mug.png");
            set.icon_empty_chair = FixTex(set.icon_empty_chair, V + "icon_chair.png");
            set.icon_check = FixTex(set.icon_check, V + "icon_check.png");

            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            owner = null;

            string result;
            if (filled == 0) result = "마을 그림은 모두 이미 연결돼 있어요.";
            else
            {
                result = "마을 그림 빈 칸 " + filled + "개를 다시 채웠어요. 다음 Play부터 보여요.";
                if (made > 0) result += "\n(그중 " + made + "장은 유니티가 Sprite를 만들어 두지 않아서 도구가 직접 만들었어요)";
            }
            if (missing.Count > 0) result += "\n\nArt 폴더에 없는 그림: " + string.Join(", ", missing.ToArray());
            Debug.Log("[마을] " + result.Replace("\n", " "));
            return result;
        }

        static Sprite Fix(Sprite current, string path)
        {
            if (current != null) return current;
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp == null)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null) { missing.Add(Path.GetFileName(path)); return null; }
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), MaeulArtImport.PivotFor(path),
                    ElfArtSet.PixelsPerUnit, 0, SpriteMeshType.FullRect);
                sp.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.AddObjectToAsset(sp, owner);
                made++;
            }
            filled++;
            return sp;
        }

        static Sprite[] FixArray(Sprite[] current, string[] keys, string prefix, string suffix)
        {
            Sprite[] list = current != null && current.Length == keys.Length ? current : new Sprite[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                list[i] = Fix(list[i], V + prefix + keys[i] + suffix + ".png");
            return list;
        }

        static Texture2D FixTex(Texture2D current, string path)
        {
            if (current != null) return current;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) missing.Add(Path.GetFileName(path));
            else filled++;
            return tex;
        }
    }
}
