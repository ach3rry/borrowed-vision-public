#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 六块巨钟面板的实拍验收：初始 / 部分经过 / 漏点失败 / 正确完成，全部用真实鼠标事件拖动。
    /// 每块面板都在 Prefab 落盘后重新实例化，截图和 Mesh 引用能证明重启 Unity 后仍然成立。
    /// </summary>
    public sealed class ClockPanelVisualTests
    {
        static readonly string[] Panels =
            { "ClockDay1", "ClockDay2", "ClockDay3", "ClockDay4", "ClockFinal", "ClockRepairPanel" };

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/ClockPanels"));
        static readonly Vector2Int[] Directions =
            { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode route;

        [SetUp]
        public void RouteInput()
        {
            background = InputSystem.settings.backgroundBehavior;
            route = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = route;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator SixClockPanelsShowMarkersAndSeparateRequiredStates()
        {
            Directory.CreateDirectory(Folder);
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var view = new GameObject("Clock audit camera").AddComponent<Camera>();
            var light = new GameObject("Clock audit light").AddComponent<Light>();
            view.fieldOfView = 40f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.06f, .07f, .08f);
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(28f, -32f, 0f);
            light.intensity = 1.15f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .43f, .44f);
            try
            {
                foreach (var name in Panels)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Props/GridLinePanels/{name}.prefab");
                    Assert.IsNotNull(prefab, "缺面板 Prefab：" + name);
                    var panel = UnityEngine.Object.Instantiate(prefab).GetComponent<GridLinePanel>();
                    panel.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    try
                    {
                        Assert.IsTrue(panel.FramePose(40f, .62f, out var position, out var rotation), name + " 算不出取景");
                        view.transform.SetPositionAndRotation(position, rotation);
                        Assert.IsTrue(panel.Open(view), name + " 打不开");
                        yield return null;

                        Assert.AreEqual(GridLineRule.RequiredPath, panel.Layout.Rule, name + " 应使用过点规则");
                        var markers = panel.GetComponentsInChildren<MeshFilter>(true)
                            .Where(filter => filter.name == "Required node").ToArray();
                        Assert.Greater(markers.Length, 0, name + " 缺少必经点");
                        Assert.IsTrue(markers.All(marker => marker.sharedMesh != null), name + " 的必经点没有 Mesh");
                        Capture(view, name + "_1_initial.png");

                        var solution = Solve(panel.Layout, true);
                        Assert.IsNotNull(solution, name + " 无解");
                        var startScreen = (Vector2)view.WorldToScreenPoint(panel.WorldNode(solution[0]));
                        yield return Drag(mouse, view, panel, solution.Take(Mathf.Max(2, solution.Count / 2)).ToArray());
                        Assert.IsTrue(panel.Rules.Path(0).Count > 1, name + " 部分经过没有画上：open=" + panel.IsOpen +
                            " path=" + panel.Rules.Path(0).Count + " start=" + startScreen +
                            " screen=" + view.pixelWidth + "x" + view.pixelHeight +
                            " mouse=" + (Mouse.current != null ? Mouse.current.position.ReadValue().ToString() : "none"));
                        Capture(view, name + "_2_partial.png");

                        yield return TapR(keyboard);
                        var miss = Solve(panel.Layout, false);
                        if (miss != null)
                        {
                            yield return Drag(mouse, view, panel, miss);
                            Assert.IsTrue(panel.Rules.EndpointsReached, name + " 漏点路线应到达终点");
                            Assert.IsFalse(panel.Solved, name + " 漏点不应成功");
                            StringAssert.Contains("金色标记", panel.Feedback, name + " 漏点提示应说明金色标记");
                        }
                        Capture(view, name + "_3_miss.png");

                        yield return TapR(keyboard);
                        yield return Drag(mouse, view, panel, solution);
                        Assert.IsTrue(panel.Solved, name + " 正确路线没有接通");
                        Assert.IsTrue(panel.RequiredMarkers.All(marker => marker.sharedMaterial.name == "ClockRequiredPassed"),
                            name + " 走过的必经点没有换成亮金");
                        Capture(view, name + "_4_success.png");
                    }
                    finally
                    {
                        panel.Close();
                        UnityEngine.Object.Destroy(panel.gameObject);
                    }
                    yield return null;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                UnityEngine.Object.Destroy(view.gameObject);
                UnityEngine.Object.Destroy(light.gameObject);
            }
        }

        static IEnumerator Drag(Mouse mouse, Camera view, GridLinePanel panel, IReadOnlyList<Vector2Int> path)
        {
            Vector2 position = default;
            for (int i = 0; i < path.Count; i++)
            {
                position = view.WorldToScreenPoint(panel.WorldNode(path[i]));
                if (i == 0)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
                    yield return null;
                }
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            yield return null;
        }

        static IEnumerator TapR(Keyboard keyboard)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        static void Capture(Camera view, string file)
        {
            const int width = 1440, height = 900;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var prior = view.targetTexture;
            var active = RenderTexture.active;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                view.targetTexture = target;
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, file), image.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = prior;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
            }
        }

        /// <summary>complete=false 时找一条到终点但漏掉某一必经点的路线，用作失败截图。</summary>
        static List<Vector2Int> Solve(GridLineLayout layout, bool complete)
        {
            var route = layout.Routes[0];
            var required = route.Required ?? Array.Empty<Vector2Int>();
            var allowed = layout.AllowedEdges?.Length > 0
                ? new HashSet<GridLineEdge>(layout.AllowedEdges)
                : new HashSet<GridLineEdge>(AllEdges(layout.Width, layout.Height));
            var path = new List<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            List<Vector2Int> found = null;

            bool Inside(Vector2Int node) =>
                node.x >= 0 && node.x <= layout.Width && node.y >= 0 && node.y <= layout.Height;

            bool Search(Vector2Int here)
            {
                path.Add(here);
                visited.Add(here);
                if (here == route.End)
                {
                    int missing = required.Count(point => !visited.Contains(point));
                    bool accept = complete ? missing == 0 : missing > 0;
                    if (accept)
                    {
                        found = new List<Vector2Int>(path);
                        path.RemoveAt(path.Count - 1);
                        visited.Remove(here);
                        return true;
                    }
                    path.RemoveAt(path.Count - 1);
                    visited.Remove(here);
                    return false;
                }
                var target = complete
                    ? required.Where(point => !visited.Contains(point))
                        .OrderBy(point => Math.Abs(point.x - here.x) + Math.Abs(point.y - here.y))
                        .Cast<Vector2Int?>().FirstOrDefault() ?? route.End
                    : route.End;
                foreach (var next in Directions
                             .Select(direction => here + direction)
                             .Where(next => Inside(next) && !visited.Contains(next) &&
                                            allowed.Contains(new GridLineEdge(here, next)))
                             .OrderBy(next => Math.Abs(next.x - target.x) + Math.Abs(next.y - target.y)))
                    if (Search(next)) return true;
                path.RemoveAt(path.Count - 1);
                visited.Remove(here);
                return false;
            }

            Search(route.Start);
            return found;
        }

        static IEnumerable<GridLineEdge> AllEdges(int width, int height)
        {
            for (int y = 0; y <= height; y++)
            for (int x = 0; x <= width; x++)
            {
                var node = new Vector2Int(x, y);
                if (x < width) yield return new GridLineEdge(node, node + Vector2Int.right);
                if (y < height) yield return new GridLineEdge(node, node + Vector2Int.up);
            }
        }
    }
}
#endif
