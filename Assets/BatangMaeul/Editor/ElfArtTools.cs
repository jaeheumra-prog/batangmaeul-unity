// ─────────────────────────────────────────────────────────────
// ElfArtTools.cs  —  에셋팀 그림 받기 도구 (에디터 전용)
//
//  1) Art 폴더 그림 자동 설정
//     Assets/BatangMaeul/Art/ 아래 PNG는 넣는 순간 자동으로 아래처럼 맞춰진다 (에셋팀 전달 메모 기준).
//       · Sprite, 1유닛 = 200px (2배 그림), 압축 없음, 밉맵 없음
//       · Filter Mode = Point (픽셀 그림이 뿌옇게 번지지 않게)
//       · 기준점: 아래 가운데. 전구(village_bulb_off/on/star)만 위 가운데, 아이콘·UI는 가운데
//       · 좌우로 반복해서 까는 그림(village_band_bg, village_ground, village_bulb_wire)은 Repeat
//       · UI 그림은 읽기 허용 (배율 100%에서 반으로 줄여 쓰려고)
//
//  2) 메뉴 "바탕화면 마을 > 엘프 그림 연결하기"
//     Art/Elf 의 elf_동작_번호(_hat/_cloth).png, item_*.png, door(_open).png 를 읽어서 엘프 그림 묶음을 만든다.
//       · Art/Elf/santa, stripe, hood 처럼 종류별 폴더가 있으면 종류마다 하나씩
//         (Resources/ElfArtSets/ElfArtSet_종류.asset). 멤버 자리 번호로 종류가 정해진다.
//       · Art/Elf/elf_points.json 이 있으면 종류별 Carry 손 위치를 읽는다.
//
//  3) 메뉴 "바탕화면 마을 > 시험용 엘프 그림 만들기"
//     진짜 그림이 오기 전에 연결이 잘 되는지 보려고, Art/Elf_Test 에 규칙대로 된 가짜 PNG를 만든다.
//     Art/Elf 에 진짜 그림이 하나라도 있으면 '연결하기'는 항상 진짜 그림을 먼저 쓴다.
//
//  4) 메뉴 "바탕화면 마을 > 엘프 그림 연결 끊기" → 임시 그림으로 돌아감
//
//  ※ 그림이 Sprite로 안 들어와 있으면 '연결하기'가 먼저 설정을 고친다.
//    따로 고치려면 메뉴 "바탕화면 마을 > 그림 설정 다시 맞추기 (Art 폴더)"
//
//  5) 메뉴 "바탕화면 마을 > UI 그림 연결하기 / UI 그림 연결 끊기"
//     Art/UI 의 ui_*.png 와 ui_sizes.json(9-slice 테두리), 갈무리11 글꼴을 읽어서 Resources/UiArtSet.asset 을 만든다.
// ─────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace BatangMaeul.EditorTools
{
    public class MaeulArtImport : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/BatangMaeul/Art";
        static readonly string[] TiledFiles = { "village_band_bg", "village_ground", "village_bulb_wire" };

        // 설정을 바꾸면 이 숫자를 올린다 → 유니티가 Art 그림을 새 설정으로 다시 가져옴
        public override uint GetVersion() { return 3; }

        // 픽셀 글꼴: 갈무리11은 12px, Neo둥근모는 16px. 계단 그대로(Hinted Raster)
        void OnPreprocessAsset()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(ArtRoot + "/") || !p.ToLowerInvariant().EndsWith(".ttf")) return;
            TrueTypeFontImporter fi = assetImporter as TrueTypeFontImporter;
            if (fi == null) return;
            fi.fontSize = p.ToLowerInvariant().Contains("galmuri") ? UiArtSet.FontPx : 16;
            fi.fontRenderingMode = FontRenderingMode.HintedRaster;
        }

        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(ArtRoot + "/")) return;
            try { Apply((TextureImporter)assetImporter, p); }
            catch (System.Exception e) { Debug.LogError("[마을] 그림 설정 실패: " + p + " → " + e.Message); }
        }

        /// <summary>그림마다 기준점: 아래 가운데. 전구만 위 가운데, 아이콘·UI는 가운데</summary>
        public static SpriteAlignment AlignFor(string path)
        {
            string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (file.StartsWith("village_bulb_") && file != "village_bulb_wire") return SpriteAlignment.TopCenter;
            if (path.Contains("/Art/UI/") || file.StartsWith("icon_")) return SpriteAlignment.Center;
            return SpriteAlignment.BottomCenter;
        }

        public static Vector2 PivotFor(string path)
        {
            switch (AlignFor(path))
            {
                case SpriteAlignment.TopCenter: return new Vector2(0.5f, 1f);
                case SpriteAlignment.Center: return new Vector2(0.5f, 0.5f);
                default: return new Vector2(0.5f, 0f);
            }
        }

        /// <summary>픽셀 그림 설정을 맞춘다. 하나라도 바꿨으면 true</summary>
        public static bool Apply(TextureImporter ti, string path)
        {
            string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            bool ui = path.Contains("/Art/UI/");
            bool tiled = System.Array.IndexOf(TiledFiles, file) >= 0;
            SpriteAlignment align = AlignFor(path);
            TextureWrapMode wrap = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

            bool changed = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!Mathf.Approximately(ti.spritePixelsPerUnit, ElfArtSet.PixelsPerUnit)) { ti.spritePixelsPerUnit = ElfArtSet.PixelsPerUnit; changed = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; changed = true; }   // 픽셀이 번지지 않게
            if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
            if (ti.isReadable != ui) { ti.isReadable = ui; changed = true; }

            TextureImporterSettings s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            if (s.spriteAlignment != (int)align || s.spriteMeshType != SpriteMeshType.FullRect)
            {
                s.spriteAlignment = (int)align;
                s.spriteMeshType = SpriteMeshType.FullRect;   // 좌우 반복(Tiled)·9-slice가 깨지지 않게
                ti.SetTextureSettings(s);
                changed = true;
            }
            return changed;
        }

        /// <summary>폴더 안 그림 중 설정이 틀린 것을 고쳐서 다시 가져온다. 고친 장 수를 돌려준다</summary>
        public static int FixFolder(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return 0;
            List<string> paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
                paths.Add(AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/'));
            int count = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in paths)
                {
                    TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) continue;
                    if (Apply(ti, path)) { ti.SaveAndReimport(); count++; }
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            if (count > 0)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[마을] 그림 " + count + "장의 가져오기 설정을 고쳤어요 (Sprite · Point · 압축 없음 · 1유닛=200px)");
            }
            return count;
        }

        [MenuItem("바탕화면 마을/그림 설정 다시 맞추기 (Art 폴더)", false, 39)]
        static void FixMenu()
        {
            int n = FixFolder(ArtRoot);
            EditorUtility.DisplayDialog("바탕화면 마을",
                n == 0 ? "Art 폴더 그림 설정이 모두 맞아요." : "그림 " + n + "장의 설정을 고쳐서 다시 가져왔어요.", "확인");
        }
    }

    public static class ElfArtTools
    {
        const string ArtRoot = "Assets/BatangMaeul/Art";
        const string ElfFolder = ArtRoot + "/Elf";
        const string TestFolder = ArtRoot + "/Elf_Test";
        const string ResourcesFolder = "Assets/BatangMaeul/Resources";
        const string SetPath = ResourcesFolder + "/ElfArtSet.asset";
        const string VariantsFolder = ResourcesFolder + "/" + ElfArtSet.VariantFolder;

        static readonly string[] Required = { "Idle", "Walk", "Jump", "Fall", "Land", "Work", "Held", "Carry" };
        static readonly Dictionary<string, string> Canon = new Dictionary<string, string>
        {
            { "idle", "Idle" }, { "walk", "Walk" }, { "jump", "Jump" }, { "fall", "Fall" }, { "land", "Land" },
            { "work", "Work" }, { "held", "Held" }, { "carry", "Carry" }, { "talk", "Talk" }, { "push", "Push" },
            { "megaphone", "Megaphone" }, { "sit", "Sit" }, { "sleep", "Sleep" }, { "wave", "Wave" }, { "sign", "Sign" },
            // 옆모습(오른쪽을 봄)·뒷모습
            { "side_walk", "SideWalk" }, { "side_idle", "SideIdle" }, { "back_walk", "BackWalk" }, { "back_idle", "BackIdle" },
        };
        // 동작별 속도 (에셋팀 메모: 기본 초당 10프레임, Idle은 5 추천)
        static readonly Dictionary<string, float> Fps = new Dictionary<string, float> { { "Idle", 5f }, { "SideIdle", 5f }, { "BackIdle", 5f } };

        /// <summary>side_walk → SideWalk</summary>
        static string ClipName(string key)
        {
            string name;
            if (Canon.TryGetValue(key, out name)) return name;
            StringBuilder b = new StringBuilder();
            foreach (string part in key.Split('_'))
                if (part.Length > 0) b.Append(char.ToUpperInvariant(part[0])).Append(part.Substring(1));
            return b.ToString();
        }
        // 한 번만 재생하는 동작 (Fall은 떨어지는 동안 반복)
        static readonly string[] Once = { "Jump", "Land" };

        // ───────────── 연결하기 ─────────────

        [MenuItem("바탕화면 마을/엘프 그림 연결하기", false, 40)]
        public static void LinkMenu()
        {
            string folder = HasElfPngs(ElfFolder) ? ElfFolder : HasElfPngs(TestFolder) ? TestFolder : null;
            if (folder == null)
            {
                EditorUtility.DisplayDialog("바탕화면 마을",
                    "엘프 그림이 아직 없어요.\n\nAssets/BatangMaeul/Art/Elf 에 elf_idle_01.png 같은 그림을 넣거나, " +
                    "'시험용 엘프 그림 만들기'를 먼저 눌러 보세요.", "확인");
                return;
            }
            string report = Link(folder);
            // 마을 그림 묶음(팀원)에 빈 칸이 있으면 같이 채운다
            string village = VillageArtRepair.Repair();
            if (!string.IsNullOrEmpty(village)) report += "\n\n[마을] " + village;
            EditorUtility.DisplayDialog("바탕화면 마을", report, "확인");
        }

        [MenuItem("바탕화면 마을/엘프 그림 연결 끊기", false, 42)]
        public static void Unlink()
        {
            bool any = AssetDatabase.LoadAssetAtPath<ElfArtSet>(SetPath) != null;
            if (any) AssetDatabase.DeleteAsset(SetPath);
            if (AssetDatabase.IsValidFolder(VariantsFolder)) { AssetDatabase.DeleteAsset(VariantsFolder); any = true; }
            if (!any)
            {
                EditorUtility.DisplayDialog("바탕화면 마을", "연결된 엘프 그림이 없어요.", "확인");
                return;
            }
            Debug.Log("[마을] 엘프 그림 연결을 끊었어요. 다음 Play부터 임시 그림을 써요.");
        }

        static bool HasElfPngs(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return false;
            foreach (string guid in AssetDatabase.FindAssets("elf_ t:Texture2D", new[] { folder }))
                if (Path.GetFileName(AssetDatabase.GUIDToAssetPath(guid)).ToLowerInvariant().StartsWith("elf_")) return true;
            return false;
        }

        /// <summary>폴더 바로 안(하위 폴더 제외)의 그림 경로</summary>
        static List<string> DirectPngs(string folder)
        {
            List<string> list = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (Path.GetDirectoryName(path).Replace('\\', '/') == folder) list.Add(path);
            }
            list.Sort(string.CompareOrdinal);
            return list;
        }

        static bool DirectHasElf(string folder)
        {
            foreach (string path in DirectPngs(folder))
                if (Path.GetFileName(path).ToLowerInvariant().StartsWith("elf_")) return true;
            return false;
        }

        static Sprite SpriteAt(string path) { return AssetDatabase.LoadAssetAtPath<Sprite>(path); }

        static int madeSprites;
        static string firstMadeInfo;

        /// <summary>그림 → Sprite. 유니티가 Sprite를 만들어 두지 않았으면 도구가 직접 만들어 묶음 안에 넣는다</summary>
        static Sprite Resolve(string path, ElfArtSet owner)
        {
            if (string.IsNullOrEmpty(path)) return null;
            Sprite sp = SpriteAt(path);
            if (sp != null) return sp;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) return null;
            if (firstMadeInfo == null) firstMadeInfo = Describe(path);
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), MaeulArtImport.PivotFor(path),
                ElfArtSet.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sp.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.AddObjectToAsset(sp, owner);
            madeSprites++;
            return sp;
        }

        /// <summary>문제 찾기용: 그림 가져오기 상태</summary>
        static string Describe(string path)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            StringBuilder d = new StringBuilder(Path.GetFileName(path));
            if (ti != null) d.Append(" · 종류 " + ti.textureType + " · Sprite Mode " + ti.spriteImportMode + " · PPU " + ti.spritePixelsPerUnit);
            d.Append(" · 안에 든 것:");
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o != null) d.Append(" " + o.GetType().Name);
            return d.ToString();
        }

        static void ClearMadeSprites(ElfArtSet set)
        {
            string path = AssetDatabase.GetAssetPath(set);
            if (string.IsNullOrEmpty(path)) return;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is Sprite) Object.DestroyImmediate(o, true);
        }

        static string ImportType(string path)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            return ti != null ? ti.textureType.ToString() : "가져오기 안 됨";
        }

        static string Link(string folder)
        {
            List<string> problems = new List<string>();
            StringBuilder sb = new StringBuilder();
            bool test = folder == TestFolder;
            // 그림이 Sprite로 안 들어와 있으면 먼저 고친다 (자동 설정이 안 걸린 채 들어온 경우)
            int fixedCount = MaeulArtImport.FixFolder(ArtRoot);
            sb.AppendLine((test ? "시험용 그림" : "에셋팀 그림") + "을 연결했어요. 다음 Play부터 써요.");
            if (fixedCount > 0) sb.AppendLine("(그림 " + fixedCount + "장의 가져오기 설정을 먼저 고쳤어요)");
            sb.AppendLine();

            // 공통: 손에 드는 물건, 문
            madeSprites = 0;
            firstMadeInfo = null;
            Dictionary<string, string> items = new Dictionary<string, string>();
            foreach (string path in DirectPngs(folder))
            {
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (file.StartsWith("item_")) items[file.Substring(5)] = path;
            }
            string door = FindArt(folder, "door"), doorOpen = FindArt(folder, "door_open");

            // 종류별 폴더 (santa, stripe, hood …)
            List<string> variantDirs = new List<string>();
            foreach (string sub in AssetDatabase.GetSubFolders(folder))
            {
                string d = sub.Replace('\\', '/');
                if (DirectHasElf(d)) variantDirs.Add(d);
            }
            variantDirs.Sort(string.CompareOrdinal);

            if (!AssetDatabase.IsValidFolder(ResourcesFolder)) AssetDatabase.CreateFolder("Assets/BatangMaeul", "Resources");
            List<string> handOrder = new List<string>();
            Dictionary<string, Vector2> hands = ReadHandPoints(folder, handOrder);
            variantDirs.Sort((x, y) =>
            {
                int ix = handOrder.IndexOf(Path.GetFileName(x).ToLowerInvariant()), iy = handOrder.IndexOf(Path.GetFileName(y).ToLowerInvariant());
                if (ix < 0) ix = 1000; if (iy < 0) iy = 1000;
                return ix != iy ? ix.CompareTo(iy) : string.CompareOrdinal(x, y);
            });
            List<ElfArtSet> made = new List<ElfArtSet>();

            if (variantDirs.Count > 0)
            {
                // 종류별 묶음. 예전 한 벌짜리 묶음은 지운다
                if (AssetDatabase.LoadAssetAtPath<ElfArtSet>(SetPath) != null) AssetDatabase.DeleteAsset(SetPath);
                if (AssetDatabase.IsValidFolder(VariantsFolder)) AssetDatabase.DeleteAsset(VariantsFolder);
                AssetDatabase.CreateFolder(ResourcesFolder, ElfArtSet.VariantFolder);
                if (DirectHasElf(folder)) problems.Add("Art/Elf 바로 아래의 엘프 그림은 종류 폴더가 있어서 건너뜀");

                sb.AppendLine("엘프 " + variantDirs.Count + "종 (멤버 자리 번호 0, 1, 2 … 순서대로 아래 순서의 엘프를 씀)");
                foreach (string dir in variantDirs)
                {
                    string variant = Path.GetFileName(dir).ToLowerInvariant();
                    ElfArtSet set = ScriptableObject.CreateInstance<ElfArtSet>();
                    AssetDatabase.CreateAsset(set, VariantsFolder + "/ElfArtSet_" + variant + ".asset");
                    int idx = handOrder.IndexOf(variant);
                    set.order = idx >= 0 ? idx : 100 + variantDirs.IndexOf(dir);   // elf_points.json 순서, 그다음 이름 순
                    Fill(set, dir, variant, items, door, doorOpen, hands, test, problems, sb);
                    made.Add(set);
                }
            }
            else
            {
                if (AssetDatabase.IsValidFolder(VariantsFolder)) AssetDatabase.DeleteAsset(VariantsFolder);
                ElfArtSet set = AssetDatabase.LoadAssetAtPath<ElfArtSet>(SetPath);
                if (set == null)
                {
                    set = ScriptableObject.CreateInstance<ElfArtSet>();
                    AssetDatabase.CreateAsset(set, SetPath);
                }
                Fill(set, folder, "", items, door, doorOpen, hands, test, problems, sb);
                made.Add(set);
            }
            AssetDatabase.SaveAssets();

            List<string> missing = new List<string>();
            foreach (string r in Required) if (made.Count > 0 && made[0].Find(r) == null) missing.Add(r);
            sb.AppendLine("\n물건 " + items.Count + "개, 문 " + (door != null ? "있음" : "없음 (임시 문 사용)") +
                (doorOpen != null ? " · 열린 문 있음" : ""));
            if (madeSprites > 0)
            {
                sb.AppendLine("\n※ 유니티가 Sprite를 만들어 두지 않은 그림 " + madeSprites + "장은 도구가 직접 만들어 연결했어요 (그대로 써도 돼요).");
                Debug.LogWarning("[마을] Sprite를 도구가 직접 만듦 " + madeSprites + "장. 예: " + firstMadeInfo);
            }
            if (missing.Count > 0) sb.AppendLine("아직 없는 1순위 동작: " + string.Join(", ", missing.ToArray()) + " (비슷한 동작으로 대신함)");
            if (made.Count > 0 && made[0].Find("Idle") == null) sb.AppendLine("\n※ Idle 그림이 없으면 진짜 그림을 쓰지 않아요. elf_idle_01.png부터 넣어 주세요.");
            if (problems.Count > 0)
            {
                sb.AppendLine("\n확인할 것:");
                for (int i = 0; i < problems.Count && i < 8; i++) sb.AppendLine("· " + problems[i]);
                if (problems.Count > 8) sb.AppendLine("· 그 밖에 " + (problems.Count - 8) + "개 (Console 참고)");
                foreach (string pr in problems) Debug.LogWarning("[마을] 엘프 그림: " + pr);
            }
            Debug.Log("[마을] " + sb.ToString().Replace("\n", " "));
            return sb.ToString();
        }

        /// <summary>Art/Elf 바로 안, 없으면 Art/Village 에서 찾는다 (문 그림)</summary>
        static string FindArt(string folder, string file)
        {
            string a = folder + "/" + file + ".png", b = ArtRoot + "/Village/" + file + ".png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(a) != null) return a;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(b) != null) return b;
            return null;
        }

        static void Fill(ElfArtSet set, string dir, string variant, Dictionary<string, string> items, string door, string doorOpen,
            Dictionary<string, Vector2> hands, bool test, List<string> problems, StringBuilder sb)
        {
            ClearMadeSprites(set);   // 지난번에 도구가 만든 Sprite는 지우고 다시
            // 동작 → (번호 → [몸, 모자, 옷])
            Dictionary<string, SortedDictionary<int, Sprite[]>> frames = new Dictionary<string, SortedDictionary<int, Sprite[]>>();
            Regex rx = new Regex(@"^elf_([a-z]+(?:_[a-z]+)*)_(\d+)(?:_(hat|cloth))?$");   // 예: elf_side_walk_01_hat
            string label = string.IsNullOrEmpty(variant) ? "" : variant + "/";

            foreach (string path in DirectPngs(dir))
            {
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                Match m = rx.Match(file);
                if (!m.Success)
                {
                    if (!file.StartsWith("item_") && file != "door" && file != "door_open")
                        problems.Add(label + Path.GetFileName(path) + ": 이름 규칙과 달라서 건너뜀");
                    continue;
                }
                Sprite sprite = Resolve(path, set);
                if (sprite == null) { problems.Add(label + Path.GetFileName(path) + ": Sprite로 읽히지 않음 (지금 종류: " + ImportType(path) + ")"); continue; }
                string anim = m.Groups[1].Value;
                int number = int.Parse(m.Groups[2].Value);
                int layer = m.Groups[3].Success ? (m.Groups[3].Value == "hat" ? 1 : 2) : 0;
                SortedDictionary<int, Sprite[]> byNumber;
                if (!frames.TryGetValue(anim, out byNumber)) { byNumber = new SortedDictionary<int, Sprite[]>(); frames[anim] = byNumber; }
                Sprite[] slot;
                if (!byNumber.TryGetValue(number, out slot)) { slot = new Sprite[3]; byNumber[number] = slot; }
                slot[layer] = sprite;
                if (sprite.texture != null && (sprite.texture.width != 128 || sprite.texture.height != 128))
                    problems.Add(label + Path.GetFileName(path) + ": 크기가 " + sprite.texture.width + "×" + sprite.texture.height + " (규격은 128×128)");
            }

            set.variant = variant;
            set.clips.Clear();
            int layered = 0;
            List<string> noBody = new List<string>();
            foreach (KeyValuePair<string, SortedDictionary<int, Sprite[]>> kv in frames)
            {
                string name = ClipName(kv.Key);
                List<Sprite> body = new List<Sprite>(), hat = new List<Sprite>(), cloth = new List<Sprite>();
                foreach (Sprite[] slot in kv.Value.Values)
                {
                    if (slot[0] == null) continue;           // 몸 그림이 없는 번호는 건너뜀
                    body.Add(slot[0]); hat.Add(slot[1]); cloth.Add(slot[2]);
                }
                if (body.Count == 0) { noBody.Add(name); continue; }

                ElfArtSet.Clip clip = new ElfArtSet.Clip();
                clip.name = name;
                float fps;
                clip.fps = Fps.TryGetValue(name, out fps) ? fps : 10f;
                clip.loop = System.Array.IndexOf(Once, name) < 0;
                clip.body = body.ToArray();
                clip.hat = hat.Exists(x => x != null) ? hat.ToArray() : new Sprite[0];
                clip.cloth = cloth.Exists(x => x != null) ? cloth.ToArray() : new Sprite[0];
                clip.bobPx = name == "Carry" ? BobPx(body) : new float[0];
                if (clip.hat.Length > 0 || clip.cloth.Length > 0) layered++;
                set.clips.Add(clip);
            }
            set.clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (noBody.Count > 0)
                problems.Add((string.IsNullOrEmpty(variant) ? "" : variant + ": ") + "색 레이어만 있고 원래 그림이 없는 동작 " +
                    string.Join(", ", noBody.ToArray()) + " (원래 그림이 오면 다시 연결)");

            string tmp;
            set.itemNote = items.TryGetValue("note", out tmp) ? Resolve(tmp, set) : null;
            set.itemCard = items.TryGetValue("card", out tmp) ? Resolve(tmp, set) : null;
            set.itemBox = items.TryGetValue("box", out tmp) ? Resolve(tmp, set) : null;
            set.itemBook = items.TryGetValue("book", out tmp) ? Resolve(tmp, set) : null;
            set.itemPencil = items.TryGetValue("pencil", out tmp) ? Resolve(tmp, set) : null;
            Vector2 hand;
            if (hands.TryGetValue(variant, out hand) || hands.TryGetValue("", out hand)) set.handPointPx = hand;
            set.door = Resolve(door, set);
            set.doorOpen = Resolve(doorOpen, set);
            set.isTestArt = test;
            EditorUtility.SetDirty(set);

            sb.AppendLine("· " + (string.IsNullOrEmpty(variant) ? "엘프" : variant) + ": 동작 " + set.clips.Count + "가지" +
                (layered > 0 ? " (모자·옷 색 레이어 있음)" : " (색 레이어 없음 → 원래 색)") +
                ", 손 위치 " + set.handPointPx.x + ", " + set.handPointPx.y);
        }

        /// <summary>프레임마다 몸이 얼마나 내려갔는지 (그림 맨 윗줄 기준, px). 들고 있는 물건을 손에 맞춰 움직이려고</summary>
        static float[] BobPx(List<Sprite> body)
        {
            int n = body.Count;
            int[] tops = new int[n];
            int highest = int.MinValue;
            string project = Path.GetDirectoryName(Application.dataPath);
            for (int i = 0; i < n; i++)
            {
                tops[i] = -1;
                string path = body[i] != null && body[i].texture != null ? AssetDatabase.GetAssetPath(body[i].texture) : null;
                if (string.IsNullOrEmpty(path)) continue;
                string full = Path.Combine(project, path);
                if (!File.Exists(full)) continue;
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (t.LoadImage(File.ReadAllBytes(full)))
                {
                    Color32[] px = t.GetPixels32();
                    for (int y = t.height - 1; y >= 0 && tops[i] < 0; y--)
                        for (int x = 0; x < t.width; x++)
                            if (px[y * t.width + x].a > 0) { tops[i] = y; break; }
                }
                Object.DestroyImmediate(t);
                if (tops[i] > highest) highest = tops[i];
            }
            float[] bob = new float[n];
            for (int i = 0; i < n; i++) bob[i] = tops[i] < 0 ? 0f : tops[i] - highest;
            return bob;
        }

        /// <summary>elf_points.json → 종류별 손 위치 (아래 가운데 기준 px). 예: {"santa": {"carry_hand_x": 67, "carry_hand_from_bottom": 25}}</summary>
        static Dictionary<string, Vector2> ReadHandPoints(string folder, List<string> order)
        {
            Dictionary<string, Vector2> result = new Dictionary<string, Vector2>();
            string project = Path.GetDirectoryName(Application.dataPath);
            string file = Path.Combine(project, folder + "/elf_points.json");
            if (!File.Exists(file)) return result;
            string json = File.ReadAllText(file);
            Regex block = new Regex("\"([A-Za-z0-9_]+)\"\\s*:\\s*\\{([^{}]*)\\}");
            Regex hx = new Regex("\"carry_hand_x\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            Regex hy = new Regex("\"carry_hand_from_bottom\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            foreach (Match b in block.Matches(json))
            {
                Match mx = hx.Match(b.Groups[2].Value), my = hy.Match(b.Groups[2].Value);
                if (!mx.Success || !my.Success) continue;
                float x = float.Parse(mx.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                float y = float.Parse(my.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                string key = b.Groups[1].Value.ToLowerInvariant();
                result[key] = new Vector2(x - 64f, y);   // 캔버스 왼쪽 기준 → 가운데 기준
                if (!order.Contains(key)) order.Add(key);
            }
            return result;
        }

        // ───────────── 시험용 그림 만들기 ─────────────

        [MenuItem("바탕화면 마을/시험용 엘프 그림 만들기", false, 41)]
        public static void MakeTestArt()
        {
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), TestFolder);
            Directory.CreateDirectory(full);

            int count = 0;
            count += Anim(full, "idle", 4);
            count += Anim(full, "walk", 6);
            count += Anim(full, "jump", 2);
            count += Anim(full, "fall", 2);
            count += Anim(full, "land", 2);
            count += Anim(full, "work", 4);
            count += Anim(full, "held", 3);
            count += Anim(full, "carry", 6);
            count += Anim(full, "talk", 2);
            count += Anim(full, "push", 4);
            count += Anim(full, "sleep", 4);
            count += Anim(full, "sit", 2);
            count += Anim(full, "megaphone", 4);
            count += Item(full, "note", new Color32(255, 248, 235, 255), 40, 28);
            count += Item(full, "card", new Color32(255, 160, 176, 255), 40, 28);
            count += Item(full, "box", new Color32(200, 80, 63, 255), 44, 40);
            count += Item(full, "book", new Color32(160, 70, 60, 255), 36, 44);
            count += Item(full, "pencil", new Color32(240, 189, 98, 255), 48, 12);
            count += Door(full);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string report = Link(TestFolder);
            EditorUtility.DisplayDialog("바탕화면 마을",
                "시험용 그림 " + count + "장을 " + TestFolder + " 에 만들었어요.\n\n" + report +
                "\n진짜 그림이 Art/Elf 에 들어오면 '엘프 그림 연결하기'를 다시 누르세요. 진짜 그림이 먼저 쓰여요.", "확인");
        }

        // 128×128, 발끝이 아래 가운데. 동작마다 다른 자세 + 왼쪽 위 색 표시 + 오른쪽 아래 프레임 점
        static int Anim(string dir, string anim, int frames)
        {
            for (int f = 0; f < frames; f++)
            {
                Canvas body = new Canvas(128, 128), hat = new Canvas(128, 128), cloth = new Canvas(128, 128);
                int bob = (anim == "walk" || anim == "carry" || anim == "work") ? (f % 2) * 3 : (anim == "idle" || anim == "talk" ? (f / 2 % 2) * 2 : 0);
                int down = anim == "sit" ? 16 : anim == "land" ? 6 : anim == "sleep" ? 4 : 0;
                int y0 = bob - down;
                Color32 skin = new Color32(255, 214, 170, 255), dark = new Color32(60, 45, 40, 255), boot = new Color32(90, 60, 45, 255);

                // 다리·신발
                int step = (anim == "walk" || anim == "carry") ? ((f % 2 == 0) ? 4 : -4) : 0;
                body.Rect(46 + step, 0, 58 + step, 12 + Mathf.Max(0, y0), boot);
                body.Rect(70 - step, 0, 82 - step, 12 + Mathf.Max(0, y0), boot);
                // 옷(흰색 → 코드가 색을 입힘)
                cloth.Rect(42, 10 + y0, 86, 60 + y0, new Color32(240, 240, 240, 255));
                body.Rect(42, 34 + y0, 86, 39 + y0, dark);   // 허리띠
                // 팔
                bool armsUp = anim == "jump" || anim == "fall" || anim == "held";
                if (armsUp) { body.Rect(32, 56 + y0, 40, 80 + y0, skin); body.Rect(88, 56 + y0, 96, 80 + y0, skin); }
                else if (anim == "push") { body.Rect(32, 34 + y0, 40, 54 + y0, skin); body.Rect(86, 44 + y0, 108, 52 + y0, skin); }
                else { body.Rect(32, 30 + y0, 40, 56 + y0, skin); body.Rect(88, 30 + y0, 96, 56 + y0, skin); }
                // 얼굴
                body.Circle(64, 76 + y0, 20, skin);
                if (anim == "sleep") { body.Rect(53, 77 + y0, 61, 79 + y0, dark); body.Rect(67, 77 + y0, 75, 79 + y0, dark); body.Rect(100, 96 + f * 4, 106, 100 + f * 4, new Color32(200, 220, 255, 255)); }
                else { body.Circle(57, 78 + y0, 2, dark); body.Circle(71, 78 + y0, 2, dark); }
                if (anim == "talk" || anim == "megaphone") body.Circle(64, 68 + y0, f % 2 == 0 ? 4 : 2, dark);
                if (anim == "megaphone") body.Rect(86, 70 + y0, 104, 80 + y0, new Color32(170, 170, 185, 255));
                // 모자(흰색 → 코드가 색을 입힘)
                hat.Rect(40, 90 + y0, 88, 97 + y0, new Color32(255, 255, 255, 255));
                hat.Triangle(44, 96 + y0, 84, 96 + y0, 70, 122 + y0, new Color32(235, 235, 235, 255));
                hat.Circle(70, 122 + y0, 5, new Color32(255, 255, 255, 255));
                // 동작 표시(왼쪽 위 색 네모)와 프레임 점(오른쪽 아래)
                body.Rect(2, 110, 16, 124, AnimColor(anim));
                for (int i = 0; i <= f; i++) body.Rect(98 + i * 6, 2, 102 + i * 6, 6, dark);

                string n = (f + 1).ToString("00");
                body.Save(Path.Combine(dir, "elf_" + anim + "_" + n + ".png"));
                hat.Save(Path.Combine(dir, "elf_" + anim + "_" + n + "_hat.png"));
                cloth.Save(Path.Combine(dir, "elf_" + anim + "_" + n + "_cloth.png"));
            }
            return frames * 3;
        }

        static Color32 AnimColor(string anim)
        {
            switch (anim)
            {
                case "idle": return new Color32(120, 200, 120, 255);
                case "walk": return new Color32(90, 160, 230, 255);
                case "work": return new Color32(240, 190, 80, 255);
                case "carry": return new Color32(200, 120, 220, 255);
                case "push": return new Color32(230, 90, 80, 255);
                default: return new Color32(150, 150, 160, 255);
            }
        }

        static int Item(string dir, string kind, Color32 c, int w, int h)
        {
            Canvas cv = new Canvas(48, 48);
            int x0 = (48 - w) / 2, y0 = (48 - h) / 2;
            cv.Rect(x0, y0, x0 + w, y0 + h, c);
            cv.Rect(x0, y0, x0 + w, y0 + 2, new Color32(60, 45, 40, 255));
            cv.Save(Path.Combine(dir, "item_" + kind + ".png"));
            return 1;
        }

        static int Door(string dir)
        {
            Canvas cv = new Canvas(80, 116);
            cv.Rect(4, 0, 76, 112, new Color32(74, 46, 32, 255));
            cv.Rect(10, 0, 70, 106, new Color32(138, 90, 60, 255));
            cv.Rect(24, 70, 56, 92, new Color32(255, 211, 122, 255));
            cv.Circle(60, 46, 4, new Color32(233, 169, 59, 255));
            cv.Save(Path.Combine(dir, "door.png"));
            return 1;
        }

        // 아주 작은 그림판 (y는 아래가 0)
        class Canvas
        {
            readonly int w, h;
            readonly Color32[] px;
            public Canvas(int width, int height) { w = width; h = height; px = new Color32[w * h]; }

            public void Rect(int x0, int y0, int x1, int y1, Color32 c)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++) px[y * w + x] = c;
            }

            public void Circle(int cx, int cy, int r, Color32 c)
            {
                for (int y = cy - r; y <= cy + r; y++)
                    for (int x = cx - r; x <= cx + r; x++)
                        if (x >= 0 && y >= 0 && x < w && y < h && (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) px[y * w + x] = c;
            }

            public void Triangle(int ax, int ay, int bx, int by, int cx, int cy, Color32 c)
            {
                int minY = Mathf.Max(0, Mathf.Min(ay, Mathf.Min(by, cy))), maxY = Mathf.Min(h - 1, Mathf.Max(ay, Mathf.Max(by, cy)));
                int minX = Mathf.Max(0, Mathf.Min(ax, Mathf.Min(bx, cx))), maxX = Mathf.Min(w - 1, Mathf.Max(ax, Mathf.Max(bx, cx)));
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        float d1 = (x - bx) * (ay - by) - (ax - bx) * (y - by);
                        float d2 = (x - cx) * (by - cy) - (bx - cx) * (y - cy);
                        float d3 = (x - ax) * (cy - ay) - (cx - ax) * (y - ay);
                        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                        if (!(neg && pos)) px[y * w + x] = c;
                    }
            }

            public void Save(string path)
            {
                Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.SetPixels32(px);
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
        }
    }
}
