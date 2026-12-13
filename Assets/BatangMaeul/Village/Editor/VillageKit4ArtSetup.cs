using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BatangMaeul.Village
{
    public static class VillageKit4ArtSetup
    {
        const string VillagePath = "Assets/BatangMaeul/Village";
        const string ArtPath = "Assets/BatangMaeul/Art/Village";
        const string ResourcePath = VillagePath + "/Resources";
        const string AssetPath = ResourcePath + "/VillageArtSet.asset";
        static readonly string[] houseNames = { "red", "log", "mushroom", "timber" };

        [MenuItem("바탕화면 마을/마을 그림 연결하기 (키트 4b)")]
        static void Connect()
        {
            List<string> missing = new List<string>();
            var sources = new Dictionary<string, Sprite>();
            foreach (string name in RequiredSprites())
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtPath}/{name}.png");
                if (sprite == null) missing.Add(name);
                else sources.Add(name, sprite);
            }
            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("마을 그림 연결", "키트 4b 파일이 빠져 있어요.\n" +
                    string.Join("\n", missing), "확인");
                return;
            }

            if (!AssetDatabase.IsValidFolder(ResourcePath)) AssetDatabase.CreateFolder(VillagePath, "Resources");
            VillageArtSet asset = AssetDatabase.LoadAssetAtPath<VillageArtSet>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<VillageArtSet>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            Undo.RecordObject(asset, "Connect Kit 4b Village Art");
            asset.village_background = sources["village_band_bg"];
            asset.village_ground = sources["village_ground"];
            asset.village_houses = Array.ConvertAll(houseNames, name => sources["village_house_" + name]);
            asset.village_house_lights = Array.ConvertAll(houseNames, name => sources["village_house_" + name + "_light"]);
            // 12/13 지붕 색 레이어 (없어도 됨: 그러면 지붕 색은 그림 그대로)
            asset.village_house_roofs = Array.ConvertAll(houseNames, name => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtPath}/village_house_{name}_roof.png"));
            asset.village_mailbox = sources["village_mailbox"];
            asset.village_mailbox_flag_down = sources["village_mailbox_flag_down"];
            asset.village_mailbox_flag_up = sources["village_mailbox_flag_up"];
            asset.village_parcel_box = sources["village_parcel"];
            asset.village_bulb_wire = sources["village_bulb_wire"];
            asset.village_bulb = sources["village_bulb_on"];
            asset.village_bulb_off = sources["village_bulb_off"];
            asset.village_bulb_star = sources["village_bulb_star"];
            asset.village_tree_sprout = sources["village_tree_1"];
            asset.village_tree_grown = sources["village_tree_2"];
            asset.village_tree_decorated = sources["village_tree_3"];
            asset.village_tree_star = sources["village_tree_4"];
            asset.village_campfire_off = sources["village_fire_out"];
            asset.village_campfire_on = new[] { sources["village_fire_01"], sources["village_fire_02"],
                sources["village_fire_03"], sources["village_fire_04"] };
            asset.village_board = sources["village_board"];
            asset.village_letter = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/BatangMaeul/Art/Elf/item_note.png");
            asset.village_postcard = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/BatangMaeul/Art/Elf/item_card.png");
            asset.icon_laptop = sources["icon_laptop"].texture;
            asset.icon_book = sources["icon_book"].texture;
            asset.icon_pencil = sources["icon_pencil"].texture;
            asset.icon_chat = sources["icon_talk"].texture;
            asset.icon_mug = sources["icon_mug"].texture;
            asset.icon_empty_chair = sources["icon_chair"].texture;
            asset.icon_check = sources["icon_check"].texture;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Selection.activeObject = asset;
            EditorUtility.DisplayDialog("마을 그림 연결", "키트 4b 마을 그림을 연결했어요. VillageTest에서 확인해 주세요.", "확인");
        }

        static IEnumerable<string> RequiredSprites()
        {
            foreach (string name in houseNames)
            {
                yield return "village_house_" + name;
                yield return "village_house_" + name + "_light";
            }
            string[] others = { "village_band_bg", "village_ground", "village_mailbox",
                "village_mailbox_flag_down", "village_mailbox_flag_up", "village_parcel",
                "village_bulb_wire", "village_bulb_on", "village_bulb_off", "village_bulb_star",
                "village_tree_1", "village_tree_2", "village_tree_3", "village_tree_4",
                "village_fire_out", "village_fire_01", "village_fire_02", "village_fire_03", "village_fire_04",
                "village_board", "icon_laptop", "icon_book", "icon_pencil", "icon_talk", "icon_mug",
                "icon_chair", "icon_check" };
            foreach (string name in others) yield return name;
        }
    }
}
