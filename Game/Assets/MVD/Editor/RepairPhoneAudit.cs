// Temporary (repair F01/F02, delete afterwards): measures the rotary dial in a scene.
// For every RotaryPhone it prints each finger-hole anchor in dial polar coordinates and compares it with the
// holes actually cut into the finger-wheel mesh, plus the finger stop geometry.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Group9.MVD;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class RepairPhoneAudit
    {
        const string Workshop = "Assets/MVD/Scenes/Examples/RotaryPhoneWorkshop.unity";
        const string Town = "Assets/MVD/Scenes/Town.unity";

        public static void WorkshopScene() => Dump("workshop", Workshop);
        public static void TownScene() => Dump("town", Town);

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/RepairPhone"));

        static void Dump(string tag, string scene)
        {
            Directory.CreateDirectory(Folder);
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            var report = new StringBuilder();
            report.AppendLine($"scene {scene}");
            foreach (var phone in Object.FindObjectsByType<RotaryPhone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Measure(phone, tag, report);
            File.WriteAllText(Path.Combine(Folder, $"audit-{tag}.txt"), report.ToString());
            Debug.Log("[RepairPhoneAudit] wrote " + Path.Combine(Folder, $"audit-{tag}.txt"));
        }

        static void Measure(RotaryPhone phone, string tag, StringBuilder report)
        {
            var wheel = phone.Wheel;
            report.AppendLine($"==== phone {Trail(phone.transform)} active={phone.gameObject.activeInHierarchy} scale={phone.transform.lossyScale:F4} rot={phone.transform.eulerAngles}");
            report.AppendLine($"wheel {Trail(wheel)} up(world)={wheel.up:F4} lossyScale={wheel.lossyScale:F4} parent={wheel.parent.name} localEuler={wheel.localEulerAngles}");
            if (phone.FingerStop.IsChildOf(wheel)) report.AppendLine("!! FingerStop is a child of the wheel");

            // Dial polar frame: theta 0 = wheel forward (top of the dial seen from the front), increasing clockwise.
            Vector2 Polar(Vector3 world)
            {
                Vector3 local = wheel.InverseTransformPoint(world);
                return new Vector2(Mathf.Repeat(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, 360f), new Vector2(local.x, local.z).magnitude * 1000f);
            }
            float Height(Vector3 world) => wheel.InverseTransformPoint(world).y * 1000f;
            Vector3 Radial(Vector3 point) => Vector3.ProjectOnPlane(point - wheel.position, wheel.up);
            float Wrap(float degrees) => Mathf.Repeat(degrees + 180f, 360f) - 180f;

            // Holes cut into the finger-wheel mesh, found by casting rays along the dial normal on a polar grid.
            var wheelFilter = Find(phone.transform, "GEO-FingerWheel");
            List<Component2> holes = null;
            Mesh wheelMesh = wheelFilter ? wheelFilter.GetComponent<MeshFilter>().sharedMesh : null;
            var marks = new List<(string name, Vector2 polar)>();
            if (!wheelMesh) report.AppendLine("!! no finger wheel mesh");
            else
            {
                var meshTransform = wheelFilter.GetComponent<MeshFilter>().transform;
                var probe = new GameObject("Dial probe") { hideFlags = HideFlags.HideAndDontSave };
                probe.transform.SetPositionAndRotation(meshTransform.position, meshTransform.rotation);
                probe.transform.localScale = meshTransform.lossyScale;
                var collider = probe.AddComponent<MeshCollider>();
                collider.sharedMesh = wheelMesh;
                Physics.SyncTransforms();
                const float StepR = .25f, StepT = .25f;
                const int Rings = 241, Slices = 1440;
                var covered = new bool[Slices * Rings];
                var ray = new Ray();
                for (int slice = 0; slice < Slices; slice++)
                {
                    float theta = slice * StepT * Mathf.Deg2Rad;
                    for (int ring = 0; ring < Rings; ring++)
                    {
                        float radius = ring * StepR / 1000f;
                        Vector3 world = wheel.TransformPoint(new Vector3(Mathf.Sin(theta) * radius, 0f, Mathf.Cos(theta) * radius));
                        ray.origin = world + wheel.up * .05f;
                        ray.direction = -wheel.up;
                        covered[slice * Rings + ring] = collider.Raycast(ray, out _, .1f);
                    }
                }
                Object.DestroyImmediate(probe);
                holes = Components(covered, Slices, Rings, StepT, StepR)
                    .Where(h => h.Area > 10f && h.Area < 400f && h.Radius > 15f && h.Radius < 50f).ToList();
                report.AppendLine($"finger wheel mesh '{wheelMesh.name}' vertices={wheelMesh.vertexCount} triangles={wheelMesh.triangles.Length / 3} subMeshes={wheelMesh.subMeshCount} meshScale={meshTransform.lossyScale:F4}");
                int low = 999, high = -1;
                for (int ring = 0; ring < Rings; ring++)
                    if (Enumerable.Range(0, Slices).Any(slice => covered[slice * Rings + ring])) { low = Mathf.Min(low, ring); high = Mathf.Max(high, ring); }
                report.AppendLine($"covered radial extent {low * StepR:F2}..{high * StepR:F2} mm; compact openings found={holes.Count}");
                foreach (var hole in holes.OrderBy(h => h.Theta))
                {
                    report.AppendLine($"  mesh hole: theta={hole.Theta:F2} r={hole.Radius:F2}mm area={hole.Area:F1}mm2 dia={hole.Diameter:F2}mm r[{hole.MinR:F1}..{hole.MaxR:F1}] width={hole.Width:F1}deg");
                    marks.Add(("mesh", new Vector2(hole.Theta, hole.Radius)));
                }
            }

            var centre = Find(phone.transform, "DialCenter");
            report.AppendLine($"dial centre anchor theta={Polar(centre.position).x:F2} r={Polar(centre.position).y:F2}mm height={Height(centre.position):F2}mm");
            var normalAnchor = Find(phone.transform, "DialNormal");
            report.AppendLine($"dial normal anchor offset(theta,r,height)=({Polar(normalAnchor.position).x:F2},{Polar(normalAnchor.position).y:F2},{Height(normalAnchor.position):F2})");
            string source = PrefabUtility.GetCorrespondingObjectFromSource(phone.gameObject)
                ? AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(phone.gameObject)) : "(not a prefab instance)";
            report.AppendLine($"phone prefab source: {source}; nesting={PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(phone.gameObject)}");
            foreach (var filter in phone.GetComponentsInChildren<MeshFilter>(true).OrderBy(f => f.name))
            {
                var part = filter.sharedMesh;
                if (!part) continue;
                var positions = new Vector3[part.vertexCount];
                using (var array = MeshUtility.AcquireReadOnlyMeshData(part))
                using (var native = new NativeArray<Vector3>(part.vertexCount, Allocator.Temp))
                {
                    array[0].GetVertices(native);
                    native.CopyTo(positions);
                }
                float minTheta = 999f, maxTheta = -999f, minRadius = 999f, maxRadius = -999f, low = 999f, high = -999f, cosSum = 0f, sinSum = 0f;
                int band = 0;
                bool first = true;
                foreach (var position in positions)
                {
                    Vector2 polar = Polar(filter.transform.TransformPoint(position));
                    if (polar.y < 15f || polar.y > 46f) continue;
                    float height = Height(filter.transform.TransformPoint(position));
                    band++;
                    cosSum += Mathf.Cos(polar.x * Mathf.Deg2Rad); sinSum += Mathf.Sin(polar.x * Mathf.Deg2Rad);
                    float unwrapped = first ? polar.x : minTheta + Wrap(polar.x - minTheta);
                    if (first) { minTheta = maxTheta = polar.x; first = false; }
                    minTheta = Mathf.Min(minTheta, unwrapped); maxTheta = Mathf.Max(maxTheta, unwrapped);
                    minRadius = Mathf.Min(minRadius, polar.y); maxRadius = Mathf.Max(maxRadius, polar.y);
                    low = Mathf.Min(low, height); high = Mathf.Max(high, height);
                }
                if (band == 0) continue;
                float meanTheta = Mathf.Repeat(Mathf.Atan2(sinSum, cosSum) * Mathf.Rad2Deg, 360f);
                report.AppendLine($"part {filter.name} mesh '{part.name}' verticesInBand(r15-46mm)={band} theta~{meanTheta:F1} range[{minTheta:F1}..{maxTheta:F1}] r[{minRadius:F1}..{maxRadius:F1}]mm height[{low:F2}..{high:F2}]mm scale={filter.transform.lossyScale.x:F1}");
            }
            var wheelPart = Find(phone.transform, "GEO-FingerWheel");
            if (wheelMesh)
            {
                var probe2 = new GameObject("Wheel height probe") { hideFlags = HideFlags.HideAndDontSave };
                probe2.transform.SetPositionAndRotation(wheelPart.position, wheelPart.rotation);
                probe2.transform.localScale = wheelPart.lossyScale;
                probe2.AddComponent<MeshCollider>().sharedMesh = wheelMesh;
                Physics.SyncTransforms();
                foreach (float theta in new[] { 235f, 35f, 115f })
                {
                    Vector3 world = wheel.TransformPoint(new Vector3(Mathf.Sin(theta * Mathf.Deg2Rad) * .0288f, 0f, Mathf.Cos(theta * Mathf.Deg2Rad) * .0288f));
                    var ray2 = new Ray(world + wheel.up * .05f, -wheel.up);
                    if (probe2.GetComponent<MeshCollider>().Raycast(ray2, out var hit, .1f))
                        report.AppendLine($"wheel top surface at theta={theta} r=28.8mm: height={Height(hit.point):F2}mm");
                }
                Object.DestroyImmediate(probe2);
            }
            var stop = phone.FingerStop;
            Vector2 stopPolar = Polar(stop.position);
            float direction = Mathf.Sign(Vector3.SignedAngle(Radial(phone.Holes[1].position), Radial(stop.position), wheel.up));
            report.AppendLine($"stop {Trail(stop)} theta={stopPolar.x:F2} r={stopPolar.y:F2}mm height={Height(stop.position):F2}mm direction(hole1->stop, +1 = clockwise seen from the front)={direction}");
            marks.Add(("stop", stopPolar));
            foreach (var filter in phone.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "StopContact"))
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                float minTheta = 999f, maxTheta = -999f, minRadius = 999f, maxRadius = -999f, low = 999f, high = -999f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3((i & 1) == 0 ? mesh.bounds.min.x : mesh.bounds.max.x,
                        (i & 2) == 0 ? mesh.bounds.min.y : mesh.bounds.max.y, (i & 4) == 0 ? mesh.bounds.min.z : mesh.bounds.max.z);
                    Vector2 polar = Polar(filter.transform.TransformPoint(corner));
                    float height = Height(filter.transform.TransformPoint(corner));
                    if (i == 0) minTheta = maxTheta = polar.x;
                    float unwrapped = minTheta + Wrap(polar.x - minTheta);
                    minTheta = Mathf.Min(minTheta, unwrapped); maxTheta = Mathf.Max(maxTheta, unwrapped);
                    minRadius = Mathf.Min(minRadius, polar.y); maxRadius = Mathf.Max(maxRadius, polar.y);
                    low = Mathf.Min(low, height); high = Mathf.Max(high, height);
                }
                report.AppendLine($"stop mesh bounds centre={Polar(filter.transform.position)} theta[{minTheta:F2}..{maxTheta:F2}] r[{minRadius:F2}..{maxRadius:F2}]mm height[{low:F2}..{high:F2}]mm");
            }
            for (int digit = 0; digit < 10; digit++)
            {
                var hole = phone.Holes[digit];
                Vector2 polar = Polar(hole.position);
                float nearest = 999f;
                for (int other = 0; other < 10; other++)
                    if (other != digit) nearest = Mathf.Min(nearest, Vector2.Distance(Cart(polar.x, polar.y), Cart(Polar(phone.Holes[other].position).x, Polar(phone.Holes[other].position).y)));
                float limit = Mathf.Repeat(Vector3.SignedAngle(Radial(hole.position), Radial(stop.position), wheel.up) * direction, 360f);
                string match = "no mesh holes measured";
                if (holes != null)
                {
                    var best = holes.OrderBy(h => Vector2.Distance(Cart(h.Theta, h.Radius), Cart(polar.x, polar.y))).First();
                    match = $"nearest mesh hole theta={best.Theta:F2} dTheta={Wrap(polar.x - best.Theta):F2}deg dR={polar.y - best.Radius:F2}mm dist={Vector2.Distance(Cart(best.Theta, best.Radius), Cart(polar.x, polar.y)):F2}mm";
                }
                report.AppendLine($"hole {digit}: {hole.name} parent={hole.parent.name} rotatesWithWheel={hole.IsChildOf(wheel)} theta={polar.x:F2} r={polar.y:F2}mm height={Height(hole.position):F2}mm neighbour={nearest:F2}mm limit={limit:F2}deg | {match}");
                marks.Add((digit.ToString(), polar));
            }
            report.AppendLine($"view anchor {Trail(phone.CloseView)} distanceToWheel={Vector3.Distance(phone.CloseView.position, wheel.position):F4} fov={phone.ViewFov} handleEscape={phone.HandleEscape}");
            report.AppendLine($"data {phone.Data.name} number={phone.Data.DialNumber()} puzzle={phone.Data.PuzzleId}");
            report.AppendLine();

            // Straight-on orthographic capture of the dial, plus the pixel coordinates of everything measured.
            var rig = new GameObject("Dial audit camera") { hideFlags = HideFlags.HideAndDontSave };
            var lamp = new GameObject("Dial audit light") { hideFlags = HideFlags.HideAndDontSave };
            const int Size = 1024;
            const float Half = .05f;
            try
            {
                var camera = rig.AddComponent<Camera>();
                camera.transform.position = wheel.position + wheel.up * .25f;
                camera.transform.rotation = Quaternion.LookRotation(-wheel.up, wheel.forward);
                camera.orthographic = true;
                camera.orthographicSize = Half;
                camera.nearClipPlane = .01f;
                camera.farClipPlane = 1f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.1f, .1f, .12f);
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.LookRotation(-wheel.up, wheel.forward) * Quaternion.Euler(-12f, 9f, 0f);
                light.intensity = 2.2f;
                var highlight = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                highlight.SetColor("_BaseColor", new Color(1f, .1f, .8f));
                var stopRenderer = phone.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "StopContact");
                var stopMaterials = stopRenderer ? stopRenderer.sharedMaterials : null;
                var hidden = phone.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.name == "GEO-FingerWheel" || r.name == "Printed centre card" || r.name == "GEO-NumberPlate").ToArray();
                var target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32);
                var image = new Texture2D(Size, Size, TextureFormat.RGB24, false);
                var active = RenderTexture.active;
                try
                {
                    camera.targetTexture = target;
                    void Shot(string file)
                    {
                        camera.Render();
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Path.Combine(Folder, file), image.EncodeToPNG());
                    }
                    Shot($"dial-front-{tag}.png");
                    // Second picture: the stop part painted magenta, wheel / plate / card hidden, body ghosted.
                    var ghost = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "AuditGhost" };
                    ghost.SetColor("_BaseColor", new Color(.35f, .38f, .45f));
                    var swapped = new Dictionary<Renderer, Material[]>();
                    foreach (var renderer in phone.GetComponentsInChildren<Renderer>(true))
                    {
                        if (renderer == stopRenderer) continue;
                        swapped[renderer] = renderer.sharedMaterials;
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => ghost).ToArray();
                    }
                    if (stopRenderer) stopRenderer.sharedMaterials = stopMaterials.Select(_ => highlight).ToArray();
                    try { Shot($"dial-stop-{tag}.png"); }
                    finally
                    {
                        foreach (var pair in swapped) pair.Key.sharedMaterials = pair.Value;
                        if (stopRenderer) stopRenderer.sharedMaterials = stopMaterials;
                    }
                }
                finally
                {
                    camera.targetTexture = null;
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(target);
                    Object.DestroyImmediate(image);
                    Object.DestroyImmediate(highlight);
                }
                var pixels = new StringBuilder();
                foreach (var (name, polar) in marks)
                {
                    Vector3 world = wheel.TransformPoint(new Vector3(Mathf.Sin(polar.x * Mathf.Deg2Rad) * polar.y / 1000f, Height(phone.Holes[0].position) / 1000f, Mathf.Cos(polar.x * Mathf.Deg2Rad) * polar.y / 1000f));
                    Vector3 view = camera.WorldToViewportPoint(world);
                    pixels.AppendLine($"{name} {view.x * Size:F1} {(1f - view.y) * Size:F1} {polar.x:F2} {polar.y:F2}");
                }
                File.WriteAllText(Path.Combine(Folder, $"dial-front-{tag}.txt"), pixels.ToString());
            }
            finally
            {
                Object.DestroyImmediate(rig);
                Object.DestroyImmediate(lamp);
            }
        }

        static Vector2 Cart(float theta, float radius) => new Vector2(Mathf.Sin(theta * Mathf.Deg2Rad) * radius, Mathf.Cos(theta * Mathf.Deg2Rad) * radius);

        sealed class Component2
        {
            public float Theta, Radius, Area, MinR, MaxR, Width;
            public float Diameter => Mathf.Sqrt(Area / Mathf.PI) * 2f;
        }

        static List<Component2> Components(bool[] covered, int slices, int rings, float stepT, float stepR)
        {
            var seen = new bool[covered.Length];
            var result = new List<Component2>();
            var queue = new Queue<int>();
            var cells = new List<int>();
            for (int start = 0; start < covered.Length; start++)
            {
                if (covered[start] || seen[start]) continue;
                queue.Clear(); cells.Clear();
                queue.Enqueue(start);
                seen[start] = true;
                double sumX = 0, sumZ = 0, area = 0;
                float minR = 1e9f, maxR = -1e9f;
                while (queue.Count > 0)
                {
                    int cell = queue.Dequeue();
                    cells.Add(cell);
                    int slice = cell / rings, ring = cell % rings;
                    float radius = ring * stepR;
                    float cellArea = radius * stepR * stepT * Mathf.Deg2Rad;
                    float theta = slice * stepT;
                    sumX += Mathf.Sin(theta * Mathf.Deg2Rad) * radius * cellArea;
                    sumZ += Mathf.Cos(theta * Mathf.Deg2Rad) * radius * cellArea;
                    area += cellArea;
                    minR = Mathf.Min(minR, radius); maxR = Mathf.Max(maxR, radius);
                    for (int side = 0; side < 4; side++)
                    {
                        int nextSlice = slice, nextRing = ring;
                        if (side == 0) nextSlice = (slice + 1) % slices;
                        else if (side == 1) nextSlice = (slice + slices - 1) % slices;
                        else if (side == 2) nextRing = ring + 1;
                        else nextRing = ring - 1;
                        if (nextRing < 0 || nextRing >= rings) continue;
                        int next = nextSlice * rings + nextRing;
                        if (covered[next] || seen[next]) continue;
                        seen[next] = true;
                        queue.Enqueue(next);
                    }
                }
                float thetaSum = Mathf.Atan2((float)sumX, (float)sumZ) * Mathf.Rad2Deg;
                float centreTheta = Mathf.Repeat(thetaSum, 360f);
                float minOffset = 1e9f, maxOffset = -1e9f;
                foreach (int cell in cells)
                {
                    float offset = Mathf.Repeat(cell / rings * stepT - centreTheta + 180f, 360f) - 180f;
                    minOffset = Mathf.Min(minOffset, offset); maxOffset = Mathf.Max(maxOffset, offset);
                }
                result.Add(new Component2
                {
                    Area = (float)area, MinR = minR, MaxR = maxR, Width = maxOffset - minOffset + stepT,
                    Theta = centreTheta,
                    Radius = new Vector2((float)sumX, (float)sumZ).magnitude / (float)area
                });
            }
            return result;
        }

        static string Trail(Transform node)
        {
            string path = node.name;
            while (node.parent) { node = node.parent; path = node.name + "/" + path; }
            return path;
        }

        static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).Single(p => p.name == name);
    }
}
