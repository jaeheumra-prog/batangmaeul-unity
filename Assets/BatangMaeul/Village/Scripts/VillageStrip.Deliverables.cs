using System;
using System.Collections.Generic;
using System.IO;
using BatangMaeul.Shared;
using UnityEngine;

namespace BatangMaeul.Village
{
    public partial class VillageStrip
    {
        const int BulbSlots = 16;
        const float PopDuration = 0.38f;

        readonly SpriteRenderer[] bulbLights = new SpriteRenderer[BulbSlots];
        readonly SpriteRenderer[] bulbStars = new SpriteRenderer[BulbSlots];
        readonly List<Bulb> displayedBulbs = new List<Bulb>();
        readonly Dictionary<int, float> bulbPopStarts = new Dictionary<int, float>();
        readonly List<int> expiredBulbPops = new List<int>();
        readonly HashSet<int> seenParcels = new HashSet<int>();
        readonly HashSet<int> arrivingParcels = new HashSet<int>();
        static readonly Color[] normalBulbColors =
        {
            new Color(1f, 0.83f, 0.40f), new Color(0.97f, 0.47f, 0.45f),
            new Color(0.46f, 0.70f, 1f), new Color(0.46f, 0.82f, 0.56f)
        };
        static readonly Color darkBulb = new Color(0.28f, 0.31f, 0.36f);
        static readonly Color goldStar = new Color(1f, 0.81f, 0.33f);

        Sprite starSprite;
        Texture2D starTexture;
        Transform tree, treeLabelAnchor;
        float treeGround;
        float timeDisplayScale, treePopStart = -1f;
        int treeStage = -1;
        bool parcelWalkRequested, parcelOpening;
        bool nativeBulbArt;

        void InitializeDeliveryFeatures()
        {
            starTexture = MakePixelTexture("Village Gold Star", new Color32(255, 255, 255, 255),
                ".....#.....", ".....#.....", "....###....", "....###....",
                "###########", ".#########.", "..#######..", "...#####...",
                "...#####...", "..###.###..", "..#.....#..");
            starSprite = Sprite.Create(starTexture, new Rect(0f, 0f, 11f, 11f),
                new Vector2(0.5f, 0.5f), 11f, 0, SpriteMeshType.FullRect);
            foreach (Parcel parcel in Team.Parcels) seenParcels.Add(parcel.Id);
        }

        void DisposeDeliveryFeatures()
        {
            if (starSprite != null) Destroy(starSprite);
            if (starTexture != null) Destroy(starTexture);
        }

        void BuildTimeDisplay(float left, float width, float ground, float height, float scale)
        {
            timeDisplayScale = scale;
            nativeBulbArt = villageArt != null && villageArt.village_bulb_wire != null &&
                villageArt.village_bulb != null && villageArt.village_bulb_off != null &&
                villageArt.village_bulb_star != null;
            float bulbStep = 64f * scale / MaeulSpace.PPU;
            float wireWidth = bulbStep * BulbSlots;
            float wireLeft = left + (width - wireWidth) / 2f;
            float wireBottom = ground + height - 0.16f * scale;
            if (nativeBulbArt)
                TileStripSprite("Light Wire", villageArt.village_bulb_wire, wireLeft, wireBottom, wireWidth, scale, 2);

            Vector2 previous = default;
            for (int index = 0; index < BulbSlots; index++)
            {
                if (nativeBulbArt)
                {
                    Vector3 hook = new Vector3(wireLeft + (index + 0.5f) * bulbStep,
                        wireBottom + (32f - 18f) * scale / 200f, 0f);
                    bulbLights[index] = NativeSprite("Time Bulb", villageArt.village_bulb_off, hook, scale, 3);
                    bulbStars[index] = NativeSprite("Star Bulb", villageArt.village_bulb_star, hook, scale, 4);
                    continue;
                }

                float x = left + width * (0.18f + 0.64f * index / (BulbSlots - 1));
                float y = ground + height - (0.12f + 0.045f * (1f - Mathf.Cos(index * 0.78f))) * scale;
                if (index > 0)
                {
                    Vector2 middle = (previous + new Vector2(x, y)) * 0.5f;
                    Vector2 segment = new Vector2(x, y) - previous;
                    SpriteRenderer wire = Quad("Light Wire", middle.x, middle.y, segment.magnitude, 0.025f * scale,
                        new Color(0.37f, 0.40f, 0.49f), 2);
                    wire.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(segment.y, segment.x) * Mathf.Rad2Deg);
                }
                previous = new Vector2(x, y);
                bulbLights[index] = Quad("Time Bulb", x, y - 0.08f * scale, 0.105f * scale,
                    0.145f * scale, darkBulb, 3);
                bulbStars[index] = Quad("Star Bulb", x, y - 0.08f * scale, 0.19f * scale,
                    0.19f * scale, goldStar, 4, asset: starSprite);
                bulbStars[index].color = goldStar;
            }

            // 12/11: 나무는 땅에 붙이고(집·게시판과 같은 바닥), 「함께한 시간 · 전구」 이름표는
            //        나무 꼭대기(최대 95px)와 전구 줄(아래 끝 135px) 사이 빈 하늘에 둔다 → 나무·집·게시판을 안 가림
            treeGround = ground;
            treeLabelAnchor = new GameObject("Time Tree Label").transform;
            treeLabelAnchor.SetParent(visualRoot, false);
            treeLabelAnchor.position = new Vector3(left + width * 0.50f, ground + 1.14f * scale, 0f);
            tree = null; // 이전 그림은 이미 Visuals 루트와 함께 정리 중이다.
            RefreshBulbs(null);
        }

        void RefreshBulbs(Bulb added)
        {
            if (treeLabelAnchor == null) return;
            displayedBulbs.Clear();
            displayedBulbs.AddRange(Team.Bulbs);
            displayedBulbs.Sort((a, b) =>
            {
                int order = a.SlotStart.CompareTo(b.SlotStart);
                return order != 0 ? order : a.Id.CompareTo(b.Id);
            });
            int overflow = displayedBulbs.Count - BulbSlots;
            if (overflow > 0) displayedBulbs.RemoveRange(0, overflow);

            float now = Time.realtimeSinceStartup;
            if (added != null) bulbPopStarts[added.Id] = now;
            int stage = Mathf.Min(3, Team.Bulbs.Count / 4);
            if (tree == null || stage != treeStage)
            {
                if (stage != treeStage && added != null) treePopStart = now;
                treeStage = stage;
                BuildTree(stage);
            }

            for (int index = 0; index < BulbSlots; index++)
            {
                Bulb bulb = index < displayedBulbs.Count ? displayedBulbs[index] : null;
                bool star = bulb != null && bulb.Kind == "star";
                bulbStars[index].enabled = star;
                bulbLights[index].enabled = !star;
                if (nativeBulbArt)
                    bulbLights[index].sprite = bulb == null ? villageArt.village_bulb_off : villageArt.village_bulb;
                SetBulbSize(index, 1f);
                bulbLights[index].color = bulb == null ? (nativeBulbArt ? Color.white : darkBulb) : bulb.Kind == "meeting"
                    ? (Color)new Color32(185, 140, 224, 255) : normalBulbColors[index % normalBulbColors.Length];
            }
            AnimateTimeDisplay();
        }

        void BuildTree(int stage)
        {
            if (tree != null)
            {
                tree.gameObject.SetActive(false);
                Destroy(tree.gameObject);
            }
            tree = new GameObject("Together Time Tree").transform;
            tree.SetParent(visualRoot, false);
            float scale = timeDisplayScale;
            tree.position = new Vector3(treeLabelAnchor.position.x, treeGround, 0f);
            float x = tree.position.x;
            float y = tree.position.y;
            Sprite art = TreeArt(stage);
            if (art != null)
            {
                NativeSprite("Tree Art", art, tree.position, scale, 3, tree);
                return;
            }

            Color trunk = new Color(0.48f, 0.31f, 0.20f);
            Color leaves = new Color(0.30f, 0.62f, 0.42f);
            if (stage == 0)
            {
                Quad("Sprout Stem", x, y + 0.12f * scale, 0.065f * scale, 0.24f * scale, leaves, 3, tree);
                Quad("Sprout Leaf", x + 0.08f * scale, y + 0.22f * scale, 0.17f * scale, 0.075f * scale,
                    leaves, 3, tree).transform.rotation = Quaternion.Euler(0f, 0f, 28f);
                return;
            }

            Quad("Tree Trunk", x, y + 0.12f * scale, 0.13f * scale, 0.24f * scale, trunk, 3, tree);
            for (int level = 0; level < 4; level++)
            {
                float layerWidth = (0.68f - level * 0.15f) * scale;
                Quad("Tree Layer", x, y + (0.23f + level * 0.13f) * scale, layerWidth, 0.15f * scale,
                    Color.Lerp(leaves, new Color(0.17f, 0.42f, 0.34f), (3 - level) / 5f), 4, tree);
            }
            if (stage >= 2)
            {
                Quad("Ornament", x - 0.14f * scale, y + 0.25f * scale, 0.075f * scale, 0.075f * scale, normalBulbColors[1], 5, tree);
                Quad("Ornament", x + 0.14f * scale, y + 0.38f * scale, 0.075f * scale, 0.075f * scale, normalBulbColors[2], 5, tree);
                Quad("Ornament", x - 0.06f * scale, y + 0.49f * scale, 0.075f * scale, 0.075f * scale, goldStar, 5, tree);
            }
            if (stage == 3)
                Quad("Tree Top Star", x, y + 0.76f * scale, 0.19f * scale, 0.19f * scale,
                    Color.white, 6, tree, starSprite).color = goldStar;
        }

        Sprite TreeArt(int stage)
        {
            if (villageArt == null) return null;
            switch (stage)
            {
                case 0: return villageArt.village_tree_sprout;
                case 1: return villageArt.village_tree_grown;
                case 2: return villageArt.village_tree_decorated;
                default: return villageArt.village_tree_star;
            }
        }

        void AnimateTimeDisplay()
        {
            if (tree == null) return;
            float now = Time.realtimeSinceStartup;
            if (treePopStart >= 0f)
            {
                tree.localScale = Vector3.one * PopScale(now - treePopStart);
                if (now - treePopStart >= PopDuration) treePopStart = -1f;
            }
            if (bulbPopStarts.Count == 0) return;
            for (int index = 0; index < displayedBulbs.Count; index++)
            {
                Bulb bulb = displayedBulbs[index];
                float pop = bulbPopStarts.TryGetValue(bulb.Id, out float start) ? PopScale(now - start) : 1f;
                SetBulbSize(index, pop);
            }
            expiredBulbPops.Clear();
            foreach (KeyValuePair<int, float> animation in bulbPopStarts)
                if (now - animation.Value >= PopDuration) expiredBulbPops.Add(animation.Key);
            foreach (int id in expiredBulbPops) bulbPopStarts.Remove(id);
        }

        static float PopScale(float elapsed)
        {
            return 1f + 0.3f * Mathf.Sin(Mathf.Clamp01(elapsed / PopDuration) * Mathf.PI);
        }

        void SetBulbSize(int index, float pop)
        {
            float scale = timeDisplayScale * pop;
            if (nativeBulbArt)
            {
                bulbLights[index].transform.localScale = Vector3.one * scale;
                bulbStars[index].transform.localScale = Vector3.one * scale;
                return;
            }

            SetSpriteSize(bulbLights[index], 0.105f * scale, 0.145f * scale);
            SetSpriteSize(bulbStars[index], 0.19f * scale, 0.19f * scale);
        }

        static void SetSpriteSize(SpriteRenderer sprite, float width, float height)
        {
            Vector2 size = sprite.sprite.bounds.size;
            sprite.transform.localScale = new Vector3(width / Mathf.Max(0.0001f, size.x),
                height / Mathf.Max(0.0001f, size.y), 1f);
        }

        void DrawTimeDisplay(Camera camera)
        {
            if (treeLabelAnchor == null) return;
            Vector3 screen = camera.WorldToScreenPoint(treeLabelAnchor.position);
            string text = $"함께한 시간 · 전구 {displayedBulbs.Count}/{BulbSlots}";
            TogetherClock clock = TogetherClock.Instance;
            if (clock != null && clock.Counting && displayedBulbs.Count < BulbSlots)
            {
                double left = clock.SecondsToNext;
                text += left >= 60 ? $" · 다음 전구 {Math.Ceiling(left / 60)}분" : $" · 다음 전구 {Math.Ceiling(left)}초";
            }
            Vector2 size = MaeulGui.Tag.CalcSize(new GUIContent(text));
            DrawCenteredTag(text, size, screen.x, Mathf.Round(Screen.height - screen.y - size.y / 2f), Screen.width, MaeulGui.Tag);
        }

        // 12/11: 택배도 어떤 상태든 바로 (쪽지와 같은 규칙 → TryStartMailDelivery 위 설명)
        bool TryDispatchParcel(int toId, string path)
        {
            ITeamLink team = Team;
            if (team == null || !houses.TryGetValue(team.MyId, out House sender) ||
                !houses.TryGetValue(toId, out House recipient) || sender == recipient)
            {
                Say("배달할 집을 찾을 수 없어요");
                return false;
            }
            if (!File.Exists(path))
            {
                Say("파일을 찾을 수 없어요");
                return false;
            }

            if (VillageWalkBusy)
            {
                string errorNow = team.TrySendParcel(toId, path);
                Say(errorNow ?? recipient.Member.Name + "의 집 앞에 상자를 두고 왔어요");
                return errorNow == null;
            }

            parcelWalkRequested = true;
            IDesktopElf elf = MaeulLinks.DesktopElf;
            bool withDesktopElf = elf != null && elf.IsFree;
            Action walk = () =>
            {
                if (this == null) return;
                AutoUnfold();
                StartCoroutine(WalkMailRoute(sender, recipient, "parcel", () =>
                {
                    string error = team.TrySendParcel(toId, path);
                    Say(error ?? recipient.Member.Name + "의 집 앞에 상자를 두고 왔어요");
                    return error == null;
                }, () =>
                {
                    parcelWalkRequested = false;
                    if (withDesktopElf) elf.ComeBackToDesktop();
                }, carryingParcel: true));
            };
            if (withDesktopElf) elf.GoIntoVillage(walk);
            else walk();
            return true;
        }

        void HandleParcelChange(Parcel parcel)
        {
            if (parcel.ToId != Team.MyId || parcel.IsOpened || !seenParcels.Add(parcel.Id))
            {
                if (houses.TryGetValue(parcel.ToId, out House changedHouse)) Refresh(changedHouse);
                return;
            }

            AutoUnfold();
            if (!houses.TryGetValue(parcel.ToId, out House recipient)) return;
            if (!houses.TryGetValue(parcel.FromId, out House sender) || sender == recipient)
            {
                Refresh(recipient);
                Say("택배가 도착했어요");
                return;
            }

            arrivingParcels.Add(parcel.Id);
            Refresh(recipient);
            StartCoroutine(WalkMailRoute(sender, recipient, "parcel", () =>
            {
                arrivingParcels.Remove(parcel.Id);
                Refresh(recipient);
                Say(sender.Member.Name + "의 택배가 도착했어요");
                return true;
            }, () =>
            {
                if (arrivingParcels.Remove(parcel.Id) && recipient.Root != null) Refresh(recipient);
            }, carryingParcel: true));
        }

        bool IsWaitingParcel(Parcel parcel, int recipientId)
        {
            return parcel.ToId == recipientId && !parcel.IsOpened && !arrivingParcels.Contains(parcel.Id);
        }

        int CountWaitingParcels(int recipientId)
        {
            int count = 0;
            foreach (Parcel parcel in Team.Parcels)
                if (IsWaitingParcel(parcel, recipientId)) count++;
            return count;
        }

        Parcel OldestWaitingParcel(int recipientId)
        {
            Parcel oldest = null;
            foreach (Parcel parcel in Team.Parcels)
            {
                if (!IsWaitingParcel(parcel, recipientId)) continue;
                if (oldest == null || parcel.SentAt < oldest.SentAt ||
                    (parcel.SentAt == oldest.SentAt && parcel.Id < oldest.Id)) oldest = parcel;
            }
            return oldest;
        }

        void DrawParcelBoxes(Camera camera)
        {
            foreach (House house in houses.Values)
            {
                if (!house.Box.enabled) continue;
                int recipientId = house.Member.Id;
                int count = CountWaitingParcels(recipientId);
                if (count == 0) continue;
                Vector3 screen = camera.WorldToScreenPoint(house.BoxClickAnchor);
                float x = screen.x;
                float y = Screen.height - screen.y;
                if (count > 1)
                    GUI.Label(new Rect(x - 8f, y - 26f, 23f, 17f), count.ToString(), MaeulGui.Tag);

                Parcel parcel = OldestWaitingParcel(recipientId);
                string tooltip = parcel == null ? "택배" : Path.GetFileName(parcel.FileName) + " · " + ParcelSizeLabel(parcel.FileSize);
                Rect clickArea = new Rect(x - 14f, y - 13f, 28f, 26f);
                if (clickArea.Contains(Event.current.mousePosition)) DrawBoardSummary(tooltip, x, y - 47f);
                if (!GUI.Button(clickArea, GUIContent.none, GUIStyle.none)) continue;
                if (recipientId != Team.MyId)
                {
                    Say(house.Member.Name + "의 택배예요");
                    continue;
                }
                if (parcel != null && !parcelOpening) SaveParcel(parcel);
            }
        }

        static string ParcelSizeLabel(long bytes)
        {
            return bytes >= 1024 * 1024 ? $"{bytes / (1024f * 1024f):0.#} MB" :
                bytes >= 1024 ? $"{bytes / 1024f:0.#} KB" : $"{bytes} B";
        }

        void SaveParcel(Parcel parcel)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            parcelOpening = true;
            try
            {
                Team.OpenParcel(parcel.Id, folder, saved =>
                {
                    if (this == null) return;
                    parcelOpening = false;
                    Say(string.IsNullOrEmpty(saved) ? "택배를 저장하지 못했어요" :
                        Path.GetFileName(saved) + "을(를) 다운로드 폴더에 두었어요");
                });
            }
            catch (IOException)
            {
                parcelOpening = false;
                Say("택배를 저장하지 못했어요");
            }
            catch (UnauthorizedAccessException)
            {
                parcelOpening = false;
                Say("다운로드 폴더에 저장할 수 없어요");
            }
        }
    }
}
