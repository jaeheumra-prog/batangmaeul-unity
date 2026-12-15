using System.Collections.Generic;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul.Village
{
    public partial class VillageStrip
    {
        static readonly float[] kitRoofHeights = { 0.72f, 0.76f, 0.71f, 0.80f };
        readonly Dictionary<ElfArtSet, ElfArtSet> villageElfSets = new Dictionary<ElfArtSet, ElfArtSet>();
        GUIStyle boardInk;

        SpriteRenderer NativeSprite(string name, Sprite sprite, Vector3 anchor, float scale, int order,
            Transform parent = null)
        {
            Transform visual = new GameObject(name).transform;
            visual.SetParent(parent != null ? parent : visualRoot, false);
            visual.position = anchor;
            visual.localScale = Vector3.one * scale;
            SpriteRenderer renderer = visual.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        SpriteRenderer TileStripSprite(string name, Sprite sprite, float left, float ground, float width, float scale, int order)
        {
            Vector3 centerBottom = new Vector3(left + width / 2f, ground, 0f);
            SpriteRenderer tile = NativeSprite(name, sprite, centerBottom, scale, order);
            tile.drawMode = SpriteDrawMode.Tiled;
            tile.tileMode = SpriteTileMode.Continuous;
            tile.size = new Vector2(width / scale, sprite.rect.height / sprite.pixelsPerUnit);
            return tile;
        }

        static Sprite Variant(Sprite[] sprites, int slot)
        {
            if (sprites == null || sprites.Length == 0) return null;
            return sprites[(slot % sprites.Length + sprites.Length) % sprites.Length];
        }

        ElfArtPlayer AttachElfArt(Transform parent, MemberState member, float scale, string pose)
        {
            // 12/13 엘프 꾸미기: 고른 종류 + 고른 색 (모자, 고깔은 옷까지)
            ElfArtSet source = member == null ? ElfArtSet.ForSlot(0) : ElfArtSet.ForMember(member);
            if (source == null) return null;
            Color color = member == null ? Color.white : member.HatColor;
            ElfArtPlayer player = ElfArtPlayer.Create(parent, VillageElfArt(source), color, color, 6);
            player.SetColors(color, ElfKinds.TintsCloth(ElfKinds.Of(member)) ? (Color?)color : null);
            player.transform.localScale = Vector3.one * scale;
            player.Play(pose);
            player.SetLook(true, false, 1f);
            return player;
        }

        ElfArtSet VillageElfArt(ElfArtSet source)
        {
            if (villageElfSets.TryGetValue(source, out ElfArtSet existing)) return existing;

            ElfArtSet villageArtSet = Instantiate(source);
            villageArtSet.hideFlags = HideFlags.DontSave;
            villageArtSet.clips = new List<ElfArtSet.Clip>(source.clips.Count);
            foreach (ElfArtSet.Clip clip in source.clips)
            {
                if (clip == null || !UsesVillageWalkingRate(clip.name))
                {
                    villageArtSet.clips.Add(clip);
                    continue;
                }

                villageArtSet.clips.Add(new ElfArtSet.Clip
                {
                    name = clip.name,
                    fps = Mathf.Min(clip.fps, 7.5f),
                    loop = clip.loop,
                    body = clip.body,
                    hat = clip.hat,
                    cloth = clip.cloth,
                    bobPx = clip.bobPx
                });
            }
            villageElfSets.Add(source, villageArtSet);
            return villageArtSet;
        }

        static bool UsesVillageWalkingRate(string pose)
        {
            return pose == "Walk" || pose == "SideWalk" || pose == "BackWalk" || pose == "Carry";
        }

        void DisposeVillageElfArt()
        {
            foreach (ElfArtSet art in villageElfSets.Values)
                if (art != null) Destroy(art);
            villageElfSets.Clear();
        }

        static void PlaceHandItem(ElfArtPlayer player, SpriteRenderer item, bool faceLeft)
        {
            Vector2 hand = player.Art.HandLocalAt(player.CurrentClip, player.Frame);
            item.transform.position = player.transform.TransformPoint(
                new Vector3(faceLeft ? -hand.x : hand.x, hand.y, 0f));
        }

        Rect BoardArtArea(Camera camera, float x0, float y0, float x1, float y1)
        {
            float unit = MaeulSpace.ArtScale / 200f;
            Vector3 first = camera.WorldToScreenPoint(board.position + new Vector3((x0 - 88f) * unit, (168f - y0) * unit, 0f));
            Vector3 last = camera.WorldToScreenPoint(board.position + new Vector3((x1 - 88f) * unit, (168f - y1) * unit, 0f));
            return Rect.MinMaxRect(first.x, Screen.height - first.y, last.x, Screen.height - last.y);
        }

        void DrawBoardInk(Camera camera, string text, float x0, float y0, float x1, float y1)
        {
            Rect box = BoardArtArea(camera, x0, y0, x1, y1);
            if (box.width < 8f || box.height < 8f) return;
            if (boardInk == null)
            {
                boardInk = new GUIStyle(MaeulGui.Label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Clip,
                    padding = new RectOffset(0, 0, 0, 0),
                    richText = false,
                    wordWrap = true
                };
                boardInk.normal.textColor = new Color(0.31f, 0.18f, 0.13f);
            }
            int px = Mathf.Clamp(Mathf.RoundToInt(box.height * 0.40f), 6, 14);
            if (MaeulGui.UsingPixelFont)
            {
                // 갈무리11은 12px 격자 글꼴 → 12px이 들어가면 12px, 칸이 작으면 맑은 고딕 작은 글자 (픽셀 글꼴을 줄이면 깨짐)
                bool fits = px >= 11;
                boardInk.font = fits || MaeulGui.SystemFont == null ? MaeulGui.Label.font : MaeulGui.SystemFont;
                px = fits ? MaeulGui.FontPx(12) : px;
            }
            boardInk.fontSize = px;
            GUI.Label(box, text, boardInk);
        }

        void BuildHouseArt(House house, float scale)
        {
            Vector3 home = house.Root.position;
            float x = home.x, ground = home.y;
            int slot = HouseKinds.IndexFor(house.Member);   // 12/15 고른 집 디자인 (안 골랐으면 자리 순서)
            Sprite art = villageArt == null ? null : Variant(villageArt.village_houses, slot);
            Sprite window = villageArt == null ? null : Variant(villageArt.village_house_lights, slot);
            if (art == null)
            {
                Quad("Body", x, ground + 0.3f * scale, 0.7f * scale, 0.6f * scale,
                    new Color(0.94f, 0.9f, 0.83f), 2, house.Root);
                Quad("Roof", x, ground + 0.66f * scale, 0.84f * scale, 0.14f * scale,
                    house.Member.HatColor, 3, house.Root);
                house.RoofHeight = 0.73f * scale;
            }
            else
            {
                NativeSprite("House Art", art, home, scale, 2, house.Root);
                int kind = (slot % kitRoofHeights.Length + kitRoofHeights.Length) % kitRoofHeights.Length;
                house.RoofHeight = kitRoofHeights[kind] * scale;
                // 12/13 지붕 색 레이어 (흰·회색 그림에 내 색을 곱함). 통나무집은 지붕이 눈이라 문 리본 색이 바뀜
                Sprite roof = villageArt == null ? null : Variant(villageArt.village_house_roofs, slot);
                if (roof != null)
                {
                    house.Roof = NativeSprite("Roof Color", roof, home, scale, 3, house.Root);
                    house.Roof.color = house.Member.HatColor;
                }
            }

            house.UsesWindowOverlay = art != null && window != null;
            house.Light = house.UsesWindowOverlay
                ? NativeSprite("Window Light", window, home, scale, 3, house.Root)
                : Quad("Window Light", x, ground + 0.36f * scale, 0.2f * scale, 0.18f * scale,
                    Color.black, 4, house.Root);

            Vector3 mailbox = home + Vector3.right * (0.51f * scale);
            if (villageArt != null && villageArt.village_mailbox != null && villageArt.village_mailbox_flag_up != null)
            {
                NativeSprite("Mailbox", villageArt.village_mailbox, mailbox, scale, 3, house.Root);
                if (villageArt.village_mailbox_flag_down != null)
                    house.FlagDown = NativeSprite("Flag Down", villageArt.village_mailbox_flag_down, mailbox, scale, 4, house.Root);
                house.Flag = NativeSprite("Flag Up", villageArt.village_mailbox_flag_up, mailbox, scale, 4, house.Root);
                house.MailboxClickAnchor = mailbox + Vector3.up * (0.23f * scale);
            }
            else
            {
                house.MailboxClickAnchor = mailbox + Vector3.up * (0.32f * scale);
                house.Flag = Quad("Mail Flag", mailbox.x, house.MailboxClickAnchor.y, 0.06f * scale, 0.18f * scale,
                    new Color(0.88f, 0.32f, 0.25f), 4, house.Root);
            }

            Vector3 box = home - Vector3.right * (0.54f * scale);
            Sprite parcel = villageArt == null ? null : villageArt.village_parcel_box;
            house.Box = parcel != null ? NativeSprite("Parcel Box", parcel, box, scale, 4, house.Root) :
                Quad("Parcel Box", box.x, ground + 0.10f * scale, 0.2f * scale, 0.18f * scale,
                    new Color(0.78f, 0.31f, 0.25f), 4, house.Root);
            house.BoxClickAnchor = box + Vector3.up * (0.10f * scale);
        }
    }
}
