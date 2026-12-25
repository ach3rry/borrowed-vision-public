using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public static partial class P1TavernInterior
    {
        const string DrinkServiceName = "Drink service";

        [UnityEditor.MenuItem("Tools/Group 9/Tavern/Apply Drink Service to LayoutB")]
        public static void RunDrinkService()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (!hall) throw new InvalidOperationException("LayoutB 缺地下酒馆。");
            var d = hall.transform.Find(InteriorRootName + "/" + DRootName);
            if (!d) throw new InvalidOperationException("正式地图缺酒馆 D 布局。");
            var bar = d.Find("BarModule");
            var taps = bar.Find("HandPullTap");
            var sink = d.Find("pub_glasswash");
            BindDrinkService(d, bar, taps, sink);
            TavernAssets.RefreshVesselGlassMaterials();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存酒馆倒酒交互。");
            Debug.Log("[TavernD] DRINK_SERVICE_SAVED");
        }

        static void BindDrinkService(Transform d, Transform bar, Transform taps, Transform sink)
        {
            if (!taps || !sink) throw new InvalidOperationException("酒馆缺少酒头或洗杯位。");
            var old = d.Find(DrinkServiceName);
            if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(DrinkServiceName).transform;
            root.SetParent(d, false);
            root.SetPositionAndRotation(bar.position, bar.rotation);

            // TP01 中央酒头朝下的管口，位置来自正式模型的顶点。
            var outlet = taps.TransformPoint(new Vector3(0f, .122f, .112f));
            var basePoint = bar.InverseTransformPoint(outlet);
            var cup = Vendor(root, bar, "innerscene_GL03", "Serving tumbler", basePoint.x, Top, basePoint.z);
            var cupBounds = FrameBounds(cup, cup.transform);
            float lip = root.InverseTransformPoint(cup.transform.TransformPoint(Vector3.up * cupBounds.max.y)).y;
            if (root.InverseTransformPoint(outlet).y < lip + .008f)
                throw new InvalidOperationException("酒头下方净高不足以放入 GL03 杯。");
            var rest = cup.transform.position;
            var tray = bar.Find("pub_pass_tray");
            var tallGlass = bar.Find(Highball);
            var coaster = FrameBounds(Part(tray.gameObject, "GEO-CorkCoaster").gameObject, bar);
            var trayBounds = FrameBounds(tray.gameObject, bar);
            var tall = FrameBounds(tallGlass.gameObject, bar).center;
            float freeSide = tall.x < trayBounds.center.x ? 1f : -1f;
            var trayPoint = new Vector3(trayBounds.center.x + freeSide * trayBounds.size.x * .20f, coaster.max.y, coaster.center.z);
            cup.transform.position += bar.TransformPoint(trayPoint) - bar.TransformPoint(new Vector3(basePoint.x, Top, basePoint.z));

            var interaction = AddTarget(root, "Central tap control", taps.TransformPoint(new Vector3(0f, .41f, .225f)),
                new Vector3(.085f, .14f, .09f));
            var station = interaction.gameObject.AddComponent<TavernPourStation>();
            station.Cup = cup.transform;
            station.CupRest = Point(root, "Cup rest", cup.transform.position);
            station.CupRest.rotation = cup.transform.rotation;
            station.CupUnderTap = Point(root, "Cup at outlet", rest);
            station.CupUnderTap.rotation = cup.transform.rotation;
            station.Spout = Point(root, "Beer outlet", outlet);
            station.CupTarget = AddTarget(cup.transform, "Pick up glass", cup.transform.TransformPoint(cupBounds.center), cupBounds.size);
            station.ReturnTarget = AddTarget(root, "Put glass down", cup.transform.TransformPoint(cupBounds.center), cupBounds.size);
            var sinkBounds = FrameBounds(sink.gameObject, root);
            var sinkPoint = root.TransformPoint(new Vector3(sinkBounds.center.x, sinkBounds.max.y - .025f, sinkBounds.center.z));
            station.DrainTarget = AddTarget(root, "Drain glass", sinkPoint, new Vector3(.30f, .055f, .26f));
            Link(station.CupTarget, "拿起酒杯", station.PickUpCup);
            Link(station.ReturnTarget, "放回酒杯", station.ReturnCup);
            Link(station.DrainTarget, "在水槽倒空酒杯", station.EmptyCup);
            station.ReturnTarget.enabled = false;
            station.DrainTarget.enabled = false;

            var beerMaterial = LiquidMaterial("T_BeerLiquid", "#B8791F", .88f, liquid: true);
            var volume = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            volume.name = "Beer and liquid surface";
            UnityEngine.Object.DestroyImmediate(volume.GetComponent<Collider>());
            volume.transform.SetParent(cup.transform, false);
            volume.GetComponent<MeshRenderer>().sharedMaterial = beerMaterial;
            volume.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            float width = Mathf.Min(cupBounds.size.x, cupBounds.size.z) * .62f;
            volume.transform.localScale = new Vector3(width, 0f, width);
            volume.transform.localPosition = new Vector3(cupBounds.center.x, cupBounds.min.y, cupBounds.center.z);
            volume.SetActive(false);
            station.Liquid = volume.transform;
            station.LiquidBottomY = cupBounds.min.y + .014f;
            station.FullLiquidHeight = cupBounds.size.y - .022f;

            var foam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            foam.name = "Beer foam";
            UnityEngine.Object.DestroyImmediate(foam.GetComponent<Collider>());
            foam.transform.SetParent(cup.transform, false);
            foam.GetComponent<MeshRenderer>().sharedMaterial = LiquidMaterial("T_BeerFoam", "#E9DCC0", .28f);
            foam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            foam.transform.localScale = new Vector3(width * .98f, 0f, width * .98f);
            foam.transform.localPosition = new Vector3(cupBounds.center.x, cupBounds.min.y, cupBounds.center.z);
            foam.SetActive(false);
            station.Foam = foam.transform;

            var meniscus = new GameObject("Beer meniscus", typeof(MeshFilter), typeof(MeshRenderer));
            meniscus.transform.SetParent(cup.transform, false);
            var meniscusFilter = meniscus.GetComponent<MeshFilter>();
            meniscusFilter.sharedMesh = MeniscusMesh();
            var meniscusRenderer = meniscus.GetComponent<MeshRenderer>();
            meniscusRenderer.sharedMaterial = LiquidMaterial("T_BeerFoam", "#E9DCC0", .28f);
            meniscusRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meniscus.SetActive(false);
            station.Meniscus = meniscusFilter;

            var stream = station.Spout.gameObject.AddComponent<LineRenderer>();
            stream.enabled = false;
            stream.sharedMaterial = beerMaterial;
            stream.shadowCastingMode = ShadowCastingMode.Off;
            stream.generateLightingData = true;
            stream.positionCount = 2;
            stream.startWidth = .005f;
            stream.endWidth = .003f;
            stream.numCapVertices = 2;
            stream.enabled = false;
            station.Stream = stream;

            var streamMaterial = LiquidMaterial("T_BeerStream", "#C98A2E", .82f, liquid: true);
            var tube = new GameObject("Beer stream tube");
            var tubeFilter = tube.AddComponent<MeshFilter>();
            var tubeRenderer = tube.AddComponent<MeshRenderer>();
            tubeRenderer.sharedMaterial = streamMaterial;
            tubeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            tube.SetActive(false);
            station.StreamTube = tubeFilter;

            const string audio = "Assets/Art/Audio/Tavern/";
            var pour = Load<AudioClip>(audio + "S09_ES06_700352_Rudmer_Rotteveel.ogg");
            var mixer = Load<AudioMixer>("Assets/MVD/Audio/Immersive/TownSoundscape.mixer");
            var group = mixer.FindMatchingGroups("Interaction").Single();
            station.PourAudio = LocalAudio(station.Spout, pour, group, true);
            station.PlaceAudio = Load<AudioClip>(audio + "S09_ES05_610391_ValentinPetiteau.ogg");
            station.DrainAudio = LocalAudio(station.DrainTarget.transform, pour, group, false);
        }

        static Mesh MeniscusMesh()
        {
            const int sides = 32;
            const float inner = .49f, outer = .54f;
            var vertices = new Vector3[sides * 2];
            var normals = new Vector3[sides * 2];
            var uvs = new Vector2[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float angle = Mathf.PI * 2f * i / sides;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i] = direction * inner;
                vertices[sides + i] = direction * outer;
                normals[i] = Vector3.up;
                normals[sides + i] = Vector3.up;
                uvs[i] = new Vector2(i / (float)sides, 0f);
                uvs[sides + i] = new Vector2(i / (float)sides, 1f);
                int next = (i + 1) % sides;
                int at = i * 6;
                triangles[at] = i;
                triangles[at + 1] = sides + i;
                triangles[at + 2] = sides + next;
                triangles[at + 3] = i;
                triangles[at + 4] = sides + next;
                triangles[at + 5] = next;
            }
            var mesh = new Mesh { name = "Beer meniscus" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material LiquidMaterial(string name, string hex, float smoothness, bool liquid = false)
        {
            const string folder = "Assets/MVD/Materials/Tavern/";
            var path = folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(liquid ? "MVD/Tavern Liquid" : "Universal Render Pipeline/Lit");
            ColorUtility.TryParseHtmlString(hex, out var color);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (liquid)
            {
                material.SetFloat("_RippleStrength", .012f);
                material.SetFloat("_RippleScale", 26f);
                material.SetFloat("_Speed", 4f);
            }
            else
            {
                material.SetFloat("_Metallic", 0f);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Transform Point(Transform parent, string name, Vector3 worldPoint)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.position = worldPoint;
            return point;
        }

        static BoxCollider AddTarget(Transform parent, string name, Vector3 worldPoint, Vector3 size)
        {
            var target = Point(parent, name, worldPoint).gameObject.AddComponent<BoxCollider>();
            target.size = size;
            return target;
        }

        static void Link(Collider target, string prompt, UnityAction action)
        {
            var relay = target.gameObject.AddComponent<InteractRelay>();
            relay.PromptText = prompt;
            UnityEventTools.AddPersistentListener(relay.OnUse, action);
        }

        static AudioSource LocalAudio(Transform anchor, AudioClip clip, AudioMixerGroup group, bool loop)
        {
            var source = anchor.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.clip = clip;
            source.outputAudioMixerGroup = group;
            source.volume = .21f;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = .5f;
            source.maxDistance = 3f;
            return source;
        }
    }
}
