using System.IO;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public sealed class BlockGeometry
    {
        public const string ArtPath = TownMVDGenerator.Root + "EnvironmentV03/";
        public readonly Transform Root;
        public readonly bool Details;
        public readonly bool IndustrialNight;
        public readonly Material Pavement, WarmConcrete, CoolConcrete, Plaster, Metal, Glass, Timber, Paint, Lamp, Leaves, Roof;
        Material text;
        readonly WindowModuleData windowModule;
        public BlockGeometry(Transform root, int stage, WindowModuleData module)
        {
            windowModule = module ?? throw new InvalidDataException("缺少窗模块表。");
            Root = root;
            Details = stage >= 3;
            IndustrialNight = stage >= 4;
            Directory.CreateDirectory(ArtPath + "Materials");
            Directory.CreateDirectory(ArtPath + "Meshes");
            Directory.CreateDirectory(ArtPath + "Prefabs");
            bool color = stage >= 4;
            Pavement = Material("Pavement", color ? "A0AAA9" : "92989B", .08f);
            WarmConcrete = Material("ConcreteWarm", color ? "BEB6A1" : "ADB2B3", .08f);
            CoolConcrete = Material("ConcreteCool", color ? "6F818B" : "849398", .10f);
            Plaster = Material("Plaster", color ? "CEC6B4" : "C0C3C3", .1f);
            Metal = Material("MetalDark", "354B50", .35f, .55f);
            Glass = Material("GlassDark", "28434A", .75f, .25f);
            Timber = Material("Timber", color ? "7E715E" : "747E82", .15f);
            Paint = Material("FadedPaint", color ? "708B80" : "79888B", .23f);
            Lamp = Material("WarmGlass", color ? "B9A176" : "929D9D", .38f);
            Leaves = Material("TreeCanopy", color ? "5F7466" : "6A7B7D", .04f);
            Roof = Material("RoofSlate", "4E6067", .15f);
            Lamp.EnableKeyword("_EMISSION");
            Lamp.SetColor("_EmissionColor", color ? new Color(.32f, .22f, .09f) : new Color(.08f, .08f, .08f));
            text = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Materials/WorldText.mat");
        }
        static Material Material(string name, string hex, float smoothness, float metallic = 0)
        {
            string path = ArtPath + "Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
        public Transform Group(string name, Vector3 pos, float yaw = 0, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent ?? Root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }
        public GameObject Box(string name, Vector3 p, Vector3 size, Material mat, Transform parent = null, bool collision = true, int layer = 9)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent ?? Root, false);
            go.transform.localPosition = p;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collision) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        public GameObject Round(string name, PrimitiveType type, Vector3 p, Vector3 size, Material mat, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = 2;
            go.transform.SetParent(parent ?? Root, false);
            go.transform.localPosition = p;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        public void Window(Transform parent, Vector3 p, float width, float height, bool warm = false, bool detailed = true)
        {
            width *= windowModule.width / 1.5f;
            height *= windowModule.height / 1.5f;
            float frame = windowModule.frame;
            float front = -(windowModule.recess - .02f);
            var g = Group("WindowBay", p, 0, parent);
            Box("RecessShadow", new Vector3(0, 0, .08f), new Vector3(width + .20f, height + .20f, .2f), Metal, g, false);
            Box("InsetGlass", new Vector3(0, 0, -.035f), new Vector3(width - .12f, height - .12f, .025f), warm && !IndustrialNight ? Lamp : Glass, g, false);
            if (!Details || !detailed) return;
            foreach (float x in new[] { -width / 2, width / 2 })
                Box("WindowJamb", new Vector3(x, 0, front), new Vector3(frame, height + .14f, .3f), Plaster, g, false);
            foreach (float y in new[] { -height / 2, height / 2 })
                Box("WindowHeadSill", new Vector3(0, y, front), new Vector3(width + frame * 2, frame, .3f), Plaster, g, false);
            Box("WindowMullion", new Vector3(0, 0, -.08f), new Vector3(.05f, height, .08f), Metal, g, false);
            Box("WindowTransom", new Vector3(0, .12f, -.08f), new Vector3(width, .05f, .08f), Metal, g, false);
            Box("ProjectingSill", new Vector3(0, -height / 2 - .1f, -.22f), new Vector3(width + .35f, .12f, .52f), WarmConcrete, g, false);
        }
        public void Plaque(Transform parent, Vector3 p, string label, float width, float fontSize = .07f)
        {
            if (!Details) return;
            var g = Group("Plaque", p, 0, parent);
            Box("PlaquePanel", Vector3.zero, new Vector3(width, .48f, .08f), Metal, g, false);
            var go = new GameObject("PlaqueLetters");
            go.transform.SetParent(g, false);
            go.transform.localPosition = new Vector3(0, 0, -.05f);
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = MVDHUD.GetFont();
            mesh.fontSize = 48;
            mesh.characterSize = fontSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.text = label;
            mesh.color = new Color(.87f, .83f, .67f);
            go.GetComponent<MeshRenderer>().sharedMaterial = text;
            go.AddComponent<RuntimeSign>();
        }
        public Transform Building(BlockBuilding b, bool openDoor = false, bool collision = true)
        {
            var g = Group(b.id, new Vector3(b.x, 0, b.z), b.yaw);
            float w = b.width, d = b.depth, h = b.height;
            Material surface = b.style == 1 ? WarmConcrete : b.style == 2 ? Paint : Plaster;
            Box("FloorSlab", new Vector3(0, -.04f, 0), new Vector3(w, .16f, d), Pavement, g, collision, 8);
            Box("BackWall", new Vector3(0, h / 2, d / 2), new Vector3(w, h, .25f), surface, g, collision);
            foreach (float x in new[] { -w / 2, w / 2 })
                Box("SideWall", new Vector3(x, h / 2, 0), new Vector3(.25f, h, d), surface, g, collision);
            float doorWidth = openDoor ? 2.4f : 1.7f;
            foreach (float side in new[] { -1f, 1f })
                Box("FrontWallWing", new Vector3(side * (w + doorWidth) / 4, h / 2, -d / 2), new Vector3((w - doorWidth) / 2, h, .25f), surface, g, collision);
            Box("DoorLintel", new Vector3(0, (h + 2.6f) / 2, -d / 2), new Vector3(doorWidth, h - 2.6f, .25f), surface, g, collision);
            if (!openDoor) Box("ShopDoor", new Vector3(0, 1.25f, -d / 2 - .08f), new Vector3(doorWidth - .12f, 2.5f, .12f), Glass, g, collision);
            Box("RoofSlab", new Vector3(0, h, 0), new Vector3(w + .5f, .3f, d + .5f), WarmConcrete, g, collision);
            Box("GroundPlinth", new Vector3(0, .24f, -d / 2 - .15f), new Vector3(w, .45f, .18f), CoolConcrete, g, false);
            // 门洞的地脚线拆分，保持真实通行。
            foreach (var child in g.GetComponentsInChildren<Transform>())
                if (child.name == "GroundPlinth" && openDoor) Object.DestroyImmediate(child.gameObject);
            int floors = Mathf.Max(1, Mathf.FloorToInt(h / 2.8f));
            for (int row = 0; row < floors && b.id != "Station"; row++)
            {
                float y = 1.65f + row * 2.85f;
                int bays = Mathf.Max(2, Mathf.FloorToInt(w / 2.7f));
                for (int i = 0; i < bays; i++)
                {
                    float x = (i + .5f) * w / bays - w / 2;
                    if (row == 0 && Mathf.Abs(x) < doorWidth / 2 + .6f) continue;
                    Window(g, new Vector3(x, y, -d / 2 - .16f), b.style == 2 ? 1.1f : 1.55f, row == 0 ? 1.7f : 1.45f, (i + row + b.style) % 5 == 0, collision);
                }
                if (row > 0) Box("StoreyBand", new Vector3(0, row * 2.85f + .15f, -d / 2 - .17f), new Vector3(w + .2f, .16f, .35f), WarmConcrete, g, false);
            }
            if (b.style == 1) GableRoof(g, w + .8f, d + .8f, h + .15f);
            else
            {
                Box("Parapet", new Vector3(0, h + .4f, -d / 2), new Vector3(w + .4f, .6f, .3f), surface, g, false);
                foreach (float x in new[] { -w / 2 + .3f, w / 2 - .3f })
                    Box("FacadePier", new Vector3(x, h / 2, -d / 2 - .18f), new Vector3(.3f, h, .3f), WarmConcrete, g, false);
            }
            if (Details && collision)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    var flank = Group("SideWindowRows", new Vector3(side * (w / 2 + .17f), 0, 0), side < 0 ? 90 : -90, g);
                    for (int row = 0; row < floors; row++)
                        for (float z = -d / 2 + 2; z < d / 2 - .8f; z += 3.2f)
                            Window(flank, new Vector3(z, 1.65f + row * 2.85f, 0), 1.35f, 1.5f);
                }
                Plaque(g, new Vector3(0, 3.05f, -d / 2 - .22f), b.label ?? "", Mathf.Min(w - .8f, 4), .065f);
                Box("DoorCanopy", new Vector3(0, 2.75f, -d / 2 - .65f), new Vector3(2.6f, .12f, 1.6f), Metal, g, false);
                if (b.style == 2)
                    for (int i = 0; i < 5; i++) Box("SunshadeFin", new Vector3(-w / 2 + .6f + i * (w - 1.2f) / 4, 2.3f, -d / 2 - .4f), new Vector3(.12f, 2.7f, .55f), WarmConcrete, g, false);
            }
            return g;
        }
        void GableRoof(Transform parent, float width, float depth, float y)
        {
            string path = ArtPath + "Meshes/Roof_" + width.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "_" + depth.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "GabledRoof" };
                float w = width / 2, d = depth / 2;
                mesh.vertices = new[] { new Vector3(-w, 0, -d), new Vector3(w, 0, -d), new Vector3(0, 1.35f, -d), new Vector3(-w, 0, d), new Vector3(w, 0, d), new Vector3(0, 1.35f, d) };
                mesh.triangles = new[] { 0, 2, 1, 3, 4, 5, 0, 3, 5, 0, 5, 2, 1, 2, 5, 1, 5, 4, 0, 1, 4, 0, 4, 3 };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
            }
            var g = Group("GabledRoof", new Vector3(0, y, 0), 0, parent);
            g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Roof;
        }
        public void Bench(Vector3 p, float yaw = 0)
        {
            var g = Group("Bench", p, yaw);
            for (int i = 0; i < 4; i++) Box("SeatSlat", new Vector3(0, .48f, -.22f + i * .14f), new Vector3(1.9f, .09f, .1f), Timber, g);
            for (int i = 0; i < 3; i++) Box("BackSlat", new Vector3(0, .72f + i * .16f, .25f), new Vector3(1.9f, .1f, .08f), Timber, g);
            foreach (float x in new[] { -.7f, .7f }) Box("BenchFrame", new Vector3(x, .23f, 0), new Vector3(.09f, .46f, .55f), Metal, g);
        }
        public void StreetLamp(Vector3 p, float yaw = 0, bool light = false)
        {
            var g = Group("StreetLamp", p, yaw);
            Box("LampBase", new Vector3(0, .15f, 0), new Vector3(.28f, .3f, .28f), CoolConcrete, g);
            Round("LampPole", PrimitiveType.Cylinder, new Vector3(0, 2.9f, 0), new Vector3(.12f, 2.9f, .12f), Metal, g);
            Box("LampArm", new Vector3(.5f, 5.8f, 0), new Vector3(1.1f, .09f, .12f), Metal, g, false);
            Box("LampHousing", new Vector3(1, 5.7f, 0), new Vector3(.75f, .16f, .35f), Metal, g, false);
            Box("LampDiffuser", new Vector3(1, 5.6f, 0), new Vector3(.6f, .03f, .27f), IndustrialNight ? Glass : Lamp, g, false);
            if (Details && light && !IndustrialNight)
            {
                var point = Group("WorkingLamp", new Vector3(1, 5.45f, 0), 0, g).gameObject.AddComponent<Light>();
                point.type = LightType.Point;
                point.color = new Color(1, .79f, .50f);
                point.range = 9;
                point.intensity = 2.3f;
                point.shadows = LightShadows.None;
            }
        }
        public void Planter(Vector3 p, bool tree = false)
        {
            var g = Group(tree ? "TreePlanter" : "FlowerPlanter", p);
            Box("PlanterBase", new Vector3(0, .2f, 0), new Vector3(2.2f, .4f, 1.2f), WarmConcrete, g);
            Box("Soil", new Vector3(0, .43f, 0), new Vector3(1.9f, .08f, .95f), Timber, g, false);
            if (tree)
            {
                Round("TreeTrunk", PrimitiveType.Cylinder, new Vector3(0, 2.8f, 0), new Vector3(.28f, 2.4f, .28f), Timber, g);
                Round("TreeCanopy", PrimitiveType.Sphere, new Vector3(0, 5.6f, 0), new Vector3(4.2f, 4.7f, 3.8f), Leaves, g);
            }
            else for (int i = 0; i < 3; i++) Round("Shrub", PrimitiveType.Sphere, new Vector3(-.6f + .6f * i, .65f, 0), new Vector3(.7f, .55f, .7f), Leaves, g);
        }
        public void Rail(Vector3 a, Vector3 b, float height = 1.05f, Transform owner = null)
        {
            var g = Group("Railing", (a + b) / 2, Quaternion.LookRotation(b - a).eulerAngles.y, owner);
            float length = Vector3.Distance(a, b);
            Box("TopRail", new Vector3(0, height, 0), new Vector3(.065f, .065f, length), Metal, g);
            Box("LowerRail", new Vector3(0, .42f, 0), new Vector3(.045f, .045f, length), Metal, g);
            int posts = Mathf.CeilToInt(length / 2);
            for (int i = 0; i <= posts; i++) Box("RailPost", new Vector3(0, height / 2, -length / 2 + length * i / posts), new Vector3(.07f, height, .07f), Metal, g);
        }
        public void SaveModules()
        {
            if (!Details) return;
            var sample = Group("WindowModule", new Vector3(0, -100, 0));
            Window(sample, Vector3.zero, 1.5f, 1.5f);
            PrefabUtility.SaveAsPrefabAsset(sample.gameObject, ArtPath + "Prefabs/WindowModule.prefab");
            Object.DestroyImmediate(sample.gameObject);
        }
    }
    [System.Serializable] public sealed class BlockBuilding
    {
        public string id, label;
        public float x, z, width, depth, height, yaw;
        public int style;
    }
    [System.Serializable] public sealed class BlockCamera
    {
        public string id;
        public float x, y, z, lookX, lookY, lookZ;
    }
    [System.Serializable] public sealed class WindowModuleData { public float width, height, recess, frame; }
    [System.Serializable] public sealed class StreetModuleData { public float roadHalfWidth, northPavementEdge, southPavementEdge, kerbHeight; }
    [System.Serializable] public sealed class BlockLayout
    {
        public int randomSeed;
        public BlockBuilding station;
        public BlockBuilding[] shops, neighbours;
        public BlockCamera[] cameraMarkers;
        public WindowModuleData windowModule;
        public StreetModuleData street;
        public static BlockLayout Load()
        {
            var layout = JsonUtility.FromJson<BlockLayout>(File.ReadAllText(TownMVDGenerator.Root + "Data/town_layout_v03.json"));
            if (layout == null || layout.shops.Length != 7 || layout.cameraMarkers.Length < 7 || layout.street.roadHalfWidth < 4)
                throw new InvalidDataException("V03 布局不满足双侧七门面与至少8米净宽。");
            if (layout.windowModule == null || layout.windowModule.width < 1 || layout.windowModule.height < 1 || layout.windowModule.frame <= 0 || layout.windowModule.recess < .1f || layout.windowModule.recess > .25f)
                throw new InvalidDataException("V03 窗模块尺寸或凹入深度非法。");
            return layout;
        }
    }
}
