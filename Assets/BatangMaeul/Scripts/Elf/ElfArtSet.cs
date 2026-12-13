// ─────────────────────────────────────────────────────────────
// ElfArtSet.cs  —  엘프 그림 묶음 (에셋·모션 팀 그림을 담는 상자)
//
//  · 메뉴 "바탕화면 마을 > 엘프 그림 연결하기"가 Art/Elf 폴더의 PNG를 읽어서 만들어 준다. 손으로 만들 필요 없음.
//      - Art/Elf 에 바로 그림이 있으면       → Resources/ElfArtSet.asset 하나
//      - Art/Elf/santa, stripe, hood 처럼 종류별 폴더에 있으면
//                                          → Resources/ElfArtSets/ElfArtSet_종류.asset 여러 개
//  · 파일 이름 규칙 (에셋 규격 문서와 같음)
//      elf_동작_번호.png          몸    (예: elf_walk_01.png)
//      elf_동작_번호_hat.png      모자  (흰색·밝은 회색 → 코드가 멤버 색을 입힘, 없어도 됨)
//      elf_동작_번호_cloth.png    옷    (위와 같음)
//      item_note / item_card / item_box / item_book / item_pencil .png   손에 드는 물건 (아래 가운데 = 손)
//      door.png, door_open.png    바탕화면 문 (Art/Village 에 있어도 됨)
//      elf_side_walk_01.png …      옆모습(오른쪽을 봄) → SideWalk, SideIdle / 뒷모습 → BackWalk, BackIdle
//  · 그림은 2배 크기(엘프 128×128, 발끝이 아래 가운데) → 1유닛 = 200px 로 읽는다
//  · 마을 쪽(파트너)은 ElfArtSet.ForSlot(멤버 Slot) 과 ElfArtPlayer 로 같은 엘프 그림을 쓸 수 있다
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatangMaeul
{
    [CreateAssetMenu(fileName = "ElfArtSet", menuName = "바탕화면 마을/엘프 그림 묶음")]
    public class ElfArtSet : ScriptableObject
    {
        public const string ResourcePath = "ElfArtSet";
        public const string VariantFolder = "ElfArtSets";   // Resources/ElfArtSets/ElfArtSet_종류.asset
        public const float PixelsPerUnit = 200f;            // 2배 그림 → 화면에서 원래 크기

        [Serializable]
        public class Clip
        {
            public string name;
            public float fps = 10f;
            public bool loop = true;
            public Sprite[] body = new Sprite[0];
            public Sprite[] hat = new Sprite[0];
            public Sprite[] cloth = new Sprite[0];
            [Tooltip("프레임마다 몸이 위아래로 움직인 만큼(px, 2배 그림 기준). 손에 든 물건이 손을 따라가게 쓴다")]
            public float[] bobPx = new float[0];
            public int Length { get { return body != null ? body.Length : 0; } }
        }

        [Tooltip("엘프 종류 이름 (Art/Elf 아래 폴더 이름). 한 종류뿐이면 빈칸")]
        public string variant = "";
        [Tooltip("종류 순서 (elf_points.json에 적힌 순서). 자리 번호 0번이 첫 번째 종류")]
        public int order;

        public List<Clip> clips = new List<Clip>();

        [Header("손에 드는 물건")]
        public Sprite itemNote;
        public Sprite itemCard;
        public Sprite itemBox;
        public Sprite itemBook;
        public Sprite itemPencil;
        [Tooltip("Carry 그림에서 손 위치: 그림 아래 가운데에서 오른쪽·위로 몇 px (2배 그림 기준). 물건 그림의 아래 가운데가 여기에 붙는다")]
        public Vector2 handPointPx = new Vector2(24f, 56f);

        [Header("바탕화면 문")]
        public Sprite door;
        public Sprite doorOpen;

        [Tooltip("시험용 그림으로 만든 묶음이면 true")]
        public bool isTestArt;

        // 없는 동작은 비슷한 동작으로 대신한다 (마지막엔 Idle)
        static readonly Dictionary<string, string> Fallback = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Carry", "Walk" }, { "Fall", "Jump" }, { "Jump", "Idle" }, { "Land", "Idle" }, { "Walk", "Idle" },
            { "Work", "Idle" }, { "Held", "Idle" }, { "Talk", "Idle" }, { "Push", "Idle" }, { "Sleep", "Idle" },
            { "Sit", "Idle" }, { "Megaphone", "Talk" }, { "Wave", "Idle" }, { "Sign", "Idle" },
            { "SideWalk", "Walk" }, { "SideIdle", "Idle" }, { "BackWalk", "BackIdle" }, { "BackIdle", "Idle" },
        };

        static ElfArtSet cached;
        static bool looked;
        static List<ElfArtSet> variants;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { cached = null; looked = false; variants = null; }

        /// <summary>기본 엘프 그림. 없거나 Idle 그림이 없으면 null (그때는 임시 그림을 쓴다)</summary>
        public static ElfArtSet Current
        {
            get
            {
                if (!looked)
                {
                    looked = true;
                    cached = Resources.Load<ElfArtSet>(ResourcePath);
                    if (cached != null && cached.Find("Idle") == null)
                    {
                        Debug.LogWarning("[마을] 엘프 그림 묶음에 Idle 그림이 없어서 임시 그림을 써요.");
                        cached = null;
                    }
                    if (cached == null && Variants.Count > 0) cached = Variants[0];
                }
                return cached;
            }
        }

        /// <summary>종류별 엘프 그림 (order → 이름 순). 종류가 없으면 빈 목록</summary>
        public static IList<ElfArtSet> Variants
        {
            get
            {
                if (variants == null)
                {
                    variants = new List<ElfArtSet>();
                    ElfArtSet[] all = Resources.LoadAll<ElfArtSet>(VariantFolder);
                    if (all != null)
                        foreach (ElfArtSet s in all)
                            if (s != null && s.Find("Idle") != null) variants.Add(s);
                    variants.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.variant, b.variant));
                }
                return variants;
            }
        }

        /// <summary>12/13 엘프 꾸미기: 종류 이름(santa/stripe/hood)으로 고른다. 없으면 null</summary>
        public static ElfArtSet ForKind(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            IList<ElfArtSet> v = Variants;
            for (int i = 0; i < v.Count; i++)
                if (string.Equals(v[i].variant, kind, StringComparison.OrdinalIgnoreCase)) return v[i];
            return null;
        }

        /// <summary>12/13: 팀원이 고른 엘프 종류. 아직 안 골랐거나 그 그림이 없으면 자리 번호로</summary>
        public static ElfArtSet ForMember(BatangMaeul.Shared.MemberState m)
        {
            if (m == null) return Current;
            return ForKind(BatangMaeul.Shared.ElfKinds.Of(m)) ?? ForSlot(m.Slot);
        }

        /// <summary>멤버 자리 번호(Slot)로 엘프 종류를 고른다. 모든 컴퓨터에서 같은 사람은 같은 엘프가 된다</summary>
        public static ElfArtSet ForSlot(int slot)
        {
            IList<ElfArtSet> v = Variants;
            if (v.Count == 0) return Current;
            int i = slot % v.Count;
            if (i < 0) i += v.Count;
            return v[i];
        }

        public Clip Find(string clipName)
        {
            for (int i = 0; i < clips.Count; i++)
            {
                Clip c = clips[i];
                if (c != null && c.Length > 0 && string.Equals(c.name, clipName, StringComparison.OrdinalIgnoreCase)) return c;
            }
            return null;
        }

        /// <summary>그 동작이 없으면 비슷한 동작, 그것도 없으면 Idle</summary>
        public Clip Resolve(string clipName)
        {
            string n = clipName;
            for (int guard = 0; guard < 6 && n != null; guard++)
            {
                Clip c = Find(n);
                if (c != null) return c;
                string next;
                n = Fallback.TryGetValue(n, out next) ? next : null;
            }
            return Find("Idle");
        }

        public Sprite Item(string kind)
        {
            switch (kind)
            {
                case "note": return itemNote;
                case "card": return itemCard;
                case "box": return itemBox;
                case "book": return itemBook;
                case "pencil": return itemPencil;
                default: return null;
            }
        }

        /// <summary>픽셀 그림이 뿌옇게 번지지 않게 (가져오기 설정이 빠졌어도 실행 중에 Point로 맞춤)</summary>
        public static Sprite Crisp(Sprite s)
        {
            if (s != null && s.texture != null && s.texture.filterMode != FilterMode.Point) s.texture.filterMode = FilterMode.Point;
            return s;
        }

        /// <summary>손 위치 (엘프 기준 로컬 좌표, 오른쪽을 볼 때)</summary>
        public Vector2 HandLocal { get { return handPointPx / PixelsPerUnit; } }

        /// <summary>그 동작·프레임에서의 손 위치 (몸이 내려간 프레임이면 그만큼 내려감)</summary>
        public Vector2 HandLocalAt(Clip clip, int frame)
        {
            float bob = 0f;
            if (clip != null && clip.bobPx != null && clip.bobPx.Length > 0)
                bob = clip.bobPx[Mathf.Clamp(frame, 0, clip.bobPx.Length - 1)];
            return new Vector2(handPointPx.x, handPointPx.y + bob) / PixelsPerUnit;
        }
    }
}
