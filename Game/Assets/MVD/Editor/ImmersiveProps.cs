using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>沉浸玩法的物件构造（2026-11-24 自 ImmersiveTownGenerator 抽出，逻辑逐行照搬）。
    /// 只负责"造东西"：不关旧 HUD、不改玩家手感、不写 RenderSettings、不动构建列表。
    /// 由 ImmersiveTownGenerator（Town_Immersive）与 P1GameplayWire（Town_MVD_V03）共用，避免两份构造代码。</summary>
    internal static class ImmersiveProps
    {
        internal sealed class Ctx
        {
            public Transform Root;                       // 所有生成物的父节点
            public ImmersiveExperience Experience;
            public RainyMaterialLibrary M;
            public Material Paper, Ink, Cover, Skin, Coat, Cloth, Brass;
        }

        internal static Ctx CreateContext(Transform root, ImmersiveExperience experience)
        {
            const string art = ImmersiveTownGenerator.Art;
            var m = RainyMaterialLibrary.LoadExisting();
            return new Ctx
            {
                Root = root, Experience = experience, M = m,
                Paper = Material(art, "ArchivePaper", new Color(.75f, .70f, .53f), m.Paper),
                Ink = Material(art, "Ink", new Color(.07f, .10f, .11f)),
                Cover = Material(art, "BookCloth", new Color(.24f, .33f, .29f), m.Wood),
                Skin = Material(art, "Skin", new Color(.58f, .44f, .34f)),
                Coat = Material(art, "StationCoat", new Color(.19f, .25f, .24f)),
                Cloth = Material(art, "ArchiveCoat", new Color(.31f, .28f, .25f)),
                Brass = Material(art, "WornBrass", new Color(.38f, .29f, .15f), m.Metal),
            };
        }

        /// <summary>按既定顺序加载 9 条资料资产（缺失即抛：它们由 ImmersiveTownGenerator 生成过一次）。</summary>
        internal static EvidenceRecord[] LoadRecords()
        {
            string[] ids = { "town_book", "old_photo", "notice", "broadcast", "past_mark", "station_mark", "clue_a", "clue_b", "archive_final" };
            var records = new EvidenceRecord[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                records[i] = AssetDatabase.LoadAssetAtPath<EvidenceRecord>(ImmersiveTownGenerator.Art + "Data/" + ids[i] + ".asset");
                if (records[i] == null) throw new FileNotFoundException("资料资产缺失（先在 Town_Immersive 跑一次 Generate）：", ImmersiveTownGenerator.Art + "Data/" + ids[i] + ".asset");
            }
            return records;
        }

        internal static VisionProfile[] LoadProfiles()
        {
            return new[]
            {
                AssetDatabase.LoadAssetAtPath<VisionProfile>(ImmersiveTownGenerator.Art + "Data/Vision_Reality.asset"),
                AssetDatabase.LoadAssetAtPath<VisionProfile>(ImmersiveTownGenerator.Art + "Data/Vision_StationMaster.asset"),
                AssetDatabase.LoadAssetAtPath<VisionProfile>(ImmersiveTownGenerator.Art + "Data/Vision_Archivist.asset"),
            };
        }

        internal static Material Material(string art, string id, Color colour, Material template = null)
        {
            string path = art + "Materials/" + id + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = template == null ? new Material(Shader.Find("Universal Render Pipeline/Lit")) : new Material(template);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", colour); mat.SetFloat("_Smoothness", .25f);
            EditorUtility.SetDirty(mat); return mat;
        }

        internal static GameObject Box(Ctx c, string name, Transform parent, Vector3 position, Vector3 size, Material mat, bool collision = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.layer = collision ? 9 : 2;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        internal static Transform Group(Ctx c, string id, Vector3 position, float yaw = 0, Transform parent = null)
        {
            var go = new GameObject(id).transform;
            go.SetParent(parent ?? c.Root, false); go.localPosition = position; go.localRotation = Quaternion.Euler(0, yaw, 0);
            return go;
        }

        internal static void Text(Transform parent, Vector3 pos, string text, float size, Color colour)
        {
            var go = new GameObject("PrintedDetail"); go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.layer = 2;
            var label = go.AddComponent<TextMesh>(); label.font = MVDHUD.GetFont(); label.fontSize = 48;
            label.characterSize = size * .1f; label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.text = text; label.color = colour;
            go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Materials/WorldText.mat");
            go.AddComponent<RuntimeSign>();
        }

        internal static SceneInteraction Interact(Ctx c, GameObject go, SceneAction action, string caption, string record = null, Transform model = null)
        {
            var item = go.AddComponent<SceneInteraction>(); item.Experience = c.Experience; item.Action = action; item.Caption = caption;
            item.Evidence = record == null ? null : c.Experience.FindRecord(record); item.InspectionModel = model; return item;
        }

        /// <summary>造一扇可开合的门。hinge 为铰点世界坐标，yaw 为门关闭时的朝向（度），leaf 沿铰点局部 +X 伸出。</summary>
        internal static SwingDoor Door(Ctx c, string id, Vector3 hinge, float yaw, float width, float height, float angle, SceneAction action)
        {
            var pivot = Group(c, id, hinge, yaw);
            var leaf = Box(c, id + "_Leaf", pivot, new Vector3(width / 2, height / 2, 0), new Vector3(width, height, .12f), c.M.Wood, true);
            var swing = pivot.gameObject.AddComponent<SwingDoor>();
            swing.Experience = c.Experience; swing.Leaf = leaf.transform; swing.LeafCollider = leaf.GetComponent<BoxCollider>(); swing.OpenAngle = angle;
            Box(c, "Handle", pivot, new Vector3(width - .13f, 1.05f, -.10f), new Vector3(.035f, .18f, .045f), c.Brass);
            Interact(c, leaf, action, "推门"); return swing;
        }

        internal static void HistoryBook(Ctx c, Vector3 position, float yaw = 0)
        {
            var book = Group(c, "HistoryBook", position, yaw);
            var model = Group(c, "BookModel", Vector3.zero, 0, book);
            Box(c, "Pages", model, Vector3.zero, new Vector3(.36f, .49f, .064f), c.Paper);
            foreach (float side in new[] { -1f, 1f }) Box(c, "ClothCover", model, new Vector3(0, 0, side * .038f), new Vector3(.40f, .53f, .014f), c.Cover);
            Box(c, "Spine", model, new Vector3(-.195f, 0, 0), new Vector3(.026f, .53f, .09f), c.Cover);
            Text(model, new Vector3(0, .05f, -.049f), "雨季\n步行手册", .045f, new Color(.68f, .61f, .40f));
            var back = Group(c, "BackImprint", new Vector3(0, 0, .049f), 180, model);
            Text(back, Vector3.zero, "07\n等最后一盏灯", .025f, new Color(.68f, .61f, .40f));
            var hit = book.gameObject.AddComponent<BoxCollider>(); hit.size = new Vector3(.42f, .55f, .12f); book.gameObject.layer = 9;
            Interact(c, book.gameObject, SceneAction.Inspect, "检查书籍", "town_book", model);
        }

        internal static void OldPhotograph(Ctx c, Vector3 position, float yaw = 0)
        {
            string path = ImmersiveTownGenerator.Art + "Textures/OldBridgePhoto.png";
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.Copy("Documentation/RainyTown/evidence/After/05_View_A.png", path);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
            }
            var mat = Material(ImmersiveTownGenerator.Art, "PhotoImage", new Color(.86f, .78f, .62f));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); EditorUtility.SetDirty(mat);
            var photo = Group(c, "OldPhotograph", position, yaw); var model = Group(c, "PhotoModel", Vector3.zero, 0, photo);
            Box(c, "Card", model, Vector3.zero, new Vector3(.52f, .34f, .018f), c.Paper);
            Box(c, "SilverPrint", model, new Vector3(0, .015f, -.012f), new Vector3(.47f, .265f, .006f), mat);
            var back = Group(c, "HandwrittenBack", new Vector3(0, 0, .013f), 180, model);
            Text(back, Vector3.zero, "那晚也下雨\n日期已被晕开", .022f, new Color(.15f, .18f, .18f));
            var hit = photo.gameObject.AddComponent<BoxCollider>(); hit.size = new Vector3(.54f, .36f, .05f); photo.gameObject.layer = 9;
            Interact(c, photo.gameObject, SceneAction.Inspect, "查看照片", "old_photo", model);
        }

        internal static void OldRadio(Ctx c, Vector3 position, float yaw = 0)
        {
            var go = Group(c, "OldRadio", position, yaw);
            Box(c, "WoodCase", go, Vector3.zero, new Vector3(.65f, .42f, .25f), c.M.Wood);
            Box(c, "Speaker", go, new Vector3(-.12f, 0, -.135f), new Vector3(.29f, .27f, .015f), c.Cloth);
            for (int i = 0; i < 8; i++) Box(c, "Grille", go, new Vector3(-.25f + i * .037f, 0, -.15f), new Vector3(.01f, .24f, .012f), c.Brass);
            Box(c, "Dial", go, new Vector3(.18f, .07f, -.14f), new Vector3(.14f, .08f, .02f), c.Paper);
            Box(c, "Knob", go, new Vector3(.18f, -.09f, -.16f), new Vector3(.055f, .055f, .03f), c.Ink);
            go.gameObject.layer = 9; go.gameObject.AddComponent<BoxCollider>().size = new Vector3(.65f, .42f, .28f);
            Interact(c, go.gameObject, SceneAction.Radio, "开关收音机", "broadcast");
        }

        /// <summary>站长手里/面前的时刻表板。返回其 Transform（HumanoidNpcBehaviour.Timetable 用）。</summary>
        internal static Transform StationTimetable(Ctx c)
        {
            var timetable = Group(c, "StationTimetableProp", Vector3.zero);
            Box(c, "Clipboard", timetable, Vector3.zero, new Vector3(.32f, .23f, .025f), c.M.Wood);
            Box(c, "TimetablePage", timetable, new Vector3(0, 0, -.018f), new Vector3(.29f, .20f, .008f), c.Paper);
            Text(timetable, new Vector3(0, 0, -.025f), "07 / 末班\n22:40", .024f, new Color(.13f, .17f, .18f));
            return timetable;
        }

        internal static void StreetNotice(Ctx c, Vector3 position, float yaw = 0)
        {
            var board = Group(c, "RainNotice", position, yaw);
            Box(c, "NoticeFrame", board, Vector3.zero, new Vector3(.72f, .94f, .1f), c.M.Wood);
            Box(c, "RainPaper", board, new Vector3(0, 0, -.06f), new Vector3(.60f, .80f, .018f), c.Paper);
            Text(board, new Vector3(0, .1f, -.073f), "雨季告示\n东侧旧通道\n停止通行", .045f, new Color(.14f, .18f, .18f));
            board.gameObject.layer = 9; board.gameObject.AddComponent<BoxCollider>().size = new Vector3(.74f, .96f, .15f);
            Interact(c, board.gameObject, SceneAction.Read, "阅读告示", "notice");
        }

        internal static Transform ArchiveInterior(Ctx c, Vector3 cabinetPosition)
        {
            var cabinet = Group(c, "ArchiveCabinet", cabinetPosition);
            Box(c, "CabinetBody", cabinet, new Vector3(0, .55f, 0), new Vector3(.9f, 1.1f, 1.8f), c.M.Wood, true);
            var drawer = Group(c, "ArchiveDrawer", new Vector3(-.49f, .7f, 0), 0, cabinet);
            var front = Box(c, "DrawerFront", drawer, Vector3.zero, new Vector3(.09f, .42f, 1.65f), c.M.Wood, true);
            Box(c, "DrawerHandle", drawer, new Vector3(-.09f, 0, 0), new Vector3(.035f, .05f, .28f), c.Brass);
            var folder = Group(c, "EquipmentRecordModel", new Vector3(-.11f, .43f, 0), 90, drawer);
            Box(c, "Folder", folder, Vector3.zero, new Vector3(.46f, .33f, .025f), c.Paper);
            Text(folder, new Vector3(0, 0, -.015f), "设备清单\n钟体：未曾安装\n07 / 联络线", .030f, new Color(.10f, .13f, .14f));
            Interact(c, front, SceneAction.Drawer, "检查档案抽屉", "archive_final", folder);
            RainyArchitecture.Light(c.Root, cabinetPosition + new Vector3(-2, 2.7f, -.5f), new Color(1, .78f, .5f), 2.8f, 7, "ArchiveReadingLamp");
            var room = new RainyModel("ArchiveReadingFurniture", c.Root, Vector3.zero, 0, ImmersiveTownGenerator.Art + "Meshes/");
            Vector3 table = cabinetPosition + new Vector3(6, 0, 7);
            room.Box(c.M.Wood, new Vector3(table.x, .78f, table.z), new Vector3(3, .12f, 1.3f), true);
            foreach (float x in new[] { table.x - 1.2f, table.x + 1.2f }) foreach (float z in new[] { table.z - .5f, table.z + .5f })
                room.Box(c.M.Wood, new Vector3(x, .38f, z), new Vector3(.12f, .76f, .12f), true);
            for (int i = 0; i < 9; i++) room.Box(c.Paper, new Vector3(table.x, .87f + i * .025f, table.z), new Vector3(.35f, .018f, .45f));
            room.Finish();
            return drawer;
        }

        internal static GameObject Mark(Ctx c, string id, Vector3 p, float yaw, string words, string record)
        {
            var mark = Group(c, id, p, yaw);
            Box(c, "EnamelPlate", mark, Vector3.zero, new Vector3(.75f, .48f, .025f), c.Paper);
            Text(mark, new Vector3(0, 0, -.02f), words, .045f, new Color(.16f, .21f, .22f));
            mark.gameObject.layer = 9; mark.gameObject.AddComponent<BoxCollider>().size = new Vector3(.78f, .52f, .06f);
            Interact(c, mark.gameObject, SceneAction.MemoryMark, "查看旧印记", record); return mark.gameObject;
        }

        internal static void Archivist(Ctx c, Vector3 feet, float yaw)
        {
            var figure = Group(c, "ArchivistPresence", feet, yaw);
            foreach (float x in new[] { -.105f, .105f })
            {
                Rounded(c, "Trouser", figure, new Vector3(x, .42f, 0), new Vector3(.17f, .72f, .19f), c.Ink);
                Rounded(c, "Shoe", figure, new Vector3(x, .10f, .07f), new Vector3(.19f, .16f, .34f), c.Ink);
            }
            Rounded(c, "CoatBody", figure, new Vector3(0, 1.08f, 0), new Vector3(.53f, .75f, .35f), c.Cloth);
            Box(c, "Shirt", figure, new Vector3(0, 1.32f, .17f), new Vector3(.15f, .20f, .025f), c.Paper);
            var head = Group(c, "Head", new Vector3(0, 1.59f, 0), 0, figure);
            Rounded(c, "Face", head, Vector3.zero, new Vector3(.23f, .29f, .24f), c.Skin);
            Rounded(c, "Nose", head, new Vector3(0, -.015f, .118f), new Vector3(.03f, .055f, .045f), c.Skin);
            foreach (float x in new[] { -.047f, .047f })
            {
                Rounded(c, "Eye", head, new Vector3(x, .026f, .110f), new Vector3(.018f, .014f, .009f), c.Ink);
                Box(c, "Brow", head, new Vector3(x, .048f, .109f), new Vector3(.042f, .006f, .008f), c.Ink);
                Rounded(c, "Ear", head, new Vector3(Mathf.Sign(x) * .115f, -.008f, 0), new Vector3(.035f, .075f, .045f), c.Skin);
            }
            Box(c, "Mouth", head, new Vector3(0, -.075f, .110f), new Vector3(.045f, .005f, .008f), c.Cloth);
            Rounded(c, "Hair", head, new Vector3(0, .115f, -.025f), new Vector3(.24f, .13f, .24f), c.Ink);
            Rounded(c, "HairBun", head, new Vector3(0, .03f, -.14f), new Vector3(.11f, .11f, .10f), c.Ink);
            var left = Arm(c, figure, -1, c.Cloth, out var leftFore); var right = Arm(c, figure, 1, c.Cloth, out var rightFore);
            var papers = Group(c, "WorkPapers", new Vector3(0, 1.10f, .42f), 0, figure);
            Box(c, "Clipboard", papers, Vector3.zero, new Vector3(.42f, .40f, .035f), c.M.Wood);
            Box(c, "TimeSheet", papers, new Vector3(0, 0, -.025f), new Vector3(.38f, .35f, .01f), c.Paper);
            var presence = figure.gameObject.AddComponent<NPCPresence>();
            presence.Game = c.Experience.Game; presence.Head = head; presence.LeftArm = left; presence.RightArm = right;
            presence.LeftForearm = leftFore; presence.RightForearm = rightFore; presence.WorkPaper = papers;
            presence.Archivist = true; presence.PersonId = "archivist";
        }

        internal static void Shelter(Ctx c, string id, Vector3 p, bool desk)
        {
            var model = new RainyModel(id, c.Root, p, 0, ImmersiveTownGenerator.Art + "Meshes/");
            model.Box(c.M.Roof, new Vector3(0, 2.65f, 0), new Vector3(3.5f, .12f, 3.5f), true);
            foreach (float x in new[] { -1.6f, 1.6f }) model.Box(c.M.Metal, new Vector3(x, 1.3f, 1.4f), new Vector3(.08f, 2.6f, .08f), true);
            if (desk)
            {
                model.Box(c.M.Wood, new Vector3(0, .78f, .65f), new Vector3(2, .12f, .8f), true);
                foreach (float x in new[] { -.8f, .8f }) model.Box(c.M.Metal, new Vector3(x, .38f, .65f), new Vector3(.09f, .76f, .5f), true);
                for (int i = 0; i < 7; i++) model.Box(c.Paper, new Vector3(.5f, .87f + i * .024f, .65f), new Vector3(.32f, .02f, .42f));
            }
            model.Finish();
        }

        internal static Transform Rounded(Ctx c, string name, Transform parent, Vector3 p, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = p; go.transform.localScale = size; go.layer = 2;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>()); go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        internal static Transform Arm(Ctx c, Transform figure, float side, Material garment, out Transform forearm)
        {
            var shoulder = Group(c, side < 0 ? "LeftArm" : "RightArm", new Vector3(side * .22f, 1.38f, 0), 0, figure);
            Rounded(c, "Sleeve", shoulder, new Vector3(0, -.16f, 0), new Vector3(.17f, .39f, .18f), garment);
            forearm = Group(c, "Forearm", new Vector3(0, -.32f, 0), 0, shoulder);
            Rounded(c, "Cuff", forearm, new Vector3(0, -.13f, 0), new Vector3(.15f, .32f, .16f), garment);
            Rounded(c, "Hand", forearm, new Vector3(0, -.30f, 0), new Vector3(.11f, .16f, .09f), c.Skin);
            return shoulder;
        }
    }
}
