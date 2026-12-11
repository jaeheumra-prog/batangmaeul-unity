// ─────────────────────────────────────────────────────────────
// ElfSprite.cs  —  임시 엘프 그림 (코드로 그린 16x20 픽셀)
//  UI·에셋 팀의 진짜 스프라이트가 나오면 ElfController.Init에서 이 대신 그걸 넣으면 된다.
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul
{
    public static class ElfSprite
    {
        // . 투명  W 방울  R 모자  r 모자 그림자  S 피부  K 눈  P 볼
        // G 옷  g 옷 그림자  B 허리띠  Y 버클  D 신발
        static readonly string[] Rows =
        {
            "......WW........",
            "......RR........",
            "......RRR.......",
            ".....RRRR.......",
            ".....RRRRR......",
            "....RRRRRRR.....",
            "...rRRRRRRRRr...",
            "...SSSSSSSSSS...",
            ".SSSSSSSSSSSSSS.",
            "..SSSKSSSSKSSS..",
            "...SSKSSSSKSS...",
            "...SPSSSSSSPS...",
            "....SSSSSSSS....",
            "....GGGGGGGG....",
            "...GGGGGGGGGG...",
            "...SBBBBYBBBS...",
            "....gGGGGGGg....",
            "....GGG..GGG....",
            "....DDD..DDD....",
            "...DDDD..DDDD...",
        };

        public const int Width = 16;
        public const float WorldWidth = 0.48f;   // 100% 배율에서 48px 너비, 60px 높이

        public static Sprite Create(Color hat, Color tunic)
        {
            int w = Width, h = Rows.Length;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "ElfPlaceholder";

            Color32[] px = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                string line = Rows[row].PadRight(w, '.');
                for (int x = 0; x < w; x++)
                    px[(h - 1 - row) * w + x] = ColorOf(line[x], hat, tunic);   // 텍스처는 아래 줄부터
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);

            // 피벗 = 발 가운데
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), w / WorldWidth);
        }

        static Color32 ColorOf(char c, Color hat, Color tunic)
        {
            switch (c)
            {
                case 'W': return new Color32(250, 250, 245, 255);
                case 'R': return hat;
                case 'r': return hat * 0.75f + new Color(0, 0, 0, 0.25f);
                case 'S': return new Color32(242, 201, 160, 255);
                case 'K': return new Color32(43, 43, 51, 255);
                case 'P': return new Color32(240, 154, 154, 255);
                case 'G': return tunic;
                case 'g': return tunic * 0.75f + new Color(0, 0, 0, 0.25f);
                case 'B': return new Color32(107, 68, 38, 255);
                case 'Y': return new Color32(232, 197, 71, 255);
                case 'D': return new Color32(74, 52, 38, 255);
                default: return new Color32(0, 0, 0, 0);
            }
        }
    }
}
