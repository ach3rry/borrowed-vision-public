using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Group9.MVD;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UObject = UnityEngine.Object;

public static partial class ResidenceArtAudit
{
    static void ReadEnvironment(Export e, GameObject[] roots, Camera camera, RepairmanResidence home)
    {
        AddSetting(camera, "player-camera", "scene");
        AddSetting(camera.GetUniversalAdditionalCameraData(), "player-camera-urp", "scene");
        var ambient = new Row { id = "scene-render-settings", name = "RenderSettings", type = "Scene environment",
            scope = "town", details = $"fog={RenderSettings.fog}; mode={RenderSettings.fogMode}; density={F(RenderSettings.fogDensity)}; " +
                $"ambient={RenderSettings.ambientMode}; intensity={F(RenderSettings.ambientIntensity)}; " +
                $"reflectionMode={RenderSettings.defaultReflectionMode}; reflectionIntensity={F(RenderSettings.reflectionIntensity)}; " +
                $"reflectionResolution={RenderSettings.defaultReflectionResolution}; reflectionBounces={RenderSettings.reflectionBounces}",
            parameters = new() {
                new Parameter { name = "fogColor", value = V4(RenderSettings.fogColor) },
                new Parameter { name = "ambientSkyColor", value = V4(RenderSettings.ambientSkyColor) },
                new Parameter { name = "ambientEquatorColor", value = V4(RenderSettings.ambientEquatorColor) },
                new Parameter { name = "ambientGroundColor", value = V4(RenderSettings.ambientGroundColor) }
            },
            bindings = new[] { ReadMaterial(e, RenderSettings.skybox), RenderSettings.sun ? Identity(RenderSettings.sun) : "" } };
        e.Data.lighting.Add(ambient);
        var pipeline = GraphicsSettings.currentRenderPipeline;
        if (pipeline)
        {
            AddSetting(pipeline, "active-pipeline", "project");
            string pipelinePath = AssetDatabase.GetAssetPath(pipeline);
            foreach (var path in AssetDatabase.GetDependencies(pipelinePath, true))
            {
                var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (!renderer) continue;
                AddSetting(renderer, "renderer-" + e.Data.lighting.Count, "project");
                foreach (var feature in renderer.rendererFeatures)
                    if (feature) AddSetting(feature, "renderer-feature-" + e.Data.lighting.Count, "project");
            }
        }
        var housing = home.transform;
        foreach (var light in roots.SelectMany(root => root.GetComponentsInChildren<Light>(true)))
        {
            bool inside = light.transform.IsChildOf(housing);
            string id = "light-" + e.Data.lighting.Count.ToString("D4");
            var row = AddSetting(light, id, inside ? "residence" : "town");
            row.enabled = light.enabled;
            row.parameters = new() {
                new Parameter { name = "Intensity", value = new[] { light.intensity } },
                new Parameter { name = "Range", value = new[] { light.range } },
                new Parameter { name = "Color", value = V4(light.color) },
                new Parameter { name = "Temperature", value = new[] { light.colorTemperature }, text = light.useColorTemperature.ToString() },
                new Parameter { name = "SpotAngles", value = new[] { light.innerSpotAngle, light.spotAngle } }
            };
            row.details = light.type + "; shadows=" + light.shadows + "; bake=" + light.lightmapBakeType;
            if (light.cookie) row.bindings = new[] { ReadTexture(e, light.cookie).id };
            var extra = light.GetComponent<UniversalAdditionalLightData>();
            if (extra) AddSetting(extra, id + "-urp", row.scope);
        }
        foreach (var probe in roots.SelectMany(root => root.GetComponentsInChildren<ReflectionProbe>(true)))
        {
            var row = AddSetting(probe, "reflection-" + e.Data.lighting.Count,
                probe.transform.IsChildOf(housing) ? "residence" : "town");
            row.center = V(probe.bounds.center);
            row.size = V(probe.bounds.size);
            row.details = $"{probe.mode}; {probe.refreshMode}; blend={F(probe.blendDistance)}; boxProjection={probe.boxProjection}";
            if (probe.texture) row.bindings = new[] { ReadTexture(e, probe.texture).id };
        }
        foreach (var group in roots.SelectMany(root => root.GetComponentsInChildren<LightProbeGroup>(true)))
            AddSetting(group, "light-probe-group-" + e.Data.lighting.Count,
                group.transform.IsChildOf(housing) ? "residence" : "town");
        foreach (var volume in roots.SelectMany(root => root.GetComponentsInChildren<Volume>(true)))
        {
            var row = AddSetting(volume, "volume-" + e.Data.lighting.Count, volume.isGlobal ? "global" : "local");
            row.details = $"isGlobal={volume.isGlobal}; priority={F(volume.priority)}; weight={F(volume.weight)}; blend={F(volume.blendDistance)}";
            if (!volume.sharedProfile) continue;
            row.origin = AssetDatabase.GetAssetPath(volume.sharedProfile);
            var profile = AddSetting(volume.sharedProfile, row.id + "-profile", row.scope);
            row.bindings = new[] { profile.id };
            foreach (var component in volume.sharedProfile.components)
            {
                if (!component) continue;
                var entry = AddSetting(component, row.id + "-" + component.GetType().Name, row.scope);
                entry.enabled = component.active;
                entry.parent = profile.id;
            }
        }

        Row AddSetting(UObject item, string id, string scope)
        {
            var row = new Row { id = id, name = item.name, path = AssetDatabase.GetAssetPath(item),
                type = item.GetType().FullName, scope = scope, asset = Identity(item), enabled = true,
                settings = e.Rel("Settings", id, ".json") };
            if (item is Component c)
            {
                var transform = c.transform;
                row.path = HierarchyPath(transform, transform.root);
                row.position = V(transform.position);
                row.rotation = Q(transform.rotation);
                row.active = c.gameObject.activeInHierarchy;
            }
            AddPath(e, AssetDatabase.GetAssetPath(item));
            e.Json(row.settings, EditorJsonUtility.ToJson(item, true));
            e.Data.lighting.Add(row);
            return row;
        }
    }

    static void TakeSceneViews(Export e, AlphaMainlineFlow flow, RepairmanResidence home)
    {
        var rig = new GameObject("Art audit camera") { hideFlags = HideFlags.HideAndDontSave };
        var original = flow.Player.View;
        var camera = rig.AddComponent<Camera>();
        camera.CopyFrom(original);
        camera.enabled = false;
        camera.allowMSAA = false;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = original.GetUniversalAdditionalCameraData().renderPostProcessing;
        camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
        camera.GetUniversalAdditionalCameraData().requiresColorTexture = true;
        foreach (var particle in home.GetComponentsInChildren<ParticleSystem>())
            particle.Simulate(2.15f, false, true, false);
        try
        {
            Anchor("01-bedroom-bedside", home.BedView);
            Anchor("02-workbench", home.WorkbenchView);
            Anchor("03-phone-and-directory", home.DeskView);
            Anchor("04-washstand", home.WashView);
            Anchor("05-workbench-window", home.WindowView);
            Anchor("06-bedroom-spawn", home.Spawn, .99f * flow.Player.EyeHeight);
            var seat = home.GetComponentsInChildren<LabHearthSeat>().First(item => !item.NearFire);
            Anchor("07-hearth-from-chair", seat.Eye, 0f, 58f);
            if (seat.FireView) Anchor("08-hearth-close", seat.FireView.Eye, 0f, 52f);
            Pose("09-workbench-floor", home.WorkbenchView.position, home.WorkbenchView.rotation * Quaternion.Euler(54f, 0f, 0f), 64f);
            Pose("10-wall-and-wood-trim", home.WashView.position, home.WashView.rotation * Quaternion.Euler(-16f, 14f, 0f), 61f);
            var entryEye = home.Entry.position + Vector3.up * 1.55f;
            var hallTarget = home.WorkbenchView.position;
            Pose("11-entry-and-hall", entryEye,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(hallTarget - entryEye, Vector3.up)), 68f);
            var wardrobe = Find(home, "Panelled wardrobe");
            Close("12-wardrobe", wardrobe, home.WashView.position, 65f);
            var box = Find(home, "metal_toolbox", true);
            Close("13-toolbox", box, home.WorkbenchView.position, 47f);
        }
        finally { UObject.DestroyImmediate(rig); }

        void Anchor(string id, Transform anchor, float y = 0f, float fov = 64f)
        {
            if (!anchor) throw new InvalidOperationException("缺少审查机位 " + id);
            Pose(id, anchor.position + Vector3.up * y, anchor.rotation, fov);
        }

        void Close(string id, Transform target, Vector3 eye, float fov)
        {
            if (!target) throw new InvalidOperationException("缺少近景物件 " + id);
            Pose(id, eye, Quaternion.LookRotation(BoundsOf(target).center - eye), fov);
        }

        void Pose(string id, Vector3 position, Quaternion rotation, float fov)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
            var target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
            string file = e.Rel("SceneViews", id, ".png");
            try
            {
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                SaveImage(target, e.PathFor(file), false);
                e.Data.images.Add(new Row { id = id, type = "scene render", image = file,
                    position = V(position), rotation = Q(rotation), details = "vertical FOV " + fov });
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }

    static void TakeModelViews(Export e, AlphaMainlineFlow flow, RepairmanResidence home)
    {
        var subjects = new (string id, Transform root)[] {
            ("01-rotary-phone", flow.Phone.transform),
            ("02-toolbox", Find(home, "metal_toolbox", true)),
            ("03-armchair", Find(home, "ArmChair_01 imported")),
            ("04-washstand", Find(home, "Enamel basin and washstand")),
            ("05-wardrobe", Find(home, "Panelled wardrobe")),
            ("06-workbench", Find(home, "Precision workbench")),
            ("07-window", Find(home, "WN1 arched window")),
            ("08-bed", Find(home, "Iron bed and linen")),
            ("09-hearth", Find(home, "Hearth")),
            ("10-telephone-directory", flow.PhoneClues[3].transform)
        };
        var preview = new PreviewRenderUtility();
        var wire = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        wire.SetColor("_BaseColor", new Color(.86f, .93f, 1f));
        try
        {
            preview.camera.clearFlags = CameraClearFlags.Color;
            preview.camera.backgroundColor = new Color(.22f, .24f, .27f);
            preview.camera.fieldOfView = 34f;
            preview.camera.nearClipPlane = .01f;
            preview.camera.farClipPlane = 100f;
            preview.lights[0].intensity = 4.5f;
            preview.lights[0].transform.rotation = Quaternion.Euler(37f, -40f, 0f);
            preview.lights[1].intensity = 1.25f;
            preview.ambientColor = new Color(.42f, .45f, .50f);
            foreach (var (id, root) in subjects)
            {
                if (!root) throw new InvalidOperationException("缺少重点模型：" + id);
                var meshes = root.GetComponentsInChildren<MeshFilter>(true)
                    .Where(filter => filter.sharedMesh && filter.TryGetComponent<MeshRenderer>(out var r) && r.enabled && r.gameObject.activeInHierarchy)
                    .ToArray();
                if (meshes.Length == 0) throw new InvalidOperationException("重点模型没有可见网格：" + id);
                var bounds = BoundsOf(root);
                var center = bounds.center;
                var extent = Mathf.Max(.06f, bounds.extents.magnitude);
                Draw("front", new Vector3(.12f, .20f, 1f), false);
                Draw("oblique", new Vector3(.86f, .53f, .66f), false);
                Draw("reverse", new Vector3(-.72f, .28f, -.70f), false);
                Draw("wire", new Vector3(.86f, .53f, .66f), true);

                void Draw(string angle, Vector3 direction, bool wireframe)
                {
                    var camera = preview.camera;
                    camera.transform.SetPositionAndRotation(direction.normalized * (extent * 3.8f),
                        Quaternion.LookRotation(-direction));
                    preview.BeginPreview(new Rect(0, 0, 960, 960), GUIStyle.none);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(.22f, .24f, .27f);
                    preview.lights[0].transform.rotation = camera.transform.rotation * Quaternion.Euler(20f, -24f, 0f);
                    preview.lights[1].transform.rotation = camera.transform.rotation * Quaternion.Euler(-10f, 48f, 0f);
                    foreach (var filter in meshes)
                    {
                        var matrix = Matrix4x4.Translate(-center) * filter.transform.localToWorldMatrix;
                        var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                        for (int index = 0; index < filter.sharedMesh.subMeshCount; index++)
                        {
                            var mat = wireframe ? wire : index < materials.Length ? materials[index] : null;
                            if (mat) preview.DrawMesh(filter.sharedMesh, matrix, mat, index);
                        }
                    }
                    var previous = GL.wireframe;
                    GL.wireframe = wireframe;
                    try { preview.Render(true); }
                    finally { GL.wireframe = previous; }
                    var result = (RenderTexture)preview.EndPreview();
                    string image = e.Rel("ModelViews", id + "-" + angle, ".png");
                    SaveImage(result, e.PathFor(image), false);
                    e.Data.images.Add(new Row { id = id + "-" + angle, name = root.name,
                        type = wireframe ? "mesh wireframe" : "model material render", image = image,
                        path = HierarchyPath(root, home.transform), position = V(camera.transform.position),
                        size = V(bounds.size), rotation = Q(camera.transform.rotation) });
                }
            }
        }
        finally
        {
            preview.Cleanup();
            UObject.DestroyImmediate(wire);
        }
    }

    static Transform Find(RepairmanResidence home, string name, bool withChildren = false) =>
        home.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(node => node.name == name && (!withChildren || node.childCount > 0));

    static Bounds BoundsOf(Transform target)
    {
        var parts = target.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
        if (parts.Length == 0) throw new InvalidOperationException("无可见网格：" + target.name);
        var bounds = parts[0].bounds;
        foreach (var part in parts.Skip(1)) bounds.Encapsulate(part.bounds);
        return bounds;
    }

    static void SaveImage(RenderTexture target, string path, bool alpha)
    {
        var previous = RenderTexture.active;
        var image = new Texture2D(target.width, target.height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UObject.DestroyImmediate(image);
        }
    }
}
