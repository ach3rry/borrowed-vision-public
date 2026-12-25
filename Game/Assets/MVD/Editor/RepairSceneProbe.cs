// Temporary probe for RepairKit V04 / V02 / V01. Read-only on the scene: renders to Game/Logs/RepairScene and
// writes text / triangle dumps. Delete when the scene work orders are done.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class RepairSceneProbe
    {
        const string Scene = "Assets/MVD/Scenes/Town.unity";
        static readonly string Out = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/RepairScene"));
        static readonly StringBuilder Log = new StringBuilder();

        static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;

        [MenuItem("Tools/Group 9/QA/Repair Scene Probe/V04 door")]
        public static void V04Door()
        {
            Run("v04", scene =>
            {
                var flow = UnityEngine.Object.FindAnyObjectByType<AlphaMainlineFlow>();
                var home = GameObject.Find("Alpha_RepairmanHouse");
                var camera = Rig(flow.Player.View);
                try
                {
                    var entry = home.GetComponentsInChildren<Transform>(true).First(t => t.name == "Anchor_Entry");
                    var doors = home.GetComponentsInChildren<HouseDoor>(true);
                    Log.AppendLine($"entry pos={entry.position:F3} fwd={entry.forward:F3} yaw={entry.eulerAngles.y:F1}");
                    foreach (var door in doors) Log.AppendLine($"door {Path(door.transform)} pos={door.transform.position:F3} fwd={door.transform.forward:F3}");
                    var front = doors.OrderBy(d => Vector3.Distance(d.transform.position, entry.position)).First();
                    var center = front.GetComponent<Renderer>().bounds.center;
                    Log.AppendLine($"front door centre={center:F3}");

                    DumpNear(scene, center, 6f);
                    DumpText(scene);

                    var yaw = front.transform.eulerAngles.y;
                    var outwards = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    for (int side = 0; side < 4; side++)
                    {
                        var dir = Quaternion.Euler(0f, yaw + side * 90f, 0f) * Vector3.forward;
                        Shot(camera, center + dir * 5.5f + Vector3.up * 1.6f, Quaternion.LookRotation(-dir), "v04_door_side" + side);
                    }
                    Shot(camera, center + outwards * 2.6f + Vector3.up * 1.55f, Quaternion.LookRotation(-outwards + Vector3.down * .12f), "v04_door_close_fwd");
                    Shot(camera, center - outwards * 2.6f + Vector3.up * 1.55f, Quaternion.LookRotation(outwards), "v04_door_close_back");
                    Shot(camera, entry.position + Vector3.up * 1.6f, entry.rotation, "v04_entry_fwd");
                    Shot(camera, entry.position + Vector3.up * 1.6f, Quaternion.LookRotation(-entry.forward, Vector3.up), "v04_entry_back");
                    Shot(camera, home.transform.position + new Vector3(0f, 16f, .01f), Quaternion.LookRotation(Vector3.down, Vector3.forward), "v04_top", 60f);
                }
                finally { UObject.DestroyImmediate(camera.gameObject); }
            }, "V04");
        }

        [MenuItem("Tools/Group 9/QA/Repair Scene Probe/V02 threshold")]
        public static void V02Threshold()
        {
            Run("v02", scene =>
            {
                var flow = UnityEngine.Object.FindAnyObjectByType<AlphaMainlineFlow>();
                var house = GameObject.Find("Alpha_AnthonyHouse").transform;
                var camera = Rig(flow.Player.View);
                try
                {
                    var door = house.GetComponentsInChildren<HouseDoor>(true).First();
                    var pivot = door.Leaf;
                    var leaf = pivot.GetComponentInChildren<Renderer>();
                    var center = leaf.bounds.center;
                    var outward = house.rotation * Vector3.back;
                    var ground = new Vector3(center.x, 0f, center.z);
                    Log.AppendLine($"house pos={house.position:F3} yaw={house.eulerAngles.y:F1} door={Path(door.transform)} open={door.OpenAngle}");
                    Log.AppendLine($"leaf centre={center:F3} outward={outward:F3}");

                    var region = new Bounds(ground + outward * .8f + Vector3.up * .2f, new Vector3(4.6f, 1.6f, 4.6f));
                    DumpNear(scene, ground, 5f, region);
                    DumpTriangles("v02_triangles.csv", scene, region);

                    // Closed door.
                    Shot(camera, new Vector3(ground.x, 3.2f, ground.z) + outward * .5f, Quaternion.LookRotation(Vector3.down, outward), "v02_top", 55f);
                    Shot(camera, ground + outward * 3.2f + Vector3.up * .30f, Quaternion.LookRotation(-outward + Vector3.down * .075f), "v02_low_out");
                    Shot(camera, ground + outward * 7f + Vector3.up * 1.6f, Quaternion.LookRotation(-outward + Vector3.down * .22f), "v02_far_out");
                    Shot(camera, ground + outward * 2.6f + Vector3.up * 1.55f, Quaternion.LookRotation(-outward + Vector3.down * .5f), "v02_near_out");
                    Shot(camera, ground - outward * 2.4f + Vector3.up * 1.5f, Quaternion.LookRotation(outward + Vector3.down * .45f), "v02_inside_out");
                    var right = Vector3.Cross(Vector3.up, outward);
                    Dolly(camera, i =>
                    {
                        var t = i / 15f;
                        return (ground + outward * 1.6f + right * Mathf.Lerp(-.9f, .9f, t) + Vector3.up * 1.2f,
                            Quaternion.LookRotation(-right * .55f - outward * .5f + Vector3.down * .75f));
                    }, 16, "v02_dolly_low");
                    Dolly(camera, i =>
                    {
                        var t = i / 15f;
                        return (ground + outward * Mathf.Lerp(4f, .3f, t) + right * .35f + Vector3.up * 1.55f,
                            Quaternion.LookRotation(-outward + Vector3.down * Mathf.Lerp(.2f, .75f, t)));
                    }, 16, "v02_dolly_walk");

                    // Open door: swing the leaf in memory only (the scene is never saved).
                    pivot.localRotation *= Quaternion.Euler(0f, door.OpenAngle, 0f);
                    Shot(camera, new Vector3(ground.x, 3.2f, ground.z) + outward * .5f, Quaternion.LookRotation(Vector3.down, outward), "v02_open_top", 55f);
                    Shot(camera, ground + outward * 3.2f + Vector3.up * .30f, Quaternion.LookRotation(-outward + Vector3.down * .075f), "v02_open_low_out");
                    Shot(camera, ground + outward * 2.6f + Vector3.up * 1.55f, Quaternion.LookRotation(-outward + Vector3.down * .5f), "v02_open_near_out");
                }
                finally { UObject.DestroyImmediate(camera.gameObject); }
            }, "V02");
        }

        [MenuItem("Tools/Group 9/QA/Repair Scene Probe/V01 stairs")]
        public static void V01Stairs()
        {
            Run("v01", scene =>
            {
                var flow = UnityEngine.Object.FindAnyObjectByType<AlphaMainlineFlow>();
                var hall = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .First(t => t.name == "P0_BasementBar");
                var origin = hall.position;
                var camera = Rig(flow.Player.View);
                try
                {
                    var steps = Enumerable.Range(0, 15).Select(i => hall.Find("Stair" + i)).Where(t => t).ToArray();
                    var first = steps[0].GetComponent<Renderer>().bounds;
                    var last = steps[steps.Length - 1].GetComponent<Renderer>().bounds;
                    float x = first.center.x;
                    float zTop = first.min.z, zBottom = last.max.z;
                    Log.AppendLine($"hall origin={origin:F3} steps={steps.Length} first={first} last={last}");

                    var mid = new Vector3(x, -1.3f, (zTop + zBottom) * .5f);
                    var region = new Bounds(mid, new Vector3(3.4f, 4.2f, zBottom - zTop + 2.6f));
                    DumpNear(scene, mid, 7f, region);
                    DumpTriangles("v01_triangles.csv", scene, region);

                    // Every light and particle system around the stair passage.
                    foreach (var l in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true))
                                 .Where(l => Vector3.Distance(l.transform.position, mid) < 16f)
                                 .OrderBy(l => Vector3.Distance(l.transform.position, mid)))
                        Log.AppendLine($"  light '{Path(l.transform)}' pos={l.transform.position:F2} d={Vector3.Distance(l.transform.position, mid):F1} type={l.type} I={l.intensity:F2} range={l.range:F2} shadows={l.shadows} strength={l.shadowStrength:F2} bias={l.shadowBias} nbias={l.shadowNormalBias} colour={ColorUtility.ToHtmlStringRGB(l.color)} active={l.gameObject.activeInHierarchy} scripts={string.Join(",", l.GetComponents<Component>().Where(c => c && !(c is Transform) && !(c is Light)).Select(c => c.GetType().Name))}");
                    foreach (var p in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ParticleSystem>(true))
                                 .Where(p => Vector3.Distance(p.transform.position, mid) < 10f))
                    {
                        var r = p.GetComponent<ParticleSystemRenderer>();
                        Log.AppendLine($"  particles '{Path(p.transform)}' pos={p.transform.position:F2} d={Vector3.Distance(p.transform.position, mid):F1} active={p.gameObject.activeInHierarchy} mat={(r && r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "NONE")} mode={(r ? r.renderMode.ToString() : "-")} sorting={(r ? r.sortingOrder.ToString() : "-")}");
                    }
                    foreach (var b in UnityEngine.Object.FindObjectsByType<AlphaShadowBudget>(FindObjectsSortMode.None))
                        Log.AppendLine($"  budget '{Path(b.transform)}'");

                    var down = Vector3.forward;
                    Shot(camera, new Vector3(x, 1.55f, zTop - .9f), Quaternion.LookRotation(new Vector3(0f, -3.6f, 5.5f)), "v01_top_down");
                    Shot(camera, new Vector3(x + .5f, -.9f, (zTop + zBottom) * .5f - .6f), Quaternion.LookRotation(new Vector3(-1.1f, .25f, 1.4f)), "v01_mid_to_lamp");
                    Shot(camera, new Vector3(x, -1.65f, zBottom + .5f), Quaternion.LookRotation(new Vector3(0f, 2.6f, -5f)), "v01_landing_up");
                    Shot(camera, new Vector3(x + .6f, -.5f, zBottom + .3f), Quaternion.LookRotation(new Vector3(-1f, -.2f, -2.4f)), "v01_landing_wall");
                    Shot(camera, new Vector3(x, 3.2f, (zTop + zBottom) * .5f), Quaternion.LookRotation(Vector3.down, Vector3.forward), "v01_over", 60f);
                    Shot(camera, new Vector3(x - 1.1f, .6f, zTop - .6f), Quaternion.LookRotation(new Vector3(1f, -1.4f, 2.6f)), "v01_top_oblique");
                    Dolly(camera, i =>
                    {
                        float t = i / 23f;
                        float z = Mathf.Lerp(zTop - .6f, zBottom + .6f, t);
                        float y = Mathf.Lerp(1.55f, -1.15f, t);
                        return (new Vector3(x + .15f, y, z), Quaternion.LookRotation(new Vector3(-.25f, -.35f, 1f)));
                    }, 24, "v01_dolly_down");
                }
                finally { UObject.DestroyImmediate(camera.gameObject); }
            }, "V01");
        }

        [MenuItem("Tools/Group 9/QA/Repair Scene Probe/All")]
        public static void All()
        {
            V04Door();
            V02Threshold();
            V01Stairs();
            Debug.Log("[RepairProbe] ALL DONE");
        }

        // ————————————————————————————— helpers —————————————————————————————

        delegate void SceneBody(UnityEngine.SceneManagement.Scene scene);

        static void Run(string tag, SceneBody body, string label)
        {
            Log.Clear();
            if (!System.IO.Directory.Exists(Out)) System.IO.Directory.CreateDirectory(Out);
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            body(scene);
            System.IO.File.WriteAllText(System.IO.Path.Combine(Out, tag + "_probe.txt"), Log.ToString(), new UTF8Encoding(false));
            Debug.Log($"[RepairProbe] {label} DONE " + Out);
        }

        static void DumpNear(UnityEngine.SceneManagement.Scene scene, Vector3 point, float radius, Bounds? within = null)
        {
            foreach (var r in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>(true))
                         .Where(r => Vector3.Distance(r.bounds.ClosestPoint(point), point) < radius)
                         .Where(r => !within.HasValue || within.Value.Intersects(r.bounds))
                         .OrderBy(r => Vector3.Distance(r.bounds.center, point))
                         .Take(400))
            {
                var filter = r.GetComponent<MeshFilter>();
                Log.AppendLine($"  near '{Path(r.transform)}' min={r.bounds.min:F3} max={r.bounds.max:F3} centre={r.bounds.center:F3} size={r.bounds.size:F3}" +
                               $" tris={(filter && filter.sharedMesh ? filter.sharedMesh.triangles.Length / 3 : 0)} sub={(filter && filter.sharedMesh ? filter.sharedMesh.subMeshCount : 0)}" +
                               $" mats=[{string.Join(" | ", r.sharedMaterials.Select(m => m ? m.name : "NULL"))}] queue={(r.sharedMaterial ? r.sharedMaterial.renderQueue : -1)}" +
                               $" enabled={r.enabled} active={r.gameObject.activeInHierarchy} layer={r.gameObject.layer} shadow={r.shadowCastingMode}");
            }
        }

        static void DumpText(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<TextMesh>(true))
                    Log.AppendLine($"  TextMesh '{Path(t.transform)}' text=[{t.text}] pos={t.transform.position:F2} active={t.gameObject.activeInHierarchy} scale={t.transform.lossyScale:F3}");
                foreach (var c in root.GetComponentsInChildren<Canvas>(true).Where(c => c.renderMode == RenderMode.WorldSpace))
                    foreach (var x in c.GetComponentsInChildren<Text>(true))
                        Log.AppendLine($"  WorldText '{Path(x.transform)}' text=[{x.text}] pos={x.transform.position:F2} active={x.gameObject.activeInHierarchy}");
                foreach (var s in root.GetComponentsInChildren<SignFace>(true))
                    Log.AppendLine($"  SignFace '{Path(s.transform)}' pos={s.transform.position:F2} active={s.gameObject.activeInHierarchy}");
            }
            foreach (var go in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                         .Where(t => t.name.IndexOf("sign", StringComparison.OrdinalIgnoreCase) >= 0))
                Log.AppendLine($"  named-sign '{Path(go)}' pos={go.position:F2}");
        }

        /// <summary>World-space triangles of every mesh whose bounds meet the region; for the offline coplanar test.</summary>
        static void DumpTriangles(string file, UnityEngine.SceneManagement.Scene scene, Bounds region)
        {
            var grown = new Bounds(region.center, region.size + Vector3.one * 1.5f);
            var text = new StringBuilder("renderer,submesh,material,ax,ay,az,bx,by,bz,cx,cy,cz\n");
            int lines = 0;
            foreach (var r in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshFilter>(true))
                         .Where(f => f.sharedMesh && f.TryGetComponent<Renderer>(out var mr) && mr.enabled && mr.gameObject.activeInHierarchy && grown.Intersects(mr.bounds)))
            {
                var mesh = r.sharedMesh;
                var matrix = r.transform.localToWorldMatrix;
                var world = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
                var materials = r.GetComponent<Renderer>().sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var tris = mesh.GetTriangles(sub);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        var a = world[tris[i]]; var b = world[tris[i + 1]]; var c = world[tris[i + 2]];
                        var box = new Bounds((a + b + c) / 3f, Vector3.zero);
                        box.Encapsulate(a); box.Encapsulate(b); box.Encapsulate(c);
                        if (!region.Intersects(box)) continue;
                        text.Append('"').Append(Path(r.transform).Replace("\"", "'")).Append('"').Append(',').Append(sub).Append(',');
                        text.Append('"').Append(sub < materials.Length && materials[sub] ? materials[sub].name : "NULL").Append('"').Append(',');
                        text.Append(a.x).Append(',').Append(a.y).Append(',').Append(a.z).Append(',');
                        text.Append(b.x).Append(',').Append(b.y).Append(',').Append(b.z).Append(',');
                        text.Append(c.x).Append(',').Append(c.y).Append(',').Append(c.z).Append('\n');
                        lines++;
                    }
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(Out, file), text.ToString(), new UTF8Encoding(false));
            Log.AppendLine($"  triangles dumped: {lines} -> {file}");
        }

        static Camera Rig(Camera original)
        {
            var camera = new GameObject("Repair probe camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            camera.CopyFrom(original);
            camera.enabled = false;
            camera.targetTexture = null;
            camera.allowMSAA = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Base;
            data.cameraStack.Clear();
            data.renderPostProcessing = original.GetUniversalAdditionalCameraData().renderPostProcessing;
            return camera;
        }

        static void Shot(Camera camera, Vector3 position, Quaternion rotation, string name, float fov = 64f)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
            var target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                Save(target, System.IO.Path.Combine(Out, name + ".png"));
            }
            finally { camera.targetTexture = null; RenderTexture.ReleaseTemporary(target); }
        }

        static void Dolly(Camera camera, Func<int, (Vector3 position, Quaternion rotation)> pose, int frames, string name)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            try
            {
                camera.targetTexture = target;
                camera.fieldOfView = 64f;
                for (int i = 0; i < frames; i++)
                {
                    var (position, rotation) = pose(i);
                    camera.transform.SetPositionAndRotation(position, rotation);
                    camera.Render();
                    camera.Render();
                    Save(target, System.IO.Path.Combine(Out, name, $"{name}_{i:D2}.png"));
                }
            }
            finally { camera.targetTexture = null; RenderTexture.ReleaseTemporary(target); }
        }

        static void Save(RenderTexture target, string path)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            var previous = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; UObject.DestroyImmediate(image); }
        }
    }
}
