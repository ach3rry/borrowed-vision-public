using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD.Editor
{
    public static class ResidenceFixtureBake
    {
        const string PrefabPath = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";
        const string Foley = "Assets/MVD/Audio/Immersive/";

        [MenuItem("Tools/Group 9/住宅/更新室内分区灯光")]
        public static void UpdateLighting()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var home = root.GetComponent<RepairmanResidence>();
                var lights = root.GetComponentsInChildren<Light>(true);
                Light Tune(string name, float intensity, float range, Color color)
                {
                    var light = lights.Single(item => item.name == name);
                    light.intensity = intensity;
                    light.range = range;
                    light.color = color;
                    return light;
                }

                Tune("Workshop pendant", 1.65f, 4.05f, new Color32(255, 230, 205, 255));
                Tune("Bedroom pendant", 1.16f, 3.25f, new Color32(255, 224, 192, 255));
                Tune("Heavy station sconce", 1.18f, 3.65f, new Color32(255, 206, 160, 255));
                Tune("Bedside oil lamp", .39f, 1.65f, Color.white);
                Tune("Desk oil lamp", .39f, 1.65f, Color.white);

                var taskLight = Tune("Switched workbench lamp", 3.15f, 2.05f, new Color32(255, 223, 178, 255));
                taskLight.spotAngle = 72f;
                taskLight.innerSpotAngle = 42f;
                taskLight.transform.localRotation = new Quaternion(.000724044f, .99346256f, -.006310762f, .11398158f);

                // 冷光沿实际窗口进入，窗框和帘布可以遮挡它。
                var windowView = home.WindowView;
                var frames = root.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(part => part.name == "WS1_Frame" || part.name == "WN1_Frame" || part.name == "WW1_Frame");
                var window = frames.OrderBy(part => Vector3.Angle(windowView.forward,
                    part.bounds.center - windowView.position)).First();
                var pane = window.bounds.center;
                var inward = Vector3.ProjectOnPlane(windowView.position - pane, root.transform.up);
                var forward = root.transform.forward;
                var side = root.transform.right;
                inward = window.bounds.size.x > window.bounds.size.z
                    ? forward * Mathf.Sign(Vector3.Dot(inward, forward))
                    : side * Mathf.Sign(Vector3.Dot(inward, side));
                const string windowLightName = "Workshop window cool light";
                var cool = lights.SingleOrDefault(light => light.name == windowLightName);
                if (!cool)
                {
                    cool = new GameObject(windowLightName).AddComponent<Light>();
                    cool.transform.SetParent(root.transform, false);
                }
                cool.type = LightType.Spot;
                cool.lightmapBakeType = LightmapBakeType.Realtime;
                cool.color = new Color32(169, 198, 232, 255);
                cool.intensity = .72f;
                cool.range = 3.9f;
                cool.spotAngle = 54f;
                cool.innerSpotAngle = 34f;
                cool.shadows = LightShadows.Soft;
                cool.shadowStrength = .63f;
                cool.shadowNearPlane = .05f;
                cool.GetUniversalAdditionalLightData();
                var tangent = Vector3.Cross(root.transform.up, inward);
                cool.transform.position = pane - inward * .70f + root.transform.up * .34f + tangent * .29f;
                cool.transform.LookAt(pane + inward * 1.10f - root.transform.up * .62f - tangent * .22f);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) throw new InvalidOperationException("住宅灯光保存失败。");
                Debug.Log("[Residence] Interior lighting saved: " + window.name);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("Tools/Group 9/住宅/更新家具存档与空间音效")]
        public static void Run()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!source) throw new InvalidOperationException("找不到正式住宅预制体。");
            var ids = Parts(source).Select(part =>
            {
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(part, out _, out long id))
                    throw new InvalidOperationException("无法为家具建立稳定编号：" + part.name);
                return "residence.fixture." + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }).ToArray();
            var wood = Load<AudioClip>(Foley + "Door.wav");
            var toggle = Load<AudioClip>(Foley + "Switch.wav");
            var latch = Load<AudioClip>("Assets/MVD/Audio/AlphaFoley/TerminalLatch.wav");
            var fabric = Load<AudioClip>(Foley + "Page.wav");
            var bus = Load<AudioMixer>(Foley + "TownSoundscape.mixer").FindMatchingGroups("Interaction").FirstOrDefault();
            if (!bus) throw new InvalidOperationException("找不到家具音效总线。");

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var parts = Parts(root);
                if (parts.Length != ids.Length || ids.Distinct().Count() != ids.Length)
                    throw new InvalidOperationException("家具编号与组件不一致。");
                var home = root.GetComponent<RepairmanResidence>();
                home.FixtureAudio = bus;
                home.Fixtures = parts.Select((part, index) => new RepairmanResidence.FixtureSlot
                {
                    Id = ids[index],
                    Part = part,
                    Sound = part switch
                    {
                        LabLamp => toggle,
                        LabCurtain curtain => curtain.GetComponent<AudioSource>() ? null : fabric,
                        ResidenceFixture fixture when fixture.Lamp => toggle,
                        ResidenceFixture fixture when fixture.LocalOffset.y != 0f => latch,
                        _ => wood
                    }
                }).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) throw new InvalidOperationException("家具接线保存失败。");
                Debug.Log("[Residence] Furniture bindings saved: " + parts.Length);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Behaviour[] Parts(GameObject root) => root.GetComponentsInChildren<Behaviour>(true)
            .Where(part => part is ResidenceFixture || part is LabCurtain || part is LabLamp).ToArray();

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset ? asset : throw new InvalidOperationException("缺少住宅音频资源：" + path);
        }
    }
}
