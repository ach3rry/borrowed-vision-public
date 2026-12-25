using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 酒馆固定机位出图（T1002/T1016 的证据）：若干视线机位加一张俯视平面图，另有每个 prefab 正反两面的图鉴。
    /// 机位用厅内局部坐标写（原点在前左内角，X 右、Z 深），经厅壳变换到世界，壳体挪位后不用改数。
    /// 机位表可以从 Assets 外面覆盖：Game/Logs/DevPacks/tools/tavern_views.csv，列与默认表相同，
    /// 调机位不用改代码重编译。俯视图的相机贴着顶板下沿、只看 3 m 深，免得拍到地下室上面的楼层。
    /// </summary>
    public static class TavernCapture
    {
        const int Width = 1600, Height = 900;
        const string PrefabFolder = "Assets/Art/Props/Tavern/Prefabs";
        const string ViewsOverride = "../Logs/DevPacks/tools/tavern_views.csv";

        struct View
        {
            public string name;
            public Vector3 eye, look;
            public float fov;
            public bool plan;
        }

        [MenuItem("Tools/Group 9/Tavern/Capture Tavern Views")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar") ?? GameObject.Find("P0_BasementBar");
            if (hall == null) throw new InvalidOperationException("LayoutB 缺 P0_BasementBar。");
            var floor = hall.GetComponentsInChildren<Renderer>()
                .Where(r => r.name.Equals("Floor", StringComparison.OrdinalIgnoreCase)).Select(r => r.bounds).First();
            var hallT = hall.transform;
            var unit = hallT.lossyScale;
            var localOrigin = hallT.InverseTransformPoint(new Vector3(floor.min.x, floor.max.y, floor.min.z));
            Vector3 L(float x, float y, float z) => hallT.TransformPoint(localOrigin + new Vector3(x / Mathf.Max(.01f, unit.x), y / Mathf.Max(.01f, unit.y), z / Mathf.Max(.01f, unit.z)));

            var views = LoadViews(Path.GetFullPath(Path.Combine(Application.dataPath, ViewsOverride)), L) ?? DefaultViews(L);
            var camera = new GameObject("Tavern capture").AddComponent<Camera>();
            camera.nearClipPlane = .03f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            // A12：截图相机必须继承实际玩家相机的可见设置，而不是只开一个后处理。
            var playerView = Object.FindAnyObjectByType<FirstPersonController>()?.View;
            if (playerView)
            {
                camera.clearFlags = playerView.clearFlags;
                camera.cullingMask = playerView.cullingMask;
                camera.allowHDR = playerView.allowHDR;
                camera.allowMSAA = playerView.allowMSAA;
                camera.depthTextureMode = playerView.depthTextureMode;
                var source = playerView.GetUniversalAdditionalCameraData();
                var destination = camera.GetUniversalAdditionalCameraData();
                destination.renderPostProcessing = source.renderPostProcessing;
                destination.antialiasing = source.antialiasing;
                destination.antialiasingQuality = source.antialiasingQuality;
                destination.renderShadows = source.renderShadows;
                destination.requiresDepthTexture = source.requiresDepthTexture;
                destination.requiresColorTexture = source.requiresColorTexture;
                destination.volumeLayerMask = source.volumeLayerMask;
                destination.volumeTrigger = source.volumeTrigger;
            }
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/TavernCapture"));
            Directory.CreateDirectory(folder);
            var actual = camera.GetUniversalAdditionalCameraData();
            File.WriteAllText(Path.Combine(folder, "effective-settings.txt"),
                $"player={(playerView ? playerView.name : "none")} hdr={camera.allowHDR} msaa={camera.allowMSAA} " +
                $"clear={camera.clearFlags} cull={camera.cullingMask} post={actual.renderPostProcessing} " +
                $"aa={actual.antialiasing} aaQuality={actual.antialiasingQuality} shadows={actual.renderShadows} " +
                $"depth={actual.requiresDepthTexture} color={actual.requiresColorTexture} volumeMask={actual.volumeLayerMask}");
            var target = new RenderTexture(Width, Height, 24);
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            // 俯视图要看得清地面上摆了什么：顶板、顶侧板和梁先隐掉，出完图再恢复。
            var roof = hall.GetComponentsInChildren<Renderer>()
                .Where(r => r.name.StartsWith("Ceiling") || r.name.EndsWith("Beam") || r.name == "CrossGirder").ToArray();
            foreach (var view in views)
            {
                foreach (var r in roof) r.enabled = !view.plan;
                camera.fieldOfView = view.plan ? 60f : view.fov;
                camera.orthographic = view.plan;
                // 俯视：近裁剪面贴着相机，远裁剪面只到地面以下一点，顶板上面的楼层不在视锥里。
                camera.nearClipPlane = view.plan ? .02f : .03f;
                camera.farClipPlane = view.plan ? 3f : 1000f;
                if (view.plan) camera.orthographicSize = view.fov;
                camera.transform.position = view.eye;
                camera.transform.rotation = Quaternion.LookRotation(view.look - view.eye, view.plan ? Vector3.forward : Vector3.up);
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, view.name + ".png"), image.EncodeToPNG());
            }
            foreach (var r in roof) r.enabled = true;
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(camera.gameObject);
            EditorSceneManager.CloseScene(scene, true);
            Debug.Log("[TavernCapture] CAPTURED " + views.Length + " views " + folder);
        }

        static View[] DefaultViews(Func<float, float, float, Vector3> L)
        {
            View V(string name, float ex, float ey, float ez, float tx, float ty, float tz, float fov = 62f, bool plan = false) =>
                new View { name = name, eye = L(ex, ey, ez), look = L(tx, ty, tz), fov = fov, plan = plan };
            return new[]
            {
                V("01-entry", 6f, 1.6f, 1.45f, 8.8f, 1.0f, 4.4f),
                V("02-hall-wide", 11.2f, 1.7f, 8.4f, 2.5f, 1.0f, 2.5f),
                V("03-bar-front", 6.4f, 1.6f, 5.0f, 10.0f, 1.0f, 3.9f),
                V("04-bar-inside", 9.9f, 1.6f, 2.4f, 11.6f, 1.2f, 4.9f),
                V("05-booths", 4.9f, 1.6f, 4.3f, .6f, 1.0f, 4.6f),
                V("06-tables", 7.3f, 1.6f, 3.3f, 4.2f, .9f, 6.2f),
                V("07-piano", 8.5f, 1.5f, 5.4f, 8.5f, 1.0f, 8.4f),
                V("08-from-bar-to-entry", 10.9f, 1.6f, 5.6f, 6.2f, 1.1f, 1.0f),
                V("09-top-down", 6f, 2.66f, 4.5f, 6f, 0f, 4.5f, 4.8f, true),
                V("10-hall-north", 6.3f, 1.6f, 2.2f, 5.5f, 1.0f, 7.5f),
                V("11-bar-from-north", 9.6f, 1.6f, 7.2f, 9.6f, 1.0f, 3.6f),
                V("22-from-entry-wide", 6f, 1.60f, 2.80f, 6.85f, 1.15f, 6.35f, 70f),
            };
        }

        /// <summary>机位覆盖表：name,ex,ey,ez,tx,ty,tz,fov[,o]。最后一列写 o 是俯视图，fov 列改读作正交半高。</summary>
        static View[] LoadViews(string path, Func<float, float, float, Vector3> L)
        {
            if (!File.Exists(path)) return null;
            var rows = new List<View>();
            foreach (var line in File.ReadAllLines(path))
            {
                var f = line.Split(',');
                if (f.Length < 8 || f[0].TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
                float N(string field) => float.Parse(field.Trim(), CultureInfo.InvariantCulture);
                rows.Add(new View
                {
                    name = f[0].Trim(), eye = L(N(f[1]), N(f[2]), N(f[3])), look = L(N(f[4]), N(f[5]), N(f[6])), fov = N(f[7]),
                    plan = f.Length > 8 && f[8].Trim() == "o",
                });
            }
            return rows.Count == 0 ? null : rows.ToArray();
        }

        /// <summary>
        /// 图鉴：酒馆目录下每个 prefab 出正反两张三分之四视图，拼成联络表。
        /// 红条指向 prefab 的 +Z，蓝条指向 +X；A 图从 +X +Z 看，B 图从 -X -Z 看。用来核朝向和真实尺寸，不靠猜。
        /// </summary>
        [MenuItem("Tools/Group 9/Tavern/Capture Prefab Catalogue")]
        public static void Catalogue()
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/TavernCapture/Catalogue"));
            Directory.CreateDirectory(folder);
            foreach (var stale in Directory.GetFiles(folder, "*.png")) File.Delete(stale);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.5f, .5f, .52f);
            RenderSettings.fog = false;
            var sun = new GameObject("Catalogue sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.GetComponent<Renderer>().sharedMaterial = Flat("CatalogueGround", new Color(.42f, .44f, .47f));
            var front = Marker("CatalogueFront", new Color(.9f, .1f, .08f));
            var right = Marker("CatalogueRight", new Color(.1f, .3f, .95f));

            const int pairs = 3, rows = 4, cellW = 400, cellH = 300;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var label = new GameObject("Catalogue label").AddComponent<TextMesh>();
            label.font = font;
            label.fontSize = 100;
            label.characterSize = .0024f;
            label.anchor = TextAnchor.LowerLeft;
            label.color = Color.black;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            var camera = new GameObject("Catalogue camera").AddComponent<Camera>();
            camera.fieldOfView = 40f;
            camera.nearClipPlane = .01f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.8f, .82f, .85f);
            var cell = new RenderTexture(cellW, cellH, 24);
            camera.targetTexture = cell;
            camera.ResetAspect();
            var sheet = new Texture2D(pairs * 2 * cellW, rows * cellH, TextureFormat.RGB24, false);
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            int page = 0;
            for (int index = 0; index <= paths.Length; index++)
            {
                if (index == paths.Length || index % (pairs * rows) == 0 && index > 0)
                {
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(folder, "catalogue-" + (++page).ToString("00") + ".png"), sheet.EncodeToPNG());
                    if (index == paths.Length) break;
                }
                var path = paths[index];
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var bounds = World(instance);
                instance.transform.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                bounds = World(instance);
                float r = Mathf.Max(.05f, bounds.extents.magnitude);
                front.transform.position = new Vector3(0f, .012f, bounds.extents.z + .3f * r);
                front.transform.localScale = new Vector3(.05f * r, .01f, .6f * r);
                right.transform.position = new Vector3(bounds.extents.x + .3f * r, .012f, 0f);
                right.transform.localScale = new Vector3(.6f * r, .01f, .05f * r);
                for (int side = 0; side < 2; side++)
                {
                    var direction = side == 0 ? new Vector3(1f, .7f, 1.3f) : new Vector3(-1f, .7f, -1.3f);
                    camera.transform.position = bounds.center + direction.normalized * (r / Mathf.Sin(20f * Mathf.Deg2Rad) * 1.06f);
                    camera.transform.LookAt(bounds.center);
                    string title = Path.GetFileNameWithoutExtension(path).Replace("3dassets_", "") + "   " + (side == 0 ? "A from +X+Z" : "B from -X-Z")
                        + string.Format("   {0:F2} x {1:F2} x {2:F2} m", bounds.size.x, bounds.size.y, bounds.size.z);
                    label.text = title;
                    // 标签贴在相机左下角、离相机 0.5 m：视野高 2·tan20°·0.5，留边后起笔。
                    const float span = .364f;
                    label.transform.position = camera.transform.position + camera.transform.rotation * new Vector3(-span * .66f * .94f, -span * .47f, .5f);
                    label.transform.rotation = camera.transform.rotation;
                    camera.Render();
                    RenderTexture.active = cell;
                    int slot = index % (pairs * rows);
                    int pair = slot % pairs, row = slot / pairs;
                    sheet.ReadPixels(new Rect(0, 0, cellW, cellH), (pair * 2 + side) * cellW, (rows - 1 - row) * cellH);
                    RenderTexture.active = null;
                }
                Object.DestroyImmediate(instance);
                Debug.Log("[Catalogue] " + Path.GetFileNameWithoutExtension(path) + " " + bounds.size.x.ToString("F3") + " x "
                    + bounds.size.y.ToString("F3") + " x " + bounds.size.z.ToString("F3"));
            }
            Object.DestroyImmediate(camera.gameObject);
            cell.Release();
            Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(label.gameObject);
            Debug.Log("[TavernCapture] CATALOGUE " + paths.Length + " prefabs, " + page + " sheets " + folder);
        }

        /// <summary>
        /// 每个 prefab 的正交三视图（俯视、南视、东视），一张图一个文件，红条 = +Z、蓝条 = +X。
        /// 俯视图里头朝红条的方向就是 prefab 的本地 +Z。斜视图容易看反，朝向以此为准。
        /// </summary>
        [MenuItem("Tools/Group 9/Tavern/Capture Prefab Orthos")]
        public static void Ortho()
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/TavernCapture/Catalogue/Ortho"));
            Directory.CreateDirectory(folder);
            foreach (var stale in Directory.GetFiles(folder, "*.png")) File.Delete(stale);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;
            RenderSettings.fog = false;
            var sun = new GameObject("Ortho sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 从正上方照，三视图都没有死黑面
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.GetComponent<Renderer>().sharedMaterial = Flat("OrthoGround", new Color(.5f, .52f, .55f));
            var front = Marker("OrthoFront", new Color(.9f, .1f, .08f));
            var right = Marker("OrthoRight", new Color(.1f, .3f, .95f));
            var camera = new GameObject("Ortho camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.82f, .84f, .87f);
            const int size = 512;
            var target = new RenderTexture(size, size, 24);
            camera.targetTexture = target;
            var image = new Texture2D(size, size, TextureFormat.RGB24, false);
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            int done = 0;
            foreach (var path in paths)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var bounds = World(instance);
                instance.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                bounds = World(instance);
                float r = Mathf.Max(.05f, bounds.extents.magnitude);
                front.transform.position = new Vector3(0f, .012f, bounds.extents.z + .22f * r);
                front.transform.localScale = new Vector3(.04f * r, .01f, .5f * r);
                right.transform.position = new Vector3(bounds.extents.x + .22f * r, .012f, 0f);
                right.transform.localScale = new Vector3(.5f * r, .01f, .04f * r);
                // 视野包住物件和两根方向条（含物件在铅垂方向的最大跨度）。
                float span = Mathf.Max(r * 2f, bounds.size.y) * .62f;
                camera.orthographicSize = span;
                foreach (var (suffix, eye, look, up) in new[]
                {
                    ("top", new Vector3(0f, bounds.max.y + 5f, 0f), Vector3.zero, Vector3.forward),
                    ("south", new Vector3(0f, bounds.center.y, -5f), new Vector3(0f, bounds.center.y, 0f), Vector3.up),
                    ("east", new Vector3(5f, bounds.center.y, 0f), new Vector3(0f, bounds.center.y, 0f), Vector3.up),
                })
                {
                    camera.transform.position = eye;
                    camera.transform.rotation = Quaternion.LookRotation(look - eye, up);
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    image.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(folder, Path.GetFileNameWithoutExtension(path) + "-" + suffix + ".png"), image.EncodeToPNG());
                }
                Debug.Log("[Ortho] " + Path.GetFileNameWithoutExtension(path) + " " + bounds.size.x.ToString("F3") + " x "
                    + bounds.size.y.ToString("F3") + " x " + bounds.size.z.ToString("F3"));
                Object.DestroyImmediate(instance);
                done++;
            }
            Object.DestroyImmediate(camera.gameObject);
            target.Release();
            Object.DestroyImmediate(image);
            Debug.Log("[TavernCapture] ORTHOS " + done + " prefabs x 3 views " + folder);
        }

        static Bounds World(GameObject go)
        {
            var bounds = default(Bounds);
            bool first = true;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        static GameObject Marker(string name, Color colour)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.GetComponent<Renderer>().sharedMaterial = Flat(name, colour);
            return cube;
        }

        static Material Flat(string name, Color colour)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = colour };
            material.SetFloat("_Smoothness", .1f);
            return material;
        }
    }
}
