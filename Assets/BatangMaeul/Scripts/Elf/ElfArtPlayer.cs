// ─────────────────────────────────────────────────────────────
// ElfArtPlayer.cs  —  엘프 그림 재생기 (몸 + 옷 + 모자 세 장을 겹쳐서 프레임을 넘긴다)
//
//  쓰는 법 (바탕화면 엘프, 마을 안 엘프 모두 같음)
//     ElfArtSet art = ElfArtSet.Current;            // null이면 아직 그림이 없음 → 임시 그림 쓰기
//     ElfArtPlayer p = ElfArtPlayer.Create(부모 Transform, art, 모자 색, 옷 색, sortingOrder);
//     p.Play("Walk");                                // 동작 이름은 에셋 규격 문서와 같음
//     p.SetLook(보이기, 왼쪽 보기, 투명도);
//  Animator 없이 코드로 초당 fps장씩 넘긴다. 같은 동작을 다시 Play 해도 처음으로 돌아가지 않는다.
//  팀원마다 엘프 종류를 다르게 하려면 art 자리에 ElfArtSet.ForMember(멤버) 를 넣는다 (12/13 꾸미기: 고른 종류).
//  모자·옷 색 레이어가 없는 그림이면 색 인자는 무시된다 (원래 색 그대로).
//  12/13: 옷 색을 null로 주면 옷 레이어를 끄고 원래 옷 색 그대로 (산타·줄무늬는 모자만 내 색, 고깔은 옷까지)
// ─────────────────────────────────────────────────────────────
using UnityEngine;

namespace BatangMaeul
{
    public class ElfArtPlayer : MonoBehaviour
    {
        SpriteRenderer body, cloth, hat;
        ElfArtSet art;
        ElfArtSet.Clip clip;
        float time;
        int frame = -1;
        bool visible = true;
        bool useCloth = true;

        public string ClipName { get { return clip != null ? clip.name : null; } }
        public ElfArtSet.Clip CurrentClip { get { return clip; } }
        public int Frame { get { return Mathf.Max(0, frame); } }
        public ElfArtSet Art { get { return art; } }

        public static ElfArtPlayer Create(Transform parent, ElfArtSet art, Color hatColor, Color clothColor, int sortingOrder)
        {
            GameObject go = new GameObject("Elf Art");
            go.transform.SetParent(parent, false);
            ElfArtPlayer p = go.AddComponent<ElfArtPlayer>();
            p.art = art;
            p.body = p.Layer("Body", sortingOrder, Color.white);
            p.cloth = p.Layer("Cloth", sortingOrder + 1, clothColor);
            p.hat = p.Layer("Hat", sortingOrder + 2, hatColor);
            p.Play("Idle");
            return p;
        }

        SpriteRenderer Layer(string layerName, int order, Color tint)
        {
            GameObject go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            sr.color = tint;
            return sr;
        }

        /// <summary>동작 바꾸기. 없는 동작이면 비슷한 동작으로 대신한다.</summary>
        public void Play(string clipName)
        {
            if (art == null) return;
            ElfArtSet.Clip next = art.Resolve(clipName);
            if (next == clip) return;
            clip = next;
            time = 0f;
            frame = -1;
            Apply(0);
        }

        public void SetColors(Color hatColor, Color clothColor)
        {
            SetColors(hatColor, (Color?)clothColor);
        }

        /// <summary>clothColor가 null이면 옷 레이어를 끔 (그림의 원래 옷 색)</summary>
        public void SetColors(Color hatColor, Color? clothColor)
        {
            if (hat != null) { Color a = hat.color; hat.color = new Color(hatColor.r, hatColor.g, hatColor.b, a.a); }
            useCloth = clothColor.HasValue;
            if (cloth != null && clothColor.HasValue)
            {
                Color a = cloth.color; Color c = clothColor.Value;
                cloth.color = new Color(c.r, c.g, c.b, a.a);
            }
            if (cloth != null) cloth.enabled = visible && useCloth && cloth.sprite != null;
        }

        /// <summary>12/15 모여앉기: 그리는 순서 바꾸기 (몸 = baseOrder, 옷 +1, 모자 +2)</summary>
        public void SetSortingOrder(int baseOrder)
        {
            if (body != null) body.sortingOrder = baseOrder;
            if (cloth != null) cloth.sortingOrder = baseOrder + 1;
            if (hat != null) hat.sortingOrder = baseOrder + 2;
        }

        /// <summary>12/13 엘프 꾸미기: 그림 묶음 바꾸기 (지금 동작 이름 그대로 이어서)</summary>
        public void SetArt(ElfArtSet newArt)
        {
            if (newArt == null || newArt == art) return;
            string current = ClipName;
            art = newArt;
            clip = null;
            Play(string.IsNullOrEmpty(current) ? "Idle" : current);
        }

        public void SetLook(bool show, bool faceLeft, float alpha)
        {
            visible = show;
            SetOne(body, show, faceLeft, alpha);
            SetOne(cloth, show && useCloth, faceLeft, alpha);
            SetOne(hat, show, faceLeft, alpha);
        }

        static void SetOne(SpriteRenderer sr, bool show, bool faceLeft, float alpha)
        {
            if (sr == null) return;
            sr.enabled = show && sr.sprite != null;
            sr.flipX = faceLeft;
            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
        }

        void Update()
        {
            if (clip == null || clip.Length == 0) return;
            time += Time.deltaTime;
            int f = Mathf.FloorToInt(time * Mathf.Max(1f, clip.fps));
            f = clip.loop ? f % clip.Length : Mathf.Min(f, clip.Length - 1);
            if (f != frame) Apply(f);
        }

        void Apply(int f)
        {
            frame = f;
            if (clip == null) return;
            body.sprite = Pick(clip.body, f);
            cloth.sprite = Pick(clip.cloth, f);
            hat.sprite = Pick(clip.hat, f);
            body.enabled = visible && body.sprite != null;
            cloth.enabled = visible && useCloth && cloth.sprite != null;
            hat.enabled = visible && hat.sprite != null;
        }

        static Sprite Pick(Sprite[] list, int f)
        {
            if (list == null || list.Length == 0) return null;
            return ElfArtSet.Crisp(list[Mathf.Clamp(f, 0, list.Length - 1)]);
        }
    }
}
