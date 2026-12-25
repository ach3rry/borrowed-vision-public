using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class P1FacadeCraft
    {
        const string MaterialDir = TownMVDGenerator.Root + "Art/Materials/";
        const string MeshDir = BlockGeometry.ArtPath + "Meshes/";
        const string Textures = "Assets/Art/PBR/PolyHaven/";
        public const string RootName = "P1_FacadeCraft";
        const string FacadePrefix = "Facade_";
        static readonly HashSet<string> WallNames = new()
        {
            "PartyWall", "PartyWallRear", "Spandrel", "LintelCourse", "MasonryPier",
            "GroundFloorHead", "ShopPartyPier", "ShopCentralPier", "GableEnd"
        };

        [MenuItem("Tools/Group 9/P1/Rebuild Street Facade Details")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            Apply();
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("主街立面未能保存");
        }

        public static void Apply()
        {
            var environment = GameObject.Find("GeneratedEnvironment");
            if (environment == null) throw new InvalidOperationException("找不到主街生成环境");
            var root = BVBuilder.Root(RootName);
            var brick = Finish("FacadeBrick", "brick_wall_07", Tint("#6E4A35", 1.11f), .35f);
            var plaster = Finish("FacadePlaster", "grey_plaster", Tint("#3D434B", 1.72f), .32f);
            var repair = Finish("FacadeRepair", "damaged_plaster", Tint("#CFC4AE", .54f), .49f);
            var timber = Finish("FacadeTimber", "wood_planks_grey", Tint("#6E4A35", .93f), .39f);
            var drip = Finish("FacadeDrip", "concrete_wall_001", Tint("#3D434B", 1.55f), .40f);
            var damp = GetMaterial("FacadeDamp", "Group9/FacadeDamp");
            var dampColor = Tint("#14161A", .62f);
            dampColor.a = .68f;
            damp.SetColor("_StainColor", dampColor);
            EditorUtility.SetDirty(damp);

            Mesh plank = null;
            foreach (var building in BlockLayout.Load().shops)
            {
                var house = environment.transform.Find(building.id);
                if (house == null || house.Find("RecessedWindow") == null)
                    throw new InvalidOperationException($"缺少 {building.id} 的开窗立面，请先重建工业小镇");
                var craft = new GameObject(FacadePrefix + building.id).transform;
                craft.SetParent(root, false);
                craft.SetPositionAndRotation(house.position, house.rotation);

                // 各块墙共用以房屋坐标计量的 UV，接缝两边的砖缝仍连续。
                var normalWalls = new List<MeshFilter>();
                var repairs = new List<MeshFilter>();
                var shopPiers = new List<MeshFilter>();
                bool patched = building.id is "Repairs" or "Tailor";
                foreach (var part in house.GetComponentsInChildren<MeshFilter>())
                {
                    if (!WallNames.Contains(part.name)) continue;
                    bool patch = patched && part.name == "GroundFloorHead";
                    bool pier = building.style != 1 && part.name is ("ShopPartyPier" or "ShopCentralPier");
                    (patch ? repairs : pier ? shopPiers : normalWalls).Add(part);
                    part.GetComponent<MeshRenderer>().enabled = false;
                }
                BakeWalls(craft, "WallSkin", normalWalls, building.style == 1 ? brick : plaster, 1.8f);
                if (repairs.Count > 0) BakeWalls(craft, "ReplasteredLintel", repairs, repair, 1.8f);
                if (shopPiers.Count > 0) BakeWalls(craft, "StoneShopPiers", shopPiers, drip, 1.8f);

                float wall = -building.depth / 2f;
                Trim(craft, "EavesCornice", new Vector3(0, building.height - .24f, wall - .154f),
                    new Vector3(building.width + .10f, .105f, .22f), drip);
                foreach (Transform window in house)
                {
                    if (window.name != "RecessedWindow") continue;
                    var glass = window.Find("WindowGlass");
                    var pos = window.localPosition;
                    float height = glass.localScale.y;
                    float width = glass.localScale.x;
                    Trim(craft, "LintelDrip", pos + new Vector3(0, height / 2f + .044f, -.173f),
                        new Vector3(width + .13f, .087f, .105f), drip);
                    Trim(craft, "SillDripLip", pos + new Vector3(0, -height / 2f - .073f, -.191f),
                        new Vector3(width + .10f, .032f, .08f), drip);
                }

                if (patched)
                {
                    var window = house.Find("RecessedWindow");
                    var glass = window.Find("WindowGlass");
                    plank ??= PlankMesh(glass.GetComponent<MeshFilter>().sharedMesh);
                    BoardOneWindow(window, glass, craft, timber, plank);
                }
                BuildDamp(craft, house, damp, wall);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[P1FacadeCraft] {root.childCount} 栋完成连续墙纹、檐口、滴水边与局部返潮。");
        }

        static void BoardOneWindow(Transform window, Transform glass, Transform craft, Material timber, Mesh plank)
        {
            var pos = window.localPosition;
            float w = glass.localScale.x, h = glass.localScale.y;
            P1LightingSetup.HideWindowGlow(glass.position);
            for (int i = 0; i < 5; i++)
                Trim(craft, $"Board_{i}", pos + new Vector3(0, (i - 2f) * h / 5f, -.008f),
                    new Vector3(w - .05f, h / 5f - .018f, .039f), timber)
                    .GetComponent<MeshFilter>().sharedMesh = plank;
            var brace = Trim(craft, "BoardCrossBrace", pos + new Vector3(0, -.21f, -.039f),
                new Vector3(w - .08f, .092f, .034f), timber);
            brace.transform.localRotation = Quaternion.Euler(0, 0, 9);
            brace.GetComponent<MeshFilter>().sharedMesh = plank;
        }

        static Mesh PlankMesh(Mesh cube)
        {
            const string path = MeshDir + "R13_WindowBoard.asset";
            var plank = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (plank == null)
            {
                plank = UnityEngine.Object.Instantiate(cube);
                plank.name = "WindowBoard";
                AssetDatabase.CreateAsset(plank, path);
            }
            var vertices = cube.vertices;
            var normals = cube.normals;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i];
                var n = normals[i];
                float across = Mathf.Abs(n.y) > .9f ? p.z : p.y;
                float along = Mathf.Abs(n.x) > .9f ? p.z : p.x;
                uv[i] = new Vector2(.296f + across * .158f, .5f + along * .91f);
            }
            // 只采样单块木板，并让木纹沿封窗板的长边走。
            plank.uv = uv;
            plank.RecalculateTangents();
            EditorUtility.SetDirty(plank);
            return plank;
        }

        internal static void HideBoardedWindowGlow()
        {
            var facade = GameObject.Find(RootName);
            if (facade == null) return;
            var environment = GameObject.Find("GeneratedEnvironment").transform;
            foreach (Transform house in facade.transform)
                if (house.Find("Board_0") != null &&
                    environment.Find($"{house.name.Substring(FacadePrefix.Length)}/RecessedWindow/WindowGlass") is Transform glass)
                    P1LightingSetup.HideWindowGlow(glass.position);
        }

        static GameObject Trim(Transform craft, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var trim = BVBuilder.Box(name, size, craft.TransformPoint(pos), mat, craft,
                rotY: craft.eulerAngles.y, collision: false);
            GameObjectUtility.SetStaticEditorFlags(trim, StaticEditorFlags.BatchingStatic);
            return trim;
        }

        /// <summary>
        /// 把一组墙件并成一张按世界尺度铺 UV 的墙皮（默认 1.8m 一个纹理周期）。
        /// AlphaTownEdge 的街屋也复用：meshKey 指定落盘文件名主体，uvOffset 给整栋楼错开纹理相位。
        /// </summary>
        internal static void BakeWalls(Transform craft, string name, List<MeshFilter> parts, Material material, float metres,
            string meshKey = null, Vector2 uvOffset = default(Vector2))
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            foreach (var part in parts)
            {
                int start = vertices.Count;
                var local = craft.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var normalMatrix = local.inverse.transpose;
                var mesh = part.sharedMesh;
                var source = mesh.vertices;
                var sourceNormals = mesh.normals;
                for (int i = 0; i < source.Length; i++)
                {
                    var p = local.MultiplyPoint3x4(source[i]);
                    var n = normalMatrix.MultiplyVector(sourceNormals[i]).normalized;
                    vertices.Add(p);
                    normals.Add(n);
                    Vector2 surface = Mathf.Abs(n.y) > .9f
                        ? new Vector2(p.x, p.z)
                        : new Vector2(Mathf.Abs(n.x) > .5f ? p.z : p.x, p.y);
                    uv.Add(surface / metres + uvOffset);
                }
                foreach (int i in mesh.triangles) indices.Add(start + i);
            }
            AssignMesh(craft, name, material, vertices, uv, indices, normals, meshKey);
        }

        static void BuildDamp(Transform craft, Transform house, Material damp, float wall)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            void Patch(float left, float right, float bottom, float top, float z, float pattern)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] { new Vector3(left, bottom, z), new Vector3(left, top, z),
                    new Vector3(right, top, z), new Vector3(right, bottom, z) });
                uv.AddRange(new[] { new Vector2(pattern, 0), new Vector2(pattern, 1),
                    new Vector2(pattern + 1, 1), new Vector2(pattern + 1, 0) });
                indices.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            foreach (Transform child in house)
            {
                if (child.name is not ("ShopPartyPier" or "ShopCentralPier" or "ShopPlinth")) continue;
                var p = child.localPosition;
                var s = child.localScale;
                Patch(p.x - s.x / 2f, p.x + s.x / 2f, .04f, Mathf.Min(.93f, p.y + s.y / 2f),
                    p.z - s.z / 2f - .004f, 0);
            }
            var downpipe = house.Find("Downpipe");
            if (downpipe != null)
            {
                float x = downpipe.localPosition.x;
                Patch(x - .23f, x + .18f, .18f, 2.84f, wall - .174f, 2);
            }
            AssignMesh(craft, "RunoffAndDamp", damp, vertices, uv, indices);
        }

        static void AssignMesh(Transform craft, string name, Material material, List<Vector3> vertices,
                               List<Vector2> uv, List<int> indices, List<Vector3> normals = null, string meshKey = null)
        {
            string key = meshKey ?? craft.name.Substring(FacadePrefix.Length);
            string path = $"{MeshDir}R13_{key}_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = $"{key}_{name}" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            if (normals != null)
            {
                mesh.SetNormals(normals);
                mesh.RecalculateTangents();
            }
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(craft, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (normals == null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material Finish(string name, string id, Color tint, float smoothness)
        {
            string path = $"{Textures}{id}/{id}";
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_diff_1k.jpg");
            string normalPath = path + "_nor_gl_1k.jpg";
            if (AssetImporter.GetAtPath(normalPath) is not TextureImporter importer || color == null)
                throw new System.IO.FileNotFoundException($"缺少已登记的立面贴图 {id}");
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var m = GetMaterial(name, "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", color);
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_BumpScale", .68f);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        static Color Tint(string paletteHex, float multiplier)
        {
            ColorUtility.TryParseHtmlString(paletteHex, out var color);
            color *= multiplier;
            color.a = 1;
            return color;
        }

        static Material GetMaterial(string name, string shaderName)
        {
            string path = $"{MaterialDir}P1_Night_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"缺少 {shaderName}");
            m = new Material(shader) { name = $"P1_Night_{name}" };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
