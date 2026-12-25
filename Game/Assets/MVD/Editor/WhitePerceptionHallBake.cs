using System;
using System.Collections.Generic;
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
    public static class WhitePerceptionHallBake
    {
        const string Folder = "Assets/MVD/Experiments/WhitePerception/";
        const string SampleScene = Folder + "WhitePerceptionHall.unity";
        const string Poly = "Assets/Art/RainyTown/Textures/";

        [MenuItem("Tools/Group 9/Assets/Build White Perception Hall")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var model = Load<GameObject>(Folder + "PerceptionHall.fbx");
            var root = new GameObject("White Perception Hall");
            var mesh = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            mesh.name = "Architecture";
            Transform arrival = Marker(mesh, "Arrive");
            Transform terminus = Marker(mesh, "FarOpening");
            Vector3 arrivalPoint = arrival.position;
            Vector3 hallAxis = Vector3.ProjectOnPlane(terminus.position - arrivalPoint, Vector3.up);
            float hallLength = hallAxis.magnitude;
            var forward = hallAxis.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 Point(float x, float y, float depth) => arrivalPoint + side * x + Vector3.up * (y - .04f) + forward * depth;
            var materials = Palette();
            var surfaces = mesh.GetComponentsInChildren<MeshRenderer>();
            var apparatus = Marker(mesh, "Apparatus");
            var revealed = Marker(mesh, "Revealed");
            foreach (var surface in surfaces)
            {
                surface.sharedMaterials = surface.sharedMaterials.Select(source => materials[source.name]).ToArray();
                if (surface.transform.IsChildOf(apparatus) || surface.transform.IsChildOf(revealed))
                    surface.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
            }

            var zone = new GameObject("Walkable envelope").transform;
            zone.SetParent(root.transform, false);
            zone.SetPositionAndRotation(arrival.position, Quaternion.LookRotation(forward));
            Collider(zone, "Level floor", new Vector3(0, -.14f, 8.18f), new Vector3(6.75f, .19f, 16.55f));
            Collider(zone, "West wall", new Vector3(-3.25f, 1.46f, 8.18f), new Vector3(.36f, 3.06f, 16.55f));
            Collider(zone, "East wall", new Vector3(3.25f, 1.46f, 8.18f), new Vector3(.36f, 3.06f, 16.55f));
            Collider(zone, "Arrival boundary", new Vector3(0, 1.45f, -.23f), new Vector3(6.75f, 3.08f, .18f));
            Collider(zone, "End sill", new Vector3(0, 1.46f, 16.50f), new Vector3(6.75f, 3.06f, .18f));

            var lights = new[]
            {
                PointLight(root.transform, "Arrival fixture", Point(-1.35f, 2.18f, 2.7f), "#F0BB79", 7.4f, new Vector3(5.65f, 2.6f, 1.50f)),
                PointLight(root.transform, "Vault bounce", Point(-1.1f, 2.85f, 8.7f), "#ACB8C9", 11.0f, new Vector3(1.25f, 2.70f, 2.65f)),
                PointLight(root.transform, "Opening return", Point(0f, 2.45f, 17.64f), "#F2C99C", 5.0f, new Vector3(2.15f, 3.8f, 5.3f)),
                Spot(root.transform, "Near slit light", Marker(mesh, "NearSlit").position, Point(-1.9f, .18f, 8.42f),
                    "#C9DBED", 10f, 42f, new Vector3(3.2f, 5.9f, 7.4f)),
                Spot(root.transform, "Far slit light", Marker(mesh, "FarSlit").position, Point(-1.9f, .10f, 15.0f),
                    "#F6DDAC", 10f, 42f, new Vector3(1.35f, 2.65f, 8.2f)),
                Spot(root.transform, "Rib raking light", Point(-2.10f, 1.56f, 4.1f), Point(1.3f, 4.65f, 7.5f),
                    "#BAC5D4", 11f, 67f, new Vector3(2.85f, 5.9f, 6f)),
                PointLight(root.transform, "Revealed contour fill", Point(.35f, 2.05f, 13.1f), "#C4C8BD", 4.6f, new Vector3(.55f, 1.3f, 3.8f))
            };
            var beam = MaterialAt("Shaft", "Group9/Perception/HallShaft");
            beam.SetColor("_Tint", Hex("#E5D5B1"));
            EditorUtility.SetDirty(beam);
            var shafts = new[]
            {
                MakeShaft(root.transform, "NearShaft", Marker(mesh, "NearSlit").position, Point(-2.28f, .23f, 8.35f), beam),
                MakeShaft(root.transform, "FarShaft", Marker(mesh, "FarSlit").position, Point(-2.35f, .29f, 14.87f), beam),
                MakeShaft(root.transform, "OpeningShaft", terminus.position, Point(-.10f, .43f, 10.0f), beam)
            };
            root.AddComponent<WhitePerceptionHall>().Configure(arrival, terminus, surfaces, shafts, lights);
            const string prefabPath = Folder + "WhitePerceptionHall.prefab";
            if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath) == null) throw new IOException(prefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();

            var hall = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(prefabPath));
            var rig = hall.GetComponent<WhitePerceptionHall>();
            rig.SetImmediate(WhitePerceptionHall.Mode.Everyday);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#747E8B");
            RenderSettings.ambientEquatorColor = Hex("#67707A");
            RenderSettings.ambientGroundColor = Hex("#535354");
            RenderSettings.ambientIntensity = .83f;
            RenderSettings.skybox = null;

            Transform hero = Marker(hall, "HeroView");
            Transform detail = Marker(hall, "DetailView");
            Vector3 heroLook = Point(.22f, 2.08f, 13.6f);
            Vector3 detailLook = Point(-.15f, 2.95f, 15.08f);
            var player = new GameObject("Walk the hall");
            player.transform.SetPositionAndRotation(hero.position - Vector3.up * 1.58f,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(heroLook - hero.position, Vector3.up)));
            var body = player.AddComponent<CharacterController>();
            body.radius = .26f;
            body.height = 1.73f;
            body.center = new Vector3(0, .87f, 0);
            body.minMoveDistance = 0;
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.gameObject.tag = "MainCamera";
            camera.transform.SetParent(player.transform);
            camera.transform.position = hero.position;
            camera.transform.LookAt(heroLook);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Hex("#202936");
            camera.fieldOfView = 59;
            camera.nearClipPlane = .055f;
            camera.farClipPlane = 60f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var preview = player.AddComponent<WhitePerceptionPreview>();
            preview.Hall = rig;
            preview.View = camera;
            if (!EditorSceneManager.SaveScene(scene, SampleScene)) throw new IOException(SampleScene);

            var testView = new GameObject("Comparison Camera").AddComponent<Camera>();
            testView.CopyFrom(camera);
            testView.enabled = false;
            testView.aspect = 16f / 9f;
            testView.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            foreach (WhitePerceptionHall.Mode mode in Enum.GetValues(typeof(WhitePerceptionHall.Mode)))
            {
                rig.SetImmediate(mode);
                testView.transform.SetPositionAndRotation(hero.position, Quaternion.LookRotation(heroLook - hero.position));
                Capture(testView, $"{(int)mode + 1:00}-{mode}.png");
                if (mode != WhitePerceptionHall.Mode.Revelation) continue;
                testView.transform.SetPositionAndRotation(detail.position, Quaternion.LookRotation(detailLook - detail.position));
                Capture(testView, "04-RevelationDetail.png");
            }
            Object.DestroyImmediate(testView.gameObject);
            rig.SetImmediate(WhitePerceptionHall.Mode.Everyday);
            Debug.Log($"[WhitePerceptionHall] Finished. {surfaces.Length} geometry renderers, hall axis {forward}, " +
                      $"length {hallLength:F2} m.");
        }

        static Dictionary<string, Material> Palette()
        {
            var masonry = Poly + "old_stone_wall_02/old_stone_wall_02_";
            var plaster = Poly + "painted_plaster_wall/painted_plaster_wall_";
            return new Dictionary<string, Material>
            {
                ["HallMasonry"] = Surface("Masonry", "#817B6F", "#BFB9AC", "#D2C9BA", masonry, .71f, .62f),
                ["HallDressedStone"] = Surface("DressedStone", "#9A8E7C", "#E0D7C9", "#EADDCC", plaster, .46f, .38f),
                ["HallPlaster"] = Surface("Plaster", "#727772", "#D1D5D4", "#E1DFD7", plaster, .68f, .46f),
                ["HallBronze"] = Surface("Bronze", "#4E4D44", "#ADA99B", "#BCAD94", null, 0, 0, .53f, .64f, 1),
                ["HallCeramic"] = Surface("Ceramic", "#B5AA8A", "#E3E0D8", "#D9C8A6", null, 0, 0, .39f, 0, 1),
                ["HallRevealed"] = Surface("Revealed", "#B59D76", "#D6CDB4", "#DEC29B", null, 0, 0, .36f, 0, 2),
                ["HallFloor0"] = Surface("Floor0", "#665D52", "#B5B3AF", "#B6ACA0", plaster, .58f, .43f, .27f),
                ["HallFloor1"] = Surface("Floor1", "#6D665E", "#BDBBB7", "#BFB3A8", plaster, .63f, .43f, .23f),
                ["HallFloor2"] = Surface("Floor2", "#756A5D", "#C2B9AE", "#C9B9A6", plaster, .61f, .43f, .26f)
            };
        }

        static Material Surface(string name, string normal, string white, string sacred, string textures,
            float weight, float bump, float smoothness = .20f, float metal = 0f, float role = 0f)
        {
            var material = MaterialAt(name, "Group9/Perception/HallSurface");
            material.SetColor("_BaseColor", Hex(normal));
            material.SetColor("_ChalkColor", Hex(white));
            material.SetColor("_SacredColor", Hex(sacred));
            material.SetFloat("_TextureWeight", weight);
            material.SetFloat("_BumpStrength", bump);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Role", role);
            if (textures != null)
            {
                material.SetTexture("_BaseMap", Load<Texture2D>(textures + "diff_2k.png"));
                material.SetTexture("_BumpMap", Load<Texture2D>(textures + "nor_gl_2k.png"));
                material.SetTextureScale("_BaseMap", Vector2.one * .67f);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material MaterialAt(string name, string shaderName)
        {
            string path = Folder + name + ".mat";
            var shader = Shader.Find(shaderName) ?? throw new InvalidOperationException(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static WhitePerceptionHall.HallLight PointLight(Transform parent, string name, Vector3 position,
            string color, float range, Vector3 powers)
        {
            var source = new GameObject(name).AddComponent<Light>();
            source.transform.SetParent(parent);
            source.transform.position = position;
            source.type = LightType.Point;
            source.range = range;
            source.color = Hex(color);
            source.intensity = powers.x;
            return new WhitePerceptionHall.HallLight { Source = source, Power = powers };
        }

        static WhitePerceptionHall.HallLight Spot(Transform parent, string name, Vector3 origin, Vector3 destination,
            string color, float range, float angle, Vector3 powers)
        {
            var result = PointLight(parent, name, origin, color, range, powers);
            var source = result.Source;
            source.type = LightType.Spot;
            source.transform.LookAt(destination);
            source.spotAngle = angle;
            source.innerSpotAngle = angle * .48f;
            source.shadows = LightShadows.Soft;
            source.shadowStrength = .79f;
            source.shadowBias = .12f;
            source.shadowNormalBias = .3f;
            return result;
        }

        static Renderer MakeShaft(Transform root, string name, Vector3 from, Vector3 to, Material material)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root, false);
            Vector3 tangent = (to - from).normalized;
            Vector3 horizontal = Vector3.Cross(tangent, Vector3.up).normalized;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int slice = 0; slice < 3; slice++)
            {
                Vector3 cross = Quaternion.AngleAxis(slice * 60, tangent) * horizontal;
                int offset = vertices.Count;
                vertices.Add(root.InverseTransformPoint(from - cross * .19f));
                vertices.Add(root.InverseTransformPoint(from + cross * .19f));
                vertices.Add(root.InverseTransformPoint(to + cross * .93f));
                vertices.Add(root.InverseTransformPoint(to - cross * .93f));
                uvs.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                triangles.AddRange(new[] { offset, offset + 1, offset + 2, offset, offset + 2, offset + 3 });
            }
            var candidate = new Mesh { name = name };
            candidate.SetVertices(vertices);
            candidate.SetUVs(0, uvs);
            candidate.SetTriangles(triangles, 0);
            candidate.RecalculateBounds();
            string path = Folder + name + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(candidate, path);
                saved = candidate;
            }
            else
            {
                EditorUtility.CopySerialized(candidate, saved);
                Object.DestroyImmediate(candidate);
            }
            obj.AddComponent<MeshFilter>().sharedMesh = saved;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
            return renderer;
        }

        static void Collider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = center;
            obj.AddComponent<BoxCollider>().size = size;
        }

        static Transform Marker(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(child => child.name == name);

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException(path);

        static Color Hex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var color)) throw new ArgumentException(hex);
            return color;
        }

        static void Capture(Camera view, string file)
        {
            string folder = Path.Combine(Application.dataPath, "../Logs/VisualAudit/WhitePerception");
            Directory.CreateDirectory(folder);
            var previous = RenderTexture.active;
            var target = new RenderTexture(1600, 900, 24);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                view.targetTexture = target;
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, file), image.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
