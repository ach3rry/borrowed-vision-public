// Read-only diagnostics for Group9.MVD. Copy to Assets/MVD/Editor; never auto-fixes assets.
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Group9.MVD;

namespace Group9.MVD.Editor
{
    public static class RepairDiagnostics
    {
        static T[] SceneObjects<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>()
            .Where(x => x && x.gameObject.scene.IsValid() && x.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(x)).ToArray();
        static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;

        [MenuItem("Tools/Group 9/QA/Repair Diagnostics/Phone geometry")]
        public static void PhoneGeometry()
        {
            var phones = SceneObjects<RotaryPhone>();
            if (phones.Length == 0) { Debug.LogWarning("No RotaryPhone in loaded scenes."); return; }
            foreach (var phone in phones)
            {
                Debug.Log($"[Repair/Phone] {Path(phone.transform)} active={phone.Active} state={phone.State} framed={phone.Framed}", phone);
                if (!phone.Wheel || !phone.FingerStop || !phone.CloseView || phone.Holes == null || phone.Holes.Length != 10 || phone.Holes.Any(h => !h))
                { Debug.LogError("Missing wheel, stop, close view, or ten hole bindings.", phone); continue; }
                var wheel = phone.Wheel;
                Vector3 Radial(Vector3 p) => Vector3.ProjectOnPlane(p - wheel.position, wheel.up);
                // Only read at rest. While dragging, geometry relative to current pose may be misleading.
                if (phone.Dragging || phone.Returning) Debug.LogWarning("Dial moving: repeat audit at rest.", phone);
                if (phone.FingerStop.IsChildOf(wheel)) Debug.LogError("FingerStop moves with wheel; fixed stop required.", phone);
                var stop = Radial(phone.FingerStop.position);
                var radial = phone.Holes.Select(h => Radial(h.position)).ToArray();
                float direction = Mathf.Sign(Vector3.SignedAngle(radial[1], stop, wheel.up));
                Debug.Log($"[Repair/Phone] wheel={Path(wheel)} up={wheel.up} scale={wheel.lossyScale} stopRadius={stop.magnitude:F4} direction={direction}; data={(phone.Data ? phone.Data.name : "MISSING")}", phone);
                var camera = SceneObjects<Camera>().FirstOrDefault(c => c.isActiveAndEnabled && c.CompareTag("MainCamera"));
                for (int i = 0; i < 10; i++)
                {
                    float nearest = Enumerable.Range(0,10).Where(j => i != j).Min(j => Vector3.Distance(radial[i], radial[j]));
                    float angle = Mathf.Repeat(Vector3.SignedAngle(radial[i], stop, wheel.up) * direction, 360f);
                    float planeOffset = Vector3.Dot(phone.Holes[i].position - wheel.position, wheel.up);
                    Vector3 viewport = camera ? camera.WorldToViewportPoint(phone.Holes[i].position) : Vector3.zero;
                    Debug.Log($"[Repair/Phone] digit={i} {Path(phone.Holes[i])} rotates={phone.Holes[i].IsChildOf(wheel)} radius={radial[i].magnitude:F4} planeOffset={planeOffset:F4} neighbor={nearest:F4} limit={angle:F2} viewport={(camera ? viewport.ToString("F3") : "no main camera")}", phone);
                    if (nearest < .0001f || radial[i].sqrMagnitude < .00000001f || angle < .01f)
                        Debug.LogWarning($"Digit {i}: degenerate anchor/limit. Inspect mesh against markers.", phone);
                    if (nearest < .028f) Debug.LogWarning($"Digit {i}: existing 14mm hit radii overlap neighboring hole; inspect nearest-selection behavior.", phone);
                }
                if (phone.Data) { try { Debug.Log($"[Repair/Phone] expected length={phone.Data.DialNumber().Length}; puzzle={phone.Data.PuzzleId}", phone); } catch (System.Exception e) { Debug.LogError(e.Message, phone); } }
            }
        }

        [MenuItem("Tools/Group 9/QA/Repair Diagnostics/Camera and UI")]
        public static void CameraAndUi()
        {
            Debug.Log($"[Repair/UI] Scene={SceneManager.GetActiveScene().path} playing={Application.isPlaying} resolution={Screen.width}x{Screen.height}");
            foreach (var c in SceneObjects<Camera>()) Debug.Log($"[Repair/UI] Camera {Path(c.transform)} active={c.isActiveAndEnabled} display={c.targetDisplay} near={c.nearClipPlane} far={c.farClipPlane} target={c.targetTexture}", c);
            foreach (var c in SceneObjects<Canvas>())
            {
                var rect = c.transform as RectTransform;
                var scaler = c.GetComponent<CanvasScaler>();
                Debug.Log($"[Repair/UI] Canvas {Path(c.transform)} active={c.isActiveAndEnabled} mode={c.renderMode} order={c.sortingOrder} camera={c.worldCamera} rect={(rect ? rect.rect.ToString() : "none")} scale={c.scaleFactor} match={(scaler ? scaler.matchWidthOrHeight.ToString() : "none")}", c);
            }
            foreach (var b in SceneObjects<Button>().Where(b => b.isActiveAndEnabled))
            {
                var canvas = b.GetComponentInParent<Canvas>();
                if (!canvas) continue;
                var root = canvas.rootCanvas; var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
                var rect = b.transform as RectTransform; if (!rect) continue;
                var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                var points = corners.Select(p => RectTransformUtility.WorldToScreenPoint(camera, p)).ToArray();
                var box = Rect.MinMaxRect(points.Min(p=>p.x), points.Min(p=>p.y), points.Max(p=>p.x), points.Max(p=>p.y));
                Debug.Log($"[Repair/UI] Button {Path(b.transform)} interactable={b.IsInteractable()} screenRect={box}", b);
            }
            foreach (var e in SceneObjects<UnityEngine.EventSystems.EventSystem>()) Debug.Log($"[Repair/UI] EventSystem {Path(e.transform)} active={e.isActiveAndEnabled}", e);
            // IMGUI is not represented by Canvas; inspect MVDHUD/ImmersiveHUD.OnGUI separately.
        }

        [MenuItem("Tools/Group 9/QA/Repair Diagnostics/Selected render region")]
        public static void RenderRegion()
        {
            var selection = Selection.activeGameObject;
            if (!selection || !selection.scene.IsValid()) { Debug.LogWarning("Select a scene GameObject containing the suspected lamp/door geometry."); return; }
            foreach (var l in selection.GetComponentsInChildren<Light>(true))
                Debug.Log($"[Repair/Render] Light {Path(l.transform)} active={l.isActiveAndEnabled} type={l.type} intensity={l.intensity} range={l.range} shadows={l.shadows} bias={l.shadowBias} normalBias={l.shadowNormalBias}; scripts={string.Join(",", l.GetComponents<MonoBehaviour>().Where(s=>s).Select(s=>s.GetType().Name))}", l);
            foreach (var r in selection.GetComponentsInChildren<Renderer>(true))
                Debug.Log($"[Repair/Render] Renderer {Path(r.transform)} enabled={r.enabled} bounds={r.bounds} materials={string.Join(",",r.sharedMaterials.Select(m=>m ? m.name+"/"+m.renderQueue : "MISSING"))}", r);
            // Bounds overlap alone cannot prove coplanarity; inspect Frame Debugger and meshes.
        }
    }
}
