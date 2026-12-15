// ─────────────────────────────────────────────────────────────
// ElfLookWindow.cs  —  엘프 꾸미기 창 (12/13 채영 시안 11)
//
//  오른쪽 클릭 메뉴 「엘프 > 꾸미기…」를 누르면 열린다. 앱을 처음 켤 때도 한 번 뜬다 (ElfMenu).
//   · 미리보기 (높이 104): 마을 한 조각에 내 집, 내 엘프(손 흔들기), 이름표. 고르는 대로 바로 바뀜
//   · 엘프: 산타 / 줄무늬 / 고깔 3칸 (칸 높이 84, 사이 6). 고른 칸 = 노란 칸 + 오른쪽 위 체크. 칸 안 엘프도 지금 고른 색
//   · 색: 8색. 고른 색 = 테두리. 팀원이 이미 쓰는 색은 흐리게, 못 고름 (집·탭 점 색이 겹치지 않게)
//   · 고른 색은 엘프 모자(고깔은 옷까지), 내 집 지붕, 접힌 탭의 내 점에 같이 쓰인다
//   · [저장]을 눌러야 팀원 화면에도 바뀐다 (ITeamLink.SetMyLook). [취소]·× 는 바꾸기 전 그대로
//  창 틀·머리·아래 버튼 줄은 팀 게시판과 같다 (MaeulPanel, 폭 320)
// ─────────────────────────────────────────────────────────────
using System.Collections.Generic;
using BatangMaeul.Shared;
using BatangMaeul.Village;
using UnityEngine;

namespace BatangMaeul
{
    public class ElfLookWindow : MonoBehaviour
    {
        static ElfLookWindow instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; night = null; }

        bool open;
        string kind;
        int color;
        string house;   // 12/15 집 디자인
        VillageArtSet villageArt;
        static Texture2D night;   // 마을 그림이 없을 때 미리보기 바탕
        readonly HashSet<int> taken = new HashSet<int>();

        static ITeamLink Team { get { return MaeulLinks.Team; } }

        /// <summary>팀에 들어가 있어서 내 정보가 있으면 true</summary>
        public static bool CanOpen { get { return Team != null && Team.GetMember(Team.MyId) != null; } }
        public static bool IsOpen { get { return instance != null && instance.open; } }

        public static void Open()
        {
            if (!CanOpen) { ElfSpeech.Say("마을에 들어간 다음에 꾸밀 수 있어"); return; }
            if (instance == null)
            {
                GameObject go = new GameObject("Elf Look Window");
                instance = go.AddComponent<ElfLookWindow>();
            }
            instance.Begin();
        }

        public static void Close() { if (instance != null) instance.open = false; }

        void Begin()
        {
            MemberState me = Team.GetMember(Team.MyId);
            kind = ElfKinds.Of(me);
            color = TeamColors.IndexOf(me);
            house = HouseKinds.Of(me);
            if (villageArt == null) villageArt = Resources.Load<VillageArtSet>("VillageArtSet");
            open = true;
            DesktopState.AddLog("엘프 꾸미기 창 열기");
        }

        void Save()
        {
            Team.SetMyLook(kind, color, house);
            open = false;
            DesktopState.AddLog("엘프 꾸미기 저장: " + kind + " · " + TeamColors.Names[color] + " · " + house);
            ElfSpeech.Say("새 옷 어때?", 2.5f);
        }

        // ───────────── 그리기 ─────────────

        const float PreviewH = 104f, CardH = 84f, SwatchRowH = 18f;

        void OnGUI()
        {
            if (!open || Team == null) return;
            Matrix4x4 old = MaeulPanel.BeginScaled("look");   // 12/15 게시판처럼 넉넉한 화면에서는 크게 + 머리 줄 끌어 옮기기
            try { DrawWindow(); }
            finally { MaeulPanel.EndScaled(old); }
        }

        void DrawWindow()
        {
            MemberState me = Team.GetMember(Team.MyId);
            if (me == null) { open = false; return; }
            MaeulGui.Ensure();
            GUI.depth = -20;   // 메뉴·말풍선 위에
            float K = MaeulGui.K;

            taken.Clear();
            foreach (MemberState m in Team.Members) if (!m.IsMe) taken.Add(TeamColors.IndexOf(m));

            float height = MaeulPanel.ContentTop + PreviewH + MaeulPanel.Gap + MaeulPanel.SectionH + 2f + CardH + MaeulPanel.Gap +
                           MaeulPanel.SectionH + 2f + SwatchRowH + 4f + 16f + MaeulPanel.Gap +
                           MaeulPanel.SectionH + 2f + 26f + MaeulPanel.Gap + MaeulPanel.ButtonH + MaeulPanel.BottomPad;
            Rect panel = MaeulPanel.Place(height, Screen.width / 2f, VillageTopGui() - 40f * K);
            bool back, close;
            MaeulPanel.Frame(panel, "엘프·집 꾸미기", null, false, out back, out close);
            if (close) { open = false; return; }

            float x = panel.x + MaeulPanel.Pad * K, w = panel.width - MaeulPanel.Pad * 2f * K;
            float y = panel.y + MaeulPanel.ContentTop * K;
            Color tint = TeamColors.Get(color);
            Color? cloth = ElfKinds.TintsCloth(kind) ? (Color?)tint : null;

            // 미리보기
            DrawPreview(new Rect(x, y, w, PreviewH * K), me, tint, cloth);
            y += (PreviewH + MaeulPanel.Gap) * K;

            // 엘프 종류 3칸
            y = MaeulPanel.SectionLabel(panel, y, "엘프");
            float cw = Mathf.Floor((w - 12f * K) / 3f);
            for (int i = 0; i < ElfKinds.Ids.Length; i++)
            {
                string id = ElfKinds.Ids[i];
                Rect card = new Rect(x + i * (cw + 6f * K), y, i == 2 ? w - 2f * (cw + 6f * K) : cw, CardH * K);
                bool on = id == kind;
                if (GUI.Button(card, GUIContent.none, MaeulPanel.NoFixed(on ? MaeulGui.RowHover : MaeulGui.Button))) kind = id;
                ElfArtSet art = ElfArtSet.ForKind(id) ?? ElfArtSet.Current;
                float cell = 64f * K;
                MaeulPanel.DrawElf(new Rect(Mathf.Round(card.center.x - cell / 2f), card.y - 2f * K, cell, cell), art, "Idle", Time.realtimeSinceStartup,
                    tint, ElfKinds.TintsCloth(id) ? (Color?)tint : null);
                GUI.Label(new Rect(card.x, card.y + 62f * K, card.width, 16f * K), ElfKinds.Names[i], MaeulPanel.Center);
                if (on && MaeulGui.IconCheck != null)
                {
                    float cs = MaeulGui.IconCheck.width;
                    GUI.DrawTexture(new Rect(Mathf.Round(card.xMax - 14f * K - cs / 2f), Mathf.Round(card.y + 13f * K - cs / 2f), cs, cs), MaeulGui.IconCheck);
                }
            }
            y += (CardH + MaeulPanel.Gap) * K;

            // 색 8개
            y = MaeulPanel.SectionLabel(panel, y, "색");
            float first = panel.x + 23f * K, last = panel.xMax - 24f * K;
            float pitch = (last - first) / (TeamColors.Count - 1);
            float cy = y + SwatchRowH * K / 2f;
            for (int i = 0; i < TeamColors.Count; i++)
            {
                float cx = Mathf.Round(first + i * pitch);
                bool blocked = taken.Contains(i) && i != color;
                DrawSwatch(cx, cy, TeamColors.Get(i), blocked ? 0.35f : 1f, i == color);
                Rect hit = new Rect(cx - 12f * K, cy - 12f * K, 24f * K, 24f * K);
                if (!blocked && GUI.Button(hit, new GUIContent("", TeamColors.Names[i]), GUIStyle.none)) color = i;
            }
            y += (SwatchRowH + 4f) * K;
            GUI.Label(new Rect(x, y, w, 16f * K), TeamColors.Names[color] + " · 집 지붕과 접힌 탭 점도 이 색이 돼요", MaeulPanel.Muted);
            y += (16f + MaeulPanel.Gap) * K;

            // 12/15 집 디자인 4개 (고른 것 = 초록). 미리보기 집이 바로 바뀜
            y = MaeulPanel.SectionLabel(panel, y, "집");
            float hw = Mathf.Floor((w - 18f * K) / 4f);
            for (int i = 0; i < HouseKinds.Ids.Length; i++)
            {
                bool on = HouseKinds.Ids[i] == house;
                Rect r = new Rect(x + i * (hw + 6f * K), y, i == 3 ? w - 3f * (hw + 6f * K) : hw, 26f * K);
                if (GUI.Button(r, HouseKinds.Names[i], MaeulPanel.NoFixed(on ? MaeulGui.ButtonOn : MaeulGui.Button))) house = HouseKinds.Ids[i];
            }
            y += (26f + MaeulPanel.Gap) * K;

            int pressed = MaeulPanel.ButtonRow(panel, y, "취소", "저장", true);
            if (pressed == 1) { open = false; return; }
            if (pressed == 2) { Save(); return; }

            // 창 위를 누른 건 뒤의 엘프·마을이 받지 않게
            Event e = Event.current;
            if (e.type == EventType.MouseDown && panel.Contains(e.mousePosition)) e.Use();
        }

        static void DrawSwatch(float cx, float cy, Color c, float alpha, bool ring)
        {
            float K = MaeulGui.K;
            Color old = GUI.color;
            Texture2D dot = MaeulGui.Swatch != null ? MaeulGui.Swatch : Texture2D.whiteTexture;
            float s = MaeulGui.Swatch != null ? dot.width : 12f * K;
            GUI.color = new Color(c.r, c.g, c.b, alpha * old.a);
            GUI.DrawTexture(new Rect(Mathf.Round(cx - s / 2f), Mathf.Round(cy - s / 2f), s, s), dot);
            GUI.color = old;
            if (!ring) return;
            Texture2D r = MaeulGui.SwatchRing;
            if (r != null) GUI.DrawTexture(new Rect(Mathf.Round(cx - r.width / 2f), Mathf.Round(cy - r.height / 2f), r.width, r.height), r);
        }

        /// <summary>마을 한 조각: 띠 배경 + 눈 바닥 + 내 집(지붕 색) + 내 엘프(손 흔들기) + 이름표</summary>
        void DrawPreview(Rect r, MemberState me, Color tint, Color? cloth)
        {
            float K = MaeulGui.K;
            GUI.BeginGroup(r);
            Rect inner = new Rect(0f, 0f, r.width, r.height);
            float px = K / 2f;   // 2배 그림 1칸 = 화면 K/2 px (마을과 같은 비율, 배율 1)
            Sprite bg = villageArt != null ? villageArt.village_background : null;
            if (bg != null) Tile(inner, bg, px);
            else
            {
                if (night == null) night = MaeulGui.Solid(new Color(0.12f, 0.12f, 0.28f));
                GUI.DrawTexture(inner, night);
            }
            Sprite ground = villageArt != null ? villageArt.village_ground : null;
            if (ground != null) Tile(new Rect(0f, r.height - ground.rect.height * px, r.width, ground.rect.height * px), ground, px);

            // 내 집 (자리 번호의 집 + 지붕 색)
            int design = Mathf.Max(0, HouseKinds.IndexOf(house));
            Sprite houseArt = Variant(villageArt != null ? villageArt.village_houses : null, design);
            if (houseArt != null)
            {
                float hw = houseArt.rect.width * px, hh = houseArt.rect.height * px;
                Rect hr = new Rect(Mathf.Round(96f * K - hw / 2f), r.height - hh, hw, hh);
                MaeulPanel.DrawSprite(hr, houseArt, Color.white);
                Sprite roof = Variant(villageArt.village_house_roofs, design);
                if (roof != null) MaeulPanel.DrawSprite(hr, roof, tint);
            }

            // 내 엘프 (손 흔들기) + 이름표
            ElfArtSet art = ElfArtSet.ForKind(kind) ?? ElfArtSet.Current;
            float cell = 64f * K;
            float feet = r.height - 4f * K;
            Rect er = new Rect(Mathf.Round(186f * K - cell / 2f), feet - cell, cell, cell);
            MaeulPanel.DrawElf(er, art, "Wave", Time.realtimeSinceStartup, tint, cloth);
            string label = me.Name + " · " + StatusStyle.Get(me.Status).Label;
            MaeulGui.Nameplate(new Vector2(er.center.x, er.y + 6f * K), label, MaeulGui.StatusColor(me.Status));
            GUI.EndGroup();
        }

        static void Tile(Rect r, Sprite s, float px)
        {
            float tw = s.rect.width * px, th = s.rect.height * px;
            if (tw < 1f) return;
            for (float x = r.x; x < r.xMax; x += tw)
                MaeulPanel.DrawSprite(new Rect(x, r.yMax - th, tw, th), s, Color.white);
        }

        static Sprite Variant(Sprite[] list, int slot)
        {
            if (list == null || list.Length == 0) return null;
            return list[((slot % list.Length) + list.Length) % list.Length];
        }

        static float VillageTopGui()
        {
            Camera cam = Camera.main;
            IVillageStrip v = MaeulLinks.Village;
            if (cam == null || v == null) return Screen.height * 0.75f;
            Vector3 p = cam.WorldToScreenPoint(new Vector3(0f, v.TopY, 0f));
            return Screen.height - p.y;
        }
    }
}
