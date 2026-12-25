using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 谜题内容烘焙：数据资产、材质、Prefab、独立试玩场景。
    ///
    /// 只写自己拥有的目录（Assets/MVD/Art/Props/Puzzles、Assets/MVD/Resources/Puzzles、
    /// Assets/MVD/Scenes/Examples/PuzzleGallery.unity），不清空任何公共根、不跑全镇生成器、不改正式地图。
    /// 可重复执行：同名资产就地更新，Prefab 与场景整份重写（这两个目录只有本脚本产出）。
    /// </summary>
    public static class PuzzleContentBake
    {
        const string ArtDir = "Assets/MVD/Art/Props/Puzzles/";
        const string MatDir = ArtDir + "Materials/";
        const string DataDir = "Assets/MVD/Resources/Puzzles/";
        const string SceneDir = "Assets/MVD/Scenes/Examples/";
        public const string ScenePath = SceneDir + "PuzzleGallery.unity";
        const string ChurchKeyBoxModelPath = "Assets/Art/Props/ChurchKit/ChurchKeyBox.fbx";
        const string AnthonyBoxModelPath = "Assets/Art/Props/AnthonyResidence/MechanicalBlockBox/MechanicalBlockBox_Lift.fbx";
        const string ScoreRelative = "SourceAssets/Audio/Scores/sunken-church-bass.score.txt";
        const float Cell = .062f;
        const float ModelCell = .052f;
        // 机械积木盒的 FBX 把托盘摆在升起状态（.1757）；盒体顶面 .071，托盘落回盒口是 .074。
        const float ModelLiftRest = .074f;

        sealed class Mats
        {
            public Material Wood, WoodDark, Brass, Stone, StoneDark, Seal, Paper;
            public Material Target, TargetMatched;
        }

        [MenuItem("Tools/Group 9/Assets/Build Puzzle Content")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolders();
            var mats = CreateMaterials();
            var data = CreateDataAssets();
            var block = CreateBlockPrefab(mats);
            var boxAnthony = BuildBoxPrefab("Box_Anthony", data.Anthony, mats, block);
            var boxChurch = BuildBoxPrefab("Box_ChurchKey", data.Church, mats, block);
            var pillar = CreatePillarPrefab(mats);
            var document = CreateDocumentPrefab(mats);
            BuildScene(mats, data, boxAnthony, boxChurch, pillar, document);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PuzzleContentBake] DONE 数据 12 份 · Prefab 4 份 · 场景 " + ScenePath);
        }

        /// <summary>只重写数据资产（题面、读物、曲谱），不动 Prefab 与样板场景。</summary>
        [MenuItem("Tools/Group 9/Assets/Build Puzzle Data")]
        public static void RunData()
        {
            EnsureFolders();
            CreateDataAssets();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Group 9/Assets/Rebuild Church Keybox")]
        public static void RebuildChurchKeyBox()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var data = AssetDatabase.LoadAssetAtPath<BoxProjectionData>(DataDir + "Box_ChurchKey.asset");
            var block = AssetDatabase.LoadAssetAtPath<GameObject>(ArtDir + "PuzzleBlock.prefab");
            if (data == null) throw new FileNotFoundException("缺少 Box_ChurchKey.asset，先运行 Build Puzzle Data。");
            if (block == null) throw new FileNotFoundException("缺少 PuzzleBlock.prefab，先运行 Build Puzzle Content。");
            ConfigureChurchBox(data);
            var mats = LoadBoxModelMaterials();
            BuildBoxPrefab("Box_ChurchKey", data, mats, block);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PuzzleContentBake] DONE 教堂钥匙盒 Prefab");
        }

        /// <summary>只重写安东尼的题面数据和机械积木盒 Prefab，不动教堂盒与样板场景。</summary>
        [MenuItem("Tools/Group 9/Assets/Rebuild Anthony Box")]
        public static void RebuildAnthonyBox()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var data = AssetDatabase.LoadAssetAtPath<BoxProjectionData>(DataDir + "Box_Anthony.asset");
            var block = AssetDatabase.LoadAssetAtPath<GameObject>(ArtDir + "PuzzleBlock.prefab");
            if (data == null) throw new FileNotFoundException("缺少 Box_Anthony.asset，先运行 Build Puzzle Data。");
            if (block == null) throw new FileNotFoundException("缺少 PuzzleBlock.prefab，先运行 Build Puzzle Content。");
            ConfigureAnthony(data);
            EditorUtility.SetDirty(data);
            BuildBoxPrefab("Box_Anthony", data, LoadBoxModelMaterials(), block);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PuzzleContentBake] DONE 安东尼机械积木盒 Prefab");
        }

        // ———— 目录与资产 ————

        static void EnsureFolders()
        {
            Create("Assets/MVD/Art", "Props");
            Create("Assets/MVD/Art/Props", "Puzzles");
            Create(ArtDir.TrimEnd('/'), "Materials");
            Create("Assets/MVD", "Resources");
            Create("Assets/MVD/Resources", "Puzzles");
            Create("Assets/MVD/Scenes", "Examples");
        }

        static void Create(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
        }

        static Material Mat(string name, string hex, float smoothness, float metallic = 0f, bool unlit = false,
            float emission = 0f)
        {
            string path = MatDir + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            if (!ColorUtility.TryParseHtmlString(hex, out var color)) throw new ArgumentException(hex);
            material.color = color;
            if (!unlit)
            {
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
            }
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mats CreateMaterials() => new Mats
        {
            Wood = Mat("PuzzleOak", "#7C5B3B", .34f),
            WoodDark = Mat("PuzzleWalnut", "#4B3625", .30f),
            Brass = Mat("PuzzleBrass", "#9D7D4F", .55f, .85f),
            Stone = Mat("PuzzleStone", "#8B8779", .26f),
            StoneDark = Mat("PuzzleStoneDark", "#5D5A51", .24f),
            Seal = Mat("PuzzleSeal", "#2E312E", .32f, emission: .35f),
            Paper = Mat("PuzzlePaper", "#CEC3AE", .12f),
            Target = Mat("PuzzleTargetAmber", "#C08A3E", 0f, unlit: true),
            TargetMatched = Mat("PuzzleTargetJade", "#7FA28C", 0f, unlit: true),
        };

        sealed class Data
        {
            public BoxProjectionData Anthony, Church;
            public Sudoku4x4Data Sudoku;
            public KnowledgeLockData Knowledge;
            public PillarSequenceData Pillars;
            public ItemDocumentData Bible, PhoneBook, Diary, Newspaper, Toolbox, Key;
            public PianoScoreData Score;
        }

        static Data CreateDataAssets()
        {
            var data = new Data
            {
                Anthony = Asset<BoxProjectionData>(DataDir + "Box_Anthony.asset"),
                Church = Asset<BoxProjectionData>(DataDir + "Box_ChurchKey.asset"),
                Sudoku = Asset<Sudoku4x4Data>(DataDir + "Sudoku_Newspaper.asset"),
                Knowledge = Asset<KnowledgeLockData>(DataDir + "KnowledgeLock_Job.asset"),
                Pillars = Asset<PillarSequenceData>(DataDir + "Pillar_Church.asset"),
                Bible = Asset<ItemDocumentData>(DataDir + "Doc_Bible.asset"),
                PhoneBook = Asset<ItemDocumentData>(DataDir + "Doc_PhoneBook.asset"),
                Diary = Asset<ItemDocumentData>(DataDir + "Doc_Diary.asset"),
                Newspaper = Asset<ItemDocumentData>(DataDir + "Doc_Newspaper.asset"),
                Toolbox = Asset<ItemDocumentData>(DataDir + "Doc_Toolbox.asset"),
                Key = Asset<ItemDocumentData>(DataDir + "Doc_Key.asset"),
            };

            ConfigureAnthony(data.Anthony);
            Commit(data.Anthony);

            ConfigureChurchBox(data.Church);

            var sudoku = data.Sudoku;
            sudoku.PuzzleId = "sudoku.tavern";
            sudoku.Label = "读报纸上的数独";
            sudoku.Headline = "镇报 · 中缝";
            sudoku.Title = "四格数独";
            sudoku.Note = "每一行、每一列、每个方框里，1 到 4 各出现一次。印出来的数字不能改。";
            sudoku.Given = new[] { 1, 0, 3, 0, 0, 3, 0, 2, 0, 0, 4, 0, 0, 4, 0, 0 };
            sudoku.Solution = new[] { 1, 2, 3, 4, 4, 3, 1, 2, 2, 1, 4, 3, 3, 4, 2, 1 };
            sudoku.RewardId = "";
            Commit(sudoku);

            var knowledge = data.Knowledge;
            knowledge.PuzzleId = "lock.job";
            knowledge.Label = "读石座上的问题";
            // 题面与答案按策划 α0.1 §7.9 原文；三个选项是圣经人物，读不读那本册子都能凭知识直接答对。
            knowledge.Headline = "石座上的问题";
            knowledge.Question = "我曾拥有一切，一日之间却失去所有。\n三位友人曾试图解释我的苦难，\n但无人能够解答我的疑问。\n于是我转头求助神明，\n神在旋风中问我：\n我立于大地根基之时，你在何处？\n\n这个人是谁？";
            knowledge.Options = new[] { "约伯", "摩西", "约拿" };
            knowledge.Correct = 0;
            knowledge.WrongFeedback = "石座没有回应。再想想那三位友人，和那阵风。";
            knowledge.RightFeedback = "石座里传来一声轻响。";
            knowledge.RewardId = "";
            Commit(knowledge);

            var pillars = data.Pillars;
            pillars.PuzzleId = "pillar.church";
            pillars.Label = "推动石柱";
            pillars.Title = "石柱";
            pillars.Answer = new[] { "II", "IV", "I", "III" };
            pillars.KeepCorrectPrefix = false;
            pillars.WrongFeedback = "石柱被什么推了回来。顺序不对。";
            pillars.SolvedFeedback = "四根石柱落定，内室的机括响了一声。";
            pillars.RewardId = "";
            Commit(pillars);

            // 读物正文按策划 α0.1 的道具表与 §7.3/§7.5/§7.9 写；细节措辞是初稿，定稿前以文案为准。
            Document(data.Bible, "doc.bible", "圣经人物", "伊万赠予", "金匙酒馆", ItemCategory.Bible, "翻开圣经人物小册子",
                new[]
                {
                    "摩西\n\n在米甸的旷野牧羊。耶和华从荆棘的火焰中差遣他，他领着以色列人出埃及、过红海，在西奈山领受律法。",
                    "约伯\n\n乌斯地的人，完全正直，敬畏神，远离恶事。他一日之间失去牛羊、仆婢和儿女，身长毒疮。三位朋友来安慰他，各自解释他的苦难，却没人能解答他的疑问。耶和华从旋风中回答他：「我立大地根基的时候，你在哪里呢？」",
                    // 正式三选一只有摩西 / 约伯 / 亚伯拉罕三页；约拿只在历史知识锁里出现过，不再进入正式题册。
                    "亚伯拉罕\n\n后来被称为信心之父。神试验他，叫他带着独子以撒上摩利亚山，献为燔祭。他筑好坛、捆了儿子、举起刀，天使在最后一刻拦住他，说：「现在我知道你是敬畏神的了。」",
                });
            Document(data.PhoneBook, "doc.phonebook", "电话簿", "维修师工位", "住所", ItemCategory.PhoneBook, "翻电话簿",
                new[]
                {
                    "镇中心的号码被圈了两次：\n\n白羊　天蝎　天秤　水瓶",
                    "其余各栏的字迹都很淡了。教堂那一栏是空白的。",
                });
            Document(data.Diary, "doc.diary", "安东尼的日记", "积木盒暗格", "安东尼住宅", ItemCategory.Diary, "读日记",
                DiaryPages());
            data.Diary.PageClueIds = DiaryPageClues();
            Document(data.Newspaper, "doc.newspaper", "镇报（副本）", "伊万给的", "金匙酒馆", ItemCategory.Newspaper, "读报纸",
                new[]
                {
                    "镇议会通过议案：自下月起，各厂工时延长一个钟点。\n\n「钟走它的，我们走我们的。」一位业主说。",
                    "中缝：益智谜题一局。\n\n报馆附言：先填完，再看答案。",
                });
            ConfigureToolbox(data.Toolbox);
            Document(data.Key, "doc.key", "黄铜钥匙", "教堂钥匙盒", "教堂", ItemCategory.Key, "查看钥匙",
                new[] { "黄铜钥匙。柄上刻着一圈衔尾蛇，和内室木门上的一样。" });

            data.Score = CreateScore();
            return data;
        }

        /// <summary>
        /// 安东尼的机械积木盒是 3×3 格，题面照 MechanicalBlockBox_Lift.fbx。
        /// 开局就是模型里四块示例积木的摆位（Block_01/02 在 (i=1,j=1) 摞两块，Block_03 在 (1,3)，Block_04 在 (3,2)）；
        /// 目标是盒身四面刻纹的轮廓：正、背面是下三上一（居中），两侧是下三上一（靠 Blender +Y）。
        /// 两个方向的轮廓要求双层积木移到 (i=2,j=3)，另一摞从 (i=1,j=3) 移到 (i=1,j=1)。
        /// FBX 的 Cell_i_j 换到本地格是 x = 3 − i、z = 3 − j。
        /// </summary>
        static void ConfigureAnthony(BoxProjectionData anthony)
        {
            anthony.PuzzleId = "box.anthony";
            anthony.Label = "安东尼的积木盒";
            anthony.Size = new Vector3Int(3, 3, 3);
            anthony.Initial = Cells(3, new[] { 0, 0, 1, 1, 0, 0, 0, 0, 2 });
            anthony.Target = Cells(3, new[] { 0, 2, 0, 1, 0, 0, 0, 0, 1 });
            anthony.TargetVisibleFromStart = true;
            anthony.RewardId = "";   // 盒里是日记：由装配层在解开时让日记出现，不发没有策划依据的钥匙
            anthony.HiddenHint = "盒身四面刻着轮廓。";
            anthony.RevealedHint = "三面轮廓对上了，盒底的暗格弹开，里面是一本日记。";
        }

        [MenuItem("Tools/Group 9/住宅/更新维修工具箱资料")]
        public static void RefreshToolboxDocument()
        {
            var toolbox = AssetDatabase.LoadAssetAtPath<ItemDocumentData>(DataDir + "Doc_Toolbox.asset");
            if (!toolbox) throw new FileNotFoundException("缺少现有工具箱资料。");
            ConfigureToolbox(toolbox);
            AssetDatabase.SaveAssetIfDirty(toolbox);
            Debug.Log("[Residence] 工具箱资料已更新");
        }

        static void ConfigureToolbox(ItemDocumentData toolbox)
        {
            const string path="Assets/MVD/Resources/UI/Figma/Read/ExchangeLibraEtching.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer.textureType!=TextureImporterType.Sprite || importer.spriteImportMode!=SpriteImportMode.Single)
            {
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            var impression = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!impression) throw new InvalidOperationException("缺少工具箱刻痕拓印");
            toolbox.PageImages = new[] { impression };
            Document(toolbox, "doc.toolbox", "维修工具箱", "维修师工位", "住所", ItemCategory.Toolbox, "查看工具箱",
                new[] { "一只便携维修箱，收着检修用的扳手和螺丝刀。" });
        }

        internal static string[] DiaryPages() => new[]
        {
            "今天又没去上学，在广场看了一下午的钟。\n\n一个戴尖兜帽的人绕着巨钟走，走了整整两圈。没有一个人抬头看他。明天得跟谁说一说。",
            "教堂圣坛后面那个木盒，我偷偷玩过一次。从正面开始，每次往右转一面，我就把看到的样子画下来。",
        };

        /// <summary>线索只在第二页（盒样图）首次展示时登记，下标与 Pages 对齐。</summary>
        internal static string[] DiaryPageClues() => new[] { "", "clue.box_projection" };

        static void Document(ItemDocumentData asset, string id, string title, string source, string place,
            ItemCategory category, string label, string[] pages, string[] clues = null)
        {
            asset.Id = id;
            asset.Title = title;
            asset.Source = source;
            asset.Place = place;
            asset.Category = category;
            asset.Label = label;
            asset.Pages = pages;
            asset.RevealClueIds = clues ?? Array.Empty<string>();
            Commit(asset);
        }

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        static void ConfigureChurchBox(BoxProjectionData church)
        {
            church.PuzzleId = "box.church_key";
            church.Label = "教堂钥匙盒";
            church.Size = new Vector3Int(4, 2, 4);
            church.Initial = Cells(4, new[] { 1,1,0,1, 0,0,0,0, 0,0,2,0, 0,0,0,0 });
            church.Target = Cells(4, new[] { 0,0,0,1, 0,1,0,0, 0,0,2,0, 0,0,1,0 });
            church.TargetVisibleFromStart = false;
            church.RewardId = "item.church_key";
            church.HiddenHint = "";
            church.RevealedHint = "盒底的暗格弹开，里面是一把黄铜钥匙。";
            Commit(church);
        }

        static void Commit(ScriptableObject asset)
        {
            EditorUtility.SetDirty(asset);
        }

        /// <summary>按行展开的列高表（每行 width 列）转成占用格。</summary>
        static Vector3Int[] Cells(int width, int[] heights)
        {
            var cells = new List<Vector3Int>();
            for (int z = 0; z < heights.Length / width; z++)
            for (int x = 0; x < width; x++)
            {
                int height = heights[z * width + x];
                for (int y = 0; y < height; y++) cells.Add(new Vector3Int(x, y, z));
            }
            return cells.ToArray();
        }

        static PianoScoreData CreateScore()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ScoreRelative));
            if (!File.Exists(path)) throw new FileNotFoundException("曲谱源文件缺失：" + path);
            var parsed = PianoScoreData.Parse(File.ReadAllText(path));
            if (!parsed.Validate(out string error)) throw new InvalidOperationException("曲谱数据无效：" + error);
            var asset = Asset<PianoScoreData>(DataDir + "Score_SunkenChurchBass.asset");
            asset.Title = parsed.Title;
            asset.Composer = parsed.Composer;
            asset.Edition = parsed.Edition;
            asset.License = parsed.License;
            asset.Tempo = parsed.Tempo;
            asset.BeatsPerBar = parsed.BeatsPerBar;
            asset.Notes = parsed.Notes;
            Commit(asset);
            UnityEngine.Object.DestroyImmediate(parsed);
            return asset;
        }

        // ———— Prefab ————

        static GameObject CreateBlockPrefab(Mats mats)
        {
            var root = new GameObject("PuzzleBlock");
            BVBuilder.Box("Block body", Vector3.one * (Cell * .96f), Vector3.zero, mats.Wood, root.transform);
            BVBuilder.Box("Block top", new Vector3(Cell * .78f, .0022f, Cell * .78f),
                new Vector3(0f, Cell * .48f, 0f), mats.WoodDark, root.transform, 0f, false);
            var pin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pin.name = "Brass pin";
            pin.transform.SetParent(root.transform, false);
            pin.transform.localPosition = new Vector3(0f, Cell * .5f, 0f);
            pin.transform.localScale = new Vector3(Cell * .10f, .0012f, Cell * .10f);
            pin.GetComponent<Renderer>().sharedMaterial = mats.Brass;
            UnityEngine.Object.DestroyImmediate(pin.GetComponent<Collider>());
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ArtDir + "PuzzleBlock.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildBoxPrefab(string file, BoxProjectionData data, Mats mats, GameObject block)
        {
            if (!data.Validate(out string error)) throw new InvalidOperationException($"{file} 题面无效：{error}");
            if (file == "Box_ChurchKey") return BuildChurchKeyBoxPrefab(data, mats, block);
            if (file == "Box_Anthony") return BuildAnthonyBoxPrefab(data, mats, block);
            float width = data.Size.x * Cell, height = data.Size.y * Cell, depth = data.Size.z * Cell;

            var root = new GameObject(file);
            var box = new GameObject("Box").transform;
            box.SetParent(root.transform, false);
            var t = box;

            BVBuilder.Box("Tray floor", new Vector3(width + .026f, .012f, depth + .026f),
                t.TransformPoint(new Vector3(width * .5f, -.006f, depth * .5f)), mats.WoodDark, t);
            // 高墙：背面与左侧，用来承载正/侧视的目标轮廓。
            BVBuilder.Box("Back wall", new Vector3(width + .026f, height + .014f, .013f),
                t.TransformPoint(new Vector3(width * .5f, (height + .014f) * .5f, depth + .0065f)), mats.Wood, t);
            BVBuilder.Box("Left wall", new Vector3(.013f, height + .014f, depth),
                t.TransformPoint(new Vector3(-.0065f, (height + .014f) * .5f, depth * .5f)), mats.Wood, t);
            // 矮唇：正面与右侧，视线能越过，手也放得进去。
            BVBuilder.Box("Front lip", new Vector3(width + .026f, .034f, .013f),
                t.TransformPoint(new Vector3(width * .5f, .017f, -.0065f)), mats.Wood, t);
            BVBuilder.Box("Right lip", new Vector3(.013f, .034f, depth),
                t.TransformPoint(new Vector3(width + .0065f, .017f, depth * .5f)), mats.Wood, t);

            foreach (var corner in new[]
                     {
                         new Vector3(0f, 0f, depth), new Vector3(width, 0f, depth),
                     })
                BVBuilder.Box("Brass corner", new Vector3(.018f, .018f, .018f),
                    t.TransformPoint(corner + new Vector3(0f, height + .004f, 0f)), mats.Brass, t, 0f, false);

            var plaque = BVBuilder.Box("Plaque", new Vector3(.088f, .016f, .003f),
                t.TransformPoint(new Vector3(width * .5f, .017f, -.0145f)), mats.Brass, t, 0f, false);
            var label = new GameObject("Plaque text").AddComponent<TextMesh>();
            // 文字不能挂在被非等比缩放的立方体下面，否则会被压扁。
            label.transform.SetParent(t, false);
            label.transform.localPosition = new Vector3(width * .5f, .017f, -.0168f);
            label.transform.localRotation = Quaternion.identity;
            label.text = data.Label;
            label.font = BVUi.Font();
            label.fontSize = 64;
            label.characterSize = .0032f;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = new Color(.13f, .12f, .10f);
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;

            // 盒盖：铰链在背板上沿，本地旋转 0 就是关闭状态；LidOpenEuler 向后翻开。
            // 面板打开时必须掀盖，否则顶视目标和积木全被盖住。
            var hinge = new GameObject("Lid").transform;
            hinge.SetParent(t, false);
            hinge.localPosition = new Vector3(width * .5f, height + .014f, depth + .013f);
            BVBuilder.Box("Lid panel", new Vector3(width + .026f, .012f, depth + .026f),
                hinge.TransformPoint(new Vector3(0f, .006f, -(depth + .026f) * .5f)), mats.Wood, hinge, 0f, false);
            // 铜条放在开口一侧当盖沿：铰链那一侧会被自身挡住，看不见。
            BVBuilder.Box("Lid band", new Vector3(width + .030f, .014f, .016f),
                hinge.TransformPoint(new Vector3(0f, .006f, -(depth + .016f))), mats.Brass, hinge, 0f, false);
            BVBuilder.Box("Lid knob", new Vector3(.030f, .011f, .030f),
                hinge.TransformPoint(new Vector3(0f, .014f, -(depth + .026f) * .5f)), mats.Brass, hinge, 0f, false);

            var reward = new GameObject("Reward key");
            reward.transform.SetParent(t, false);
            BuildKey(reward.transform, mats, new Vector3(width * .5f, .01f, -.055f));
            reward.SetActive(false);

            var puzzle = root.AddComponent<BoxProjectionPuzzle>();
            puzzle.Data = data;
            puzzle.Label = data.Label;
            puzzle.PuzzleId = data.PuzzleId;
            puzzle.RewardId = data.RewardId;
            puzzle.BoxRoot = box;
            puzzle.Lid = hinge;
            puzzle.CellSize = Cell;
            puzzle.BlockPrefab = block;
            puzzle.BlockMaterial = mats.Wood;
            puzzle.TargetMaterial = mats.Target;
            puzzle.TargetMatchedMaterial = mats.TargetMatched;
            puzzle.RewardVisual = reward;
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .6f;
            puzzle.Speaker = speaker;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ArtDir + file + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static Mats LoadBoxModelMaterials()
        {
            var mats = new Mats
            {
                Wood = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "PuzzleOak.mat"),
                WoodDark = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "PuzzleWalnut.mat"),
                Brass = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "PuzzleBrass.mat"),
                Target = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "PuzzleTargetAmber.mat"),
                TargetMatched = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "PuzzleTargetJade.mat"),
            };
            if (mats.Wood == null || mats.WoodDark == null || mats.Brass == null ||
                mats.Target == null || mats.TargetMatched == null)
                throw new FileNotFoundException("建模积木盒所需谜题材质缺失，先运行 Build Puzzle Content。");
            return mats;
        }

        /// <summary>
        /// 安东尼的机械积木盒：盒体、格盘和四面刻纹都来自用户提供的 FBX，这里只接线。
        /// 格原点按世界坐标摆放：FBX 根节点带着 Z-up → Y-up 的轴转换旋转，直接继承 GridBase 的朝向会让积木横着摞。
        /// </summary>
        static GameObject BuildAnthonyBoxPrefab(BoxProjectionData data, Mats mats, GameObject block)
        {
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnthonyBoxModelPath);
            if (modelPrefab == null) throw new FileNotFoundException("缺少机械积木盒 FBX：" + AnthonyBoxModelPath);

            var root = new GameObject("Box_Anthony");
            var model = PrefabUtility.InstantiatePrefab(modelPrefab) as GameObject;
            if (model == null)
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw new InvalidOperationException("无法实例化机械积木盒 FBX。");
            }
            model.name = "MechanicalBlockBox";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            // 旋转不动：根节点带着 FBX 的 Z-up → Y-up 轴转换，清成 identity 会让整盒躺倒。
            model.transform.localScale = Vector3.one;

            var grid = FindChildRecursive(model.transform, "GridBase");
            var lift = FindChildRecursive(model.transform, "LiftAssembly");
            var first = grid != null ? FindChildRecursive(grid, "Cell_1_1") : null;
            var second = grid != null ? FindChildRecursive(grid, "Cell_1_2") : null;
            if (grid == null || lift == null || first == null || second == null)
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw new InvalidOperationException("机械积木盒 FBX 缺少 GridBase、Cell_1_1、Cell_1_2 或 LiftAssembly。");
            }
            float pitch = Vector3.Distance(first.position, second.position);
            if (Mathf.Abs(pitch - ModelCell) > .002f || data.Size.x != 3 || data.Size.z != 3)
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw new InvalidOperationException($"机械积木盒的格盘与题面对不上：格距 {pitch:F4}，题面 {data.Size.x}×{data.Size.z}。");
            }
            ApplyBlockBoxMaterials(model, mats);
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                if (child.name.StartsWith("Block_", StringComparison.Ordinal)) child.gameObject.SetActive(false);

            // 格原点在格盘中心朝 −X/−Z 各一格半处、格片顶面上。高度取自模型，不写死。
            // 格片顶面取世界包围盒的上沿。网格局部包围盒的 y 是格片的水平半径而不是厚度，拿它当半厚会让格原点高出托盘 2.4 cm。
            float top = first.GetComponent<Renderer>().bounds.max.y - grid.position.y;
            var gridOrigin = new GameObject("PuzzleGridOrigin").transform;
            gridOrigin.SetParent(grid, true);
            gridOrigin.SetPositionAndRotation(
                grid.position - Vector3.right * (pitch * 1.5f) - Vector3.forward * (pitch * 1.5f) + Vector3.up * top,
                Quaternion.identity);

            // FBX 里托盘是升起的；存盘时落到盒口，开谜题时再抬起。两个位置都记成 Lift 父节点下的本地坐标。
            var raised = lift.localPosition;
            float travel = lift.position.y - ModelLiftRest;
            if (travel <= 0f)
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw new InvalidOperationException("机械积木盒托盘的升起高度异常：" + travel);
            }
            var rest = raised + Quaternion.Inverse(lift.parent.rotation) * Vector3.down * travel;
            lift.localPosition = rest;

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .055f, 0f);
            collider.size = new Vector3(.31f, .11f, .31f);

            var puzzle = root.AddComponent<BoxProjectionPuzzle>();
            puzzle.Data = data;
            puzzle.Label = data.Label;
            puzzle.PuzzleId = data.PuzzleId;
            puzzle.RewardId = data.RewardId;
            puzzle.BoxRoot = gridOrigin;
            puzzle.CellSize = ModelCell;
            puzzle.BlockPrefab = block;
            puzzle.BlockCellSize = Cell;
            puzzle.Lift = lift;
            puzzle.LiftRestPosition = rest;
            puzzle.LiftRaisedPosition = raised;
            BuildLiftSupports(puzzle, mats);
            puzzle.BlockMaterial = mats.Wood;
            puzzle.TargetMaterial = mats.Target;
            puzzle.TargetMatchedMaterial = mats.TargetMatched;
            // 盒身自带四面刻纹，题面直接看盒子：不画盒口的目标线框。
            puzzle.FrontEngravings = Engravings(model, "Target_A_Inlay", "Target_C_Inlay");
            puzzle.SideEngravings = Engravings(model, "Target_B_Inlay", "Target_D_Inlay");
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .6f;
            puzzle.Speaker = speaker;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ArtDir + "Box_Anthony.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null) throw new InvalidOperationException("保存安东尼积木盒 Prefab 失败。");
            return prefab;
        }

        /// <summary>取刻纹的铜丝轮廓。FBX 里 Target_A、Target_C 在前后两面，Target_B、Target_D 在左右两面。</summary>
        static Renderer[] Engravings(GameObject model, params string[] names)
        {
            var found = new List<Renderer>(names.Length);
            foreach (string name in names)
            {
                var child = FindChildRecursive(model.transform, name);
                if (child != null && child.TryGetComponent(out Renderer renderer)) found.Add(renderer);
            }
            return found.ToArray();
        }

        /// <summary>机械积木盒按节点名指定材质，对应关系取自 FBX 里的材质分配。</summary>
        static void ApplyBlockBoxMaterials(GameObject model, Mats mats)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                string name = renderer.transform.name;
                Material material = mats.WoodDark;
                if (name.StartsWith("CornerCap", StringComparison.Ordinal) || name.EndsWith("Inlay", StringComparison.Ordinal))
                    material = mats.Brass;
                else if (name.StartsWith("BasePlinth", StringComparison.Ordinal) || name.StartsWith("Target_", StringComparison.Ordinal)
                         || name.StartsWith("Block_", StringComparison.Ordinal))
                    material = mats.Wood;
                var materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
            }
        }

        static GameObject BuildChurchKeyBoxPrefab(BoxProjectionData data, Mats mats, GameObject block)
        {
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChurchKeyBoxModelPath);
            if (modelPrefab == null) throw new FileNotFoundException("缺少教堂钥匙盒 FBX：" + ChurchKeyBoxModelPath);

            var root = new GameObject("Box_ChurchKey");
            var model = PrefabUtility.InstantiatePrefab(modelPrefab) as GameObject;
            if (model == null)
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw new InvalidOperationException("无法实例化教堂钥匙盒 FBX。");
            }
            model.name = "ChurchKeyBoxModel";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localScale = Vector3.one;

            var grid = FindChildRecursive(model.transform, "GridBase");
            var lid = FindChildRecursive(model.transform, "LidAssembly");
            var lift = FindChildRecursive(model.transform, "LiftAssembly");
            var reward = FindChildRecursive(model.transform, "RewardItem");
            if (!grid || !lid || !reward || !lift || !grid.IsChildOf(lift))
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw new InvalidOperationException("教堂钥匙盒 FBX 缺少 GridBase、LidAssembly 或 RewardItem。");
            }

            lid.gameObject.SetActive(false);
            ApplyBlockBoxMaterials(model, mats);
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                if (child.name.StartsWith("Block_", StringComparison.Ordinal) ||
                    child.name.StartsWith("FixedHinge", StringComparison.Ordinal) ||
                    child.name.StartsWith("HingePin", StringComparison.Ordinal)) child.gameObject.SetActive(false);

            if (data.Size != new Vector3Int(4, 2, 4) || Mathf.Abs(grid.position.y - ModelLiftRest) > .002f)
                throw new InvalidOperationException($"教堂托盘坐标或题面异常 {grid.position} {data.Size}");
            var rest = lift.localPosition;
            var raised = lift.parent.InverseTransformPoint(lift.position + Vector3.up * (.176f - ModelLiftRest));
            var plate = FindChildRecursive(lift,"BlackCover").GetComponent<Renderer>();
            float surface = plate.bounds.max.y;
            float top = surface;
            for (int x = 1; x <= 4; x++)
            for (int z = 1; z <= 4; z++)
            {
                var tile = FindChildRecursive(grid, $"GridTile_{x}_{z}");
                var b = tile.GetComponent<Renderer>().bounds;
                var centre = new Vector3((x-2.5f)*ModelCell, surface+b.extents.y, (z-2.5f)*ModelCell);
                tile.position += centre - b.center;
                top = Mathf.Max(top, centre.y + b.extents.y);
            }

            var gridOrigin = new GameObject("PuzzleGridOrigin").transform;
            gridOrigin.SetParent(grid, true);
            gridOrigin.SetPositionAndRotation(new Vector3(-ModelCell * 2f, top, -ModelCell * 2f), Quaternion.identity);
            reward.position = new Vector3(0f, .007f, -.185f);
            reward.gameObject.SetActive(false);

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .055f, 0f);
            collider.size = new Vector3(.31f, .11f, .31f);

            var puzzle = root.AddComponent<BoxProjectionPuzzle>();
            puzzle.Data = data;
            puzzle.Label = data.Label;
            puzzle.PuzzleId = data.PuzzleId;
            puzzle.RewardId = data.RewardId;
            puzzle.BoxRoot = gridOrigin;
            puzzle.CellSize = ModelCell;
            puzzle.BlockPrefab = block;
            puzzle.BlockCellSize = Cell;
            puzzle.Lift = lift;
            puzzle.LiftRestPosition = rest;
            puzzle.LiftRaisedPosition = raised;
            BuildLiftSupports(puzzle, mats);
            puzzle.RewardVisual = reward.gameObject;
            puzzle.BlockMaterial = mats.Wood;
            puzzle.TargetMaterial = mats.Target;
            puzzle.TargetMatchedMaterial = mats.TargetMatched;
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .6f;
            puzzle.Speaker = speaker;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ArtDir + "Box_ChurchKey.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null) throw new InvalidOperationException("保存教堂钥匙盒 Prefab 失败。");
            return prefab;
        }

        static void BuildLiftSupports(BoxProjectionPuzzle puzzle, Mats mats)
        {
            puzzle.LiftStages = new Transform[4];
            for (int i = 0; i < puzzle.LiftStages.Length; i++)
            {
                var stage = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stage.name = "Lift sleeve " + i;
                UnityEngine.Object.DestroyImmediate(stage.GetComponent<Collider>());
                stage.transform.SetParent(puzzle.transform, false);
                stage.transform.localPosition = Vector3.up * .046f;
                float diameter = .061f - .009f * i;
                stage.transform.localScale = new Vector3(diameter,.023f,diameter);
                stage.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? mats.WoodDark : mats.Brass;
                puzzle.LiftStages[i] = stage.transform;
            }
        }

        static Transform FindChildRecursive(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindChildRecursive(child, name);
                if (found != null) return found;
            }
            return null;
        }

        static void ApplyChurchKeyBoxMaterials(GameObject model, Mats mats)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null) continue;
                    if (source.name.Contains("BlockBoxWalnut") || source.name.Contains("BlockBoxRecess"))
                        materials[i] = mats.WoodDark;
                    else if (source.name.Contains("BlockBoxBrass"))
                        materials[i] = mats.Brass;
                    else if (source.name.Contains("BlockBoxEdge") || source.name.Contains("BlockBoxBlocks"))
                        materials[i] = mats.Wood;
                }
                renderer.sharedMaterials = materials;
            }
        }

        static void BuildKey(Transform parent, Mats mats, Vector3 at)
        {
            BVBuilder.Box("Key shaft", new Vector3(.0055f, .0035f, .062f), at + new Vector3(0f, .002f, 0f),
                mats.Brass, parent, 0f, false);
            for (int i = 0; i < 3; i++)
            {
                float angle = i * Mathf.PI * 2f / 3f;
                var bar = BVBuilder.Box("Key bow", new Vector3(.004f, .0032f, .020f),
                    at + new Vector3(Mathf.Sin(angle) * .011f, .002f, .034f + Mathf.Cos(angle) * .011f),
                    mats.Brass, parent, 0f, false);
                bar.transform.Rotate(0f, angle * Mathf.Rad2Deg, 0f, Space.World);
            }
            BVBuilder.Box("Key bit", new Vector3(.014f, .0032f, .006f), at + new Vector3(.009f, .002f, -.026f),
                mats.Brass, parent, 0f, false);
        }

        static GameObject CreatePillarPrefab(Mats mats)
        {
            var root = new GameObject("StonePillar");
            BVBuilder.Box("Base", new Vector3(.42f, .10f, .42f), new Vector3(0f, .05f, 0f), mats.StoneDark, root.transform);
            var sink = new GameObject("Sink").transform;
            sink.SetParent(root.transform, false);
            sink.localPosition = new Vector3(0f, .10f, 0f);
            BVBuilder.Box("Shaft", new Vector3(.30f, 1.30f, .30f), sink.TransformPoint(new Vector3(0f, .65f, 0f)),
                mats.Stone, sink);
            BVBuilder.Box("Capital", new Vector3(.40f, .10f, .40f), sink.TransformPoint(new Vector3(0f, 1.35f, 0f)),
                mats.StoneDark, sink);
            BVBuilder.Box("Seal", new Vector3(.11f, .22f, .010f), sink.TransformPoint(new Vector3(0f, .72f, -.152f)),
                mats.Seal, sink, 0f, false);
            var band = BVBuilder.Box("Seal band", new Vector3(.16f, .012f, .014f),
                sink.TransformPoint(new Vector3(0f, .60f, -.151f)), mats.Brass, sink, 0f, false);
            band.transform.Rotate(0f, 0f, 0f);

            var inscription = new GameObject("Inscription").AddComponent<TextMesh>();
            inscription.transform.SetParent(sink, false);
            inscription.transform.localPosition = new Vector3(0f, 1.04f, -.156f);
            inscription.text = "I";
            inscription.font = BVUi.Font();
            inscription.fontSize = 90;
            inscription.characterSize = .011f;
            inscription.anchor = TextAnchor.MiddleCenter;
            // 浅灰刻字压在石灰岩上几乎看不见；改成嵌铜，远处也能分辨 I–IV。
            inscription.color = new Color(.86f, .71f, .37f);
            inscription.GetComponent<MeshRenderer>().sharedMaterial = inscription.font.material;

            var pillar = root.AddComponent<SequencedPillar>();
            pillar.Sink = sink;
            pillar.Seal = sink.Find("Seal").GetComponent<Renderer>();
            pillar.SinkDepth = .075f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ArtDir + "StonePillar.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject CreateDocumentPrefab(Mats mats)
        {
            var root = new GameObject("DocumentProp");
            BVBuilder.Box("Cover", new Vector3(.19f, .040f, .25f), new Vector3(0f, .020f, 0f), mats.WoodDark, root.transform);
            BVBuilder.Box("Pages", new Vector3(.176f, .028f, .236f), new Vector3(.004f, .040f, 0f), mats.Paper,
                root.transform, 0f, false);
            var plate = BVBuilder.Box("Title plate", new Vector3(.070f, .0016f, .020f),
                new Vector3(0f, .0412f, .088f), mats.Brass, root.transform, 0f, false);
            plate.transform.Rotate(-90f, 0f, 0f);
            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(.21f, .07f, .27f);
            box.center = new Vector3(0f, .035f, 0f);
            var examine = root.AddComponent<ItemExamine>();
            examine.Label = "查看";
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .55f;
            examine.Speaker = speaker;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ArtDir + "DocumentProp.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        // ———— 场景 ————

        static void BuildScene(Mats mats, Data data, GameObject boxAnthony, GameObject boxChurch,
            GameObject pillarPrefab, GameObject documentPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BVBuilder.Box("Floor", new Vector3(5.4f, .12f, 11.5f), new Vector3(0f, -.06f, 5.2f), mats.StoneDark);
            BVBuilder.Box("Back wall", new Vector3(5.4f, 3.2f, .16f), new Vector3(0f, 1.6f, 11.0f), mats.WoodDark);
            BVBuilder.Box("Left wall", new Vector3(.16f, 3.2f, 11.5f), new Vector3(-2.7f, 1.6f, 5.2f), mats.WoodDark);
            BVBuilder.Box("Right wall", new Vector3(.16f, 3.2f, 11.5f), new Vector3(2.7f, 1.6f, 5.2f), mats.WoodDark);
            BVBuilder.Box("Ceiling", new Vector3(5.4f, .12f, 11.5f), new Vector3(0f, 3.26f, 5.2f), mats.WoodDark);

            var keyLight = new GameObject("Key light").AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.intensity = .55f;
            keyLight.color = new Color(.78f, .80f, .86f);
            keyLight.transform.rotation = Quaternion.Euler(48f, -34f, 0f);

            BVBuilder.PointLight("Lamp over boxes", new Vector3(-1.3f, 2.25f, 3.0f), "#F3CF9D", 6.5f, 3.4f, true);
            BVBuilder.PointLight("Lamp over desk", new Vector3(1.3f, 2.25f, 3.0f), "#F0C48C", 6.0f, 3.0f, true);
            BVBuilder.PointLight("Lamp over pillars", new Vector3(0f, 2.6f, 6.3f), "#D9C9A6", 7.5f, 2.6f, true);
            BVBuilder.PointLight("Lamp over documents", new Vector3(0f, 2.2f, 9.3f), "#F3CF9D", 5.5f, 2.4f, true);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.24f, .26f, .30f);
            RenderSettings.ambientEquatorColor = new Color(.16f, .16f, .16f);
            RenderSettings.ambientGroundColor = new Color(.10f, .09f, .08f);

            var cameraObject = new GameObject("Gallery view");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 58f;
            camera.nearClipPlane = .02f;
            camera.farClipPlane = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.03f, .035f, .04f);
            cameraObject.AddComponent<AudioListener>();

            var overview = Anchor("View overview", new Vector3(0f, 1.62f, -.6f), new Vector3(0f, 1.3f, 5.0f));

            // 每件东西下面都有一张桌子（桌面高 0.8025 m = 桌腿 0.78 + 桌板 0.045/2）
            const float Desk = .8025f;
            Table("Table box anthony", new Vector3(-1.3f, 0f, 1.75f), mats);
            Table("Table box church", new Vector3(-1.3f, 0f, 3.85f), mats);
            Table("Table sudoku", new Vector3(1.3f, 0f, 2.05f), mats);
            Table("Table knowledge", new Vector3(1.3f, 0f, 3.85f), mats);

            var boxA = (GameObject)PrefabUtility.InstantiatePrefab(boxAnthony);
            boxA.transform.position = new Vector3(-1.3f, Desk, 1.75f);
            boxA.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            var boxB = (GameObject)PrefabUtility.InstantiatePrefab(boxChurch);
            boxB.transform.position = new Vector3(-1.3f, Desk, 3.85f);
            var churchPuzzle = boxB.GetComponent<BoxProjectionPuzzle>();

            var sudoku = BuildSudokuProp(new Vector3(1.3f, Desk, 2.05f), data.Sudoku, mats);
            var knowledge = BuildKnowledgeProp(new Vector3(1.3f, Desk, 3.85f), data.Knowledge, mats);

            var pillars = BuildPillarGroup(new Vector3(0f, 0f, 6.4f), data.Pillars, pillarPrefab, mats);

            Table("Table documents", new Vector3(0f, 0f, 9.35f), mats, new Vector3(3.2f, .78f, 1.0f));
            var diary = PlaceDocument(documentPrefab, data.Diary, new Vector3(-.95f, Desk, 9.30f), mats, -12f);
            var newspaper = PlaceDocument(documentPrefab, data.Newspaper, new Vector3(0f, Desk, 9.30f), mats, 6f);
            var toolbox = PlaceDocument(documentPrefab, data.Toolbox, new Vector3(.95f, Desk, 9.30f), mats, 15f);

            var anchors = new[]
            {
                Anchor("View box anthony", new Vector3(-1.3f, 1.34f, 1.28f), new Vector3(-1.3f, .86f, 1.80f)),
                Anchor("View box church", new Vector3(-1.3f, 1.34f, 3.38f), new Vector3(-1.3f, .86f, 3.90f)),
                Anchor("View sudoku", new Vector3(1.3f, 1.34f, 1.58f), new Vector3(1.3f, .86f, 2.05f)),
                Anchor("View knowledge", new Vector3(1.3f, 1.40f, 3.38f), new Vector3(1.3f, .95f, 3.85f)),
                Anchor("View pillars", new Vector3(0f, 1.82f, 3.88f), new Vector3(0f, 1.15f, 6.40f)),
                Anchor("View diary", new Vector3(-.95f, 1.42f, 8.66f), new Vector3(-.95f, .82f, 9.30f)),
                Anchor("View newspaper", new Vector3(0f, 1.42f, 8.66f), new Vector3(0f, .82f, 9.30f)),
                Anchor("View toolbox", new Vector3(.95f, 1.42f, 8.66f), new Vector3(.95f, .82f, 9.30f)),
            };

            var docsWide = Anchor("View documents wide", new Vector3(0f, 1.58f, 8.15f),
                new Vector3(0f, .84f, 9.30f));

            var gameRoot = new GameObject("Puzzle gallery");
            var inventory = gameRoot.AddComponent<PuzzleInventory>();
            var bag = gameRoot.AddComponent<PuzzleInventoryPanel>();
            bag.Inventory = inventory;
            bag.View = camera;

            var speaker = gameRoot.AddComponent<AudioSource>();
            speaker.playOnAwake = false;

            var rig = cameraObject.AddComponent<PuzzleGalleryRig>();
            rig.View = camera;
            rig.Overview = overview;
            rig.Stations = new FocusPanel[]
            {
                boxA.GetComponent<BoxProjectionPuzzle>(), churchPuzzle, sudoku, knowledge, pillars, diary, newspaper, toolbox,
            };
            rig.StationViews = anchors;
            rig.StationNames = new[] { "安东尼的积木盒", "教堂钥匙盒", "报纸上的数独", "石座上的问题", "石柱", "日记", "报纸", "工具箱" };
            rig.Inventory = inventory;
            rig.Bag = bag;
            rig.Diary = diary;
            rig.ChurchBox = churchPuzzle;
            rig.Speaker = speaker;

            camera.transform.SetPositionAndRotation(overview.position, overview.rotation);

            // 场景照片：只拍道具摆位与光照（盒盖关闭的静态外观）。
            // 面板内部（积木轮廓、报纸格子、HUD）由 PlayMode 测试在真实帧循环里截图，两边不重复。
            Capture("scene_overview.png", camera, overview);
            Capture("scene_box_anthony.png", camera, anchors[0]);
            Capture("scene_box_church.png", camera, anchors[1]);
            Capture("scene_pillars.png", camera, anchors[4]);
            Capture("scene_documents.png", camera, docsWide);
            Capture("scene_newspaper.png", camera, anchors[6]);

            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("无法保存谜题样板间场景。");
        }

        static void Capture(string file, Camera camera, Transform view)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "PuzzleCapture"));
            Directory.CreateDirectory(dir);
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            camera.transform.SetPositionAndRotation(view.position, view.rotation);
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(dir, file), texture.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(texture);
            camera.transform.SetPositionAndRotation(position, rotation);
        }

        static void Table(string name, Vector3 at, Mats mats, Vector3? size = null)
        {
            var dims = size ?? new Vector3(1.05f, .78f, .95f);
            BVBuilder.Box(name + " top", new Vector3(dims.x, .045f, dims.z), at + new Vector3(0f, dims.y, 0f), mats.Wood);
            foreach (var corner in new[]
                     {
                         new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f),
                         new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f),
                     })
                BVBuilder.Box(name + " leg", new Vector3(.055f, dims.y, .055f),
                    at + new Vector3(corner.x * (dims.x * .5f - .05f), dims.y * .5f,
                        corner.z * (dims.z * .5f - .05f)), mats.WoodDark);
        }

        static Sudoku4x4Puzzle BuildSudokuProp(Vector3 at, Sudoku4x4Data data, Mats mats)
        {
            var root = new GameObject("Newspaper sudoku");
            root.transform.position = at;
            BVBuilder.Box("Newspaper", new Vector3(.34f, .006f, .26f), at + new Vector3(0f, .004f, 0f), mats.Paper,
                root.transform, 12f, false);
            BVBuilder.Box("Masthead", new Vector3(.20f, .002f, .028f), at + new Vector3(0f, .0075f, .09f),
                mats.WoodDark, root.transform, 12f, false);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(.36f, .06f, .28f);
            collider.center = new Vector3(0f, .02f, 0f);
            var puzzle = root.AddComponent<Sudoku4x4Puzzle>();
            puzzle.Data = data;
            puzzle.Label = data.Label;
            puzzle.PuzzleId = data.PuzzleId;
            puzzle.RewardId = data.RewardId;
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .4f;
            puzzle.Speaker = speaker;
            return puzzle;
        }

        static KnowledgeLockPuzzle BuildKnowledgeProp(Vector3 at, KnowledgeLockData data, Mats mats)
        {
            var root = new GameObject("Stone lectern");
            root.transform.position = at;
            var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pedestal.name = "Pedestal";
            pedestal.transform.SetParent(root.transform, false);
            pedestal.transform.localScale = new Vector3(.30f, .40f, .24f);
            pedestal.transform.localPosition = new Vector3(0f, .20f, 0f);
            pedestal.GetComponent<Renderer>().sharedMaterial = mats.Stone;
            var plate = BVBuilder.Box("Question plate", new Vector3(.26f, .18f, .012f),
                at + new Vector3(0f, .40f, -.12f), mats.Brass, root.transform, 0f, false);
            plate.transform.Rotate(-18f, 0f, 0f);
            var text = new GameObject("Plate text").AddComponent<TextMesh>();
            text.transform.SetParent(root.transform, false);
            text.transform.localPosition = new Vector3(0f, .40f, -.132f);
            text.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            text.text = "约伯记";
            text.font = BVUi.Font();
            text.fontSize = 72;
            text.characterSize = .006f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = new Color(.15f, .13f, .11f);
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .5f;
            var puzzle = root.AddComponent<KnowledgeLockPuzzle>();
            puzzle.Data = data;
            puzzle.Label = data.Label;
            puzzle.PuzzleId = data.PuzzleId;
            puzzle.RewardId = data.RewardId;
            puzzle.Speaker = speaker;
            return puzzle;
        }

        static PillarSequencePuzzle BuildPillarGroup(Vector3 at, PillarSequenceData data,
            GameObject prefab, Mats mats)
        {
            var root = new GameObject("Pillar puzzle");
            root.transform.position = at;
            var puzzle = root.AddComponent<PillarSequencePuzzle>();
            puzzle.Data = data;
            puzzle.Label = data.Label;
            puzzle.PuzzleId = data.PuzzleId;
            puzzle.RewardId = data.RewardId;
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .8f;
            puzzle.Speaker = speaker;

            // 一字排开：2×2 阵型正面看后排会被前排完全挡住，玩家读不到后排数字。
            // 全部朝向 0，铭文都面向玩家；旋转过的柱身会让 TextMesh 变成镜像。
            var placements = new[]
            {
                ("I", new Vector3(-1.65f, 0f, 0f)),
                ("II", new Vector3(-.55f, 0f, 0f)),
                ("III", new Vector3(.55f, 0f, 0f)),
                ("IV", new Vector3(1.65f, 0f, 0f)),
            };
            var pillars = new List<SequencedPillar>();
            foreach (var (id, offset) in placements)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.name = "Pillar " + id;
                instance.transform.SetParent(root.transform, false);
                instance.transform.localPosition = offset;
                instance.transform.localRotation = Quaternion.identity;
                var pillar = instance.GetComponent<SequencedPillar>();
                pillar.PillarId = id;
                pillar.Controller = puzzle;
                var inscription = instance.GetComponentInChildren<TextMesh>();
                if (inscription != null) inscription.text = id;
                pillars.Add(pillar);
            }
            puzzle.Pillars = pillars.ToArray();
            BVBuilder.Box("Pillar dais", new Vector3(4.05f, .06f, 1.15f), at + new Vector3(0f, -.03f, 0f), mats.StoneDark,
                root.transform, 0f, false);
            return puzzle;
        }

        static ItemExamine PlaceDocument(GameObject prefab, ItemDocumentData data, Vector3 at, Mats mats, float yaw)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = at;
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var examine = instance.GetComponent<ItemExamine>();
            examine.Data = data;
            examine.Label = data.Label;
            BVBuilder.Box("Reading card", new Vector3(.09f, .0015f, .055f), at + new Vector3(0f, .043f, .05f),
                mats.Paper, examine.transform, 0f, false);
            // 三件道具的模型是同一个，靠卡面标题才分得清；文字不能挂在被压扁的立方体下面。
            var caption = new GameObject("Card text").AddComponent<TextMesh>();
            caption.transform.SetParent(examine.transform, false);
            caption.transform.localPosition = new Vector3(0f, .0442f, .05f);
            caption.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            caption.text = data.Title;
            caption.font = BVUi.Font();
            caption.fontSize = 64;
            caption.characterSize = .0026f;
            caption.anchor = TextAnchor.MiddleCenter;
            caption.color = new Color(.20f, .18f, .15f);
            caption.GetComponent<MeshRenderer>().sharedMaterial = caption.font.material;
            return examine;
        }

        static Transform Anchor(string name, Vector3 at, Vector3 lookAt)
        {
            var anchor = new GameObject(name).transform;
            anchor.position = at;
            anchor.rotation = Quaternion.LookRotation((lookAt - at).normalized, Vector3.up);
            return anchor;
        }
    }
}
