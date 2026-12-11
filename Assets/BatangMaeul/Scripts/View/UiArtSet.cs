// ─────────────────────────────────────────────────────────────
// UiArtSet.cs  —  UI 그림 묶음 (채영 UI 2차: 나무 테두리·눈 덮개 디자인)
//
//  · 메뉴 "바탕화면 마을 > UI 그림 연결하기"가 Art/UI 의 ui_*.png, ui_sizes.json(9-slice 테두리),
//    갈무리11 글꼴을 읽어서 Assets/BatangMaeul/Resources/UiArtSet.asset 을 만든다.
//    연결하면 MaeulGui 스타일(창·버튼·말풍선·이름표·입력 칸·메뉴 줄·접기 탭)이 이 그림으로 바뀐다.
//  · 그림은 2배 크기. 화면 배율 150% 미만에서는 MaeulGui가 반으로 줄여(점 그대로) 쓴다.
//  · 글꼴은 갈무리11 12px (굵게: 메뉴 머리글·강조). 12의 배수로만 써야 또렷하다.
//  · "UI 그림 연결 끊기"를 누르면 예전 단색 상자 + 맑은 고딕으로 돌아간다.
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul
{
    [CreateAssetMenu(fileName = "UiArtSet", menuName = "바탕화면 마을/UI 그림 묶음")]
    public class UiArtSet : ScriptableObject
    {
        public const string ResourcePath = "UiArtSet";

        [Serializable]
        public class Piece
        {
            public string name;                 // 파일 이름 (예: ui_bubble)
            public Texture2D texture;
            public int left, right, top, bottom; // 9-slice 테두리 px (2배 그림 기준)
        }

        public List<Piece> pieces = new List<Piece>();
        [Tooltip("말풍선 꼬리 위쪽을 몸통 아래에 겹치는 px (2배 그림 기준). 채영 메모: 화면 1px")]
        public int bubbleTailOverlap = 2;

        [Header("글꼴 (갈무리11)")]
        [Tooltip("Art/UI/Galmuri11.ttf")]
        public Font font;
        [Tooltip("Art/UI/Galmuri11-Bold.ttf (메뉴 머리글·강조)")]
        public Font boldFont;
        [Tooltip("켜면 모든 창·버튼·말풍선 글자를 갈무리11(12px)로 씀. 끄면 맑은 고딕")]
        public bool useFont = true;
        public const int FontPx = 12;

        static UiArtSet cached;
        static bool looked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { cached = null; looked = false; }

        /// <summary>연결된 UI 그림. 없으면 null (그때는 단색 상자)</summary>
        public static UiArtSet Current
        {
            get
            {
                if (!looked) { looked = true; cached = Resources.Load<UiArtSet>(ResourcePath); }
                return cached;
            }
        }

        public Piece Get(string pieceName)
        {
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i] != null && pieces[i].texture != null && pieces[i].name == pieceName) return pieces[i];
            return null;
        }

        /// <summary>그림이 화면에 그려질 배율: 2배 그림을 반으로 줄여 쓰면 1, 그대로 쓰면 2</summary>
        public static int PixelScale { get { return MaeulSpace.UiScale < 1.5f ? 1 : 2; } }

        /// <summary>조각이 화면에서 차지하는 크기 (px). 없으면 Vector2.zero</summary>
        public Vector2 ScreenSize(string pieceName)
        {
            Piece p = Get(pieceName);
            if (p == null) return Vector2.zero;
            float k = PixelScale / 2f;
            return new Vector2(Mathf.Round(p.texture.width * k), Mathf.Round(p.texture.height * k));
        }
    }
}
