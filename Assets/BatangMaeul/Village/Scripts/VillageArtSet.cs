using UnityEngine;

namespace BatangMaeul.Village
{
    [CreateAssetMenu(fileName = "VillageArtSet", menuName = "바탕화면 마을/마을 그림")]
    public class VillageArtSet : ScriptableObject
    {
        [Header("마을 이미지")]
        public Sprite village_background;
        public Sprite village_mailbox_flag_up;
        public Sprite village_board;
        public Sprite village_parcel_box;
        public Sprite village_letter;
        public Sprite village_postcard;

        [Header("파트너 키트 4b")]
        public Sprite village_ground;
        public Sprite[] village_houses;
        public Sprite[] village_house_lights;
        [Tooltip("12/13 집 지붕 색 레이어 (흰·회색 → 코드가 내 색을 입힘). village_houses와 같은 순서")]
        public Sprite[] village_house_roofs;
        public Sprite village_mailbox;
        public Sprite village_mailbox_flag_down;
        public Sprite village_bulb_wire;
        public Sprite village_bulb_off;
        public Texture2D icon_check;

        [Header("함께한 시간")]
        public Sprite village_bulb;
        public Sprite village_bulb_star;
        public Sprite village_tree_sprout;
        public Sprite village_tree_grown;
        public Sprite village_tree_decorated;
        public Sprite village_tree_star;

        [Header("회의 광장")]
        public Sprite village_campfire_off;
        public Sprite[] village_campfire_on;

        [Header("집 상태 아이콘")]
        public Texture2D icon_laptop;
        public Texture2D icon_book;
        public Texture2D icon_pencil;
        public Texture2D icon_chat;
        public Texture2D icon_mug;
        public Texture2D icon_empty_chair;

        public Texture2D StatusIcon(string status)
        {
            switch (status)
            {
                case "work": return icon_laptop;
                case "read": return icon_book;
                case "offline": return icon_pencil;
                case "meet": return icon_chat;
                case "rest": return icon_mug;
                case "away": return icon_empty_chair;
                default: return null;
            }
        }
    }
}
