using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    static partial class ChurchStep12Layout
    {
        static void CarveStatue(Transform statue)
        {
            if (!statue) throw new InvalidOperationException("教堂内室缺少神像锚点。");
            foreach (Transform child in statue.Cast<Transform>().ToArray()) Delete(child);
            statue.localRotation = Quaternion.identity;
            statue.localScale = Vector3.one;
            // 全身风化石像：Poly Haven gothic_statue（CC0），袍服/头冠/锁链/书与剑，
            // 深色苔石质感；胸像和程序化人形都不再使用。
            const string angel = "Assets/Art/Props/PolyHaven/gothic_statue/gothic_statue_1k.fbx";
            Vector3 at = statue.position;
            Box(statue, "Statue pedestal", at + new Vector3(0f, .43f, 0f), new Vector3(.82f, .86f, .62f),
                ChurchMaterial("Stone_DressedEdges"));
            Box(statue, "Statue pedestal cap", at + new Vector3(0f, .875f, 0f), new Vector3(.92f, .06f, .72f),
                ChurchMaterial("Stone_DressedEdges"));
            var holder = Node(statue, "Gothic statue", Vector3.zero);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Need<GameObject>(angel), holder);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(-90f, 180f, 0f);   // FBX 是 Z-up：先绕 X 立起来
            Physics.SyncTransforms();
            var bounds = model.GetComponentInChildren<Renderer>().bounds;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            float fit = 1.95f / Mathf.Max(.001f, bounds.size.y);
            model.transform.localScale *= fit;
            Physics.SyncTransforms();
            bounds = model.GetComponentInChildren<Renderer>().bounds;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            model.transform.position += holder.position - new Vector3(bounds.center.x, bounds.min.y - .90f, bounds.center.z);
            const string tex = "Assets/Art/Props/PolyHaven/gothic_statue/gothic_statue_1k.fbm/";
            var material = Glass("Gothic statue weathered stone", "#3E443D");
            material.DisableKeyword("_EMISSION");
            material.SetColor("_BaseColor", new Color(.42f, .45f, .40f));
            material.SetTexture("_BaseMap", Need<Texture2D>(tex + "gothic_statue_diff_1k.jpg"));
            material.SetTexture("_BumpMap", Need<Texture2D>(tex + "gothic_statue_nor_gl_1k.jpg"));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", .18f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;
        }

        static Mesh Drapery()
        {
            return RoundSurface("Carved robe", 128, 76, (angle, t) =>
            {
                float h = 1.86f * t;
                float broad = .31f - .13f * Mathf.SmoothStep(0f, 1f, t) + .105f * Mathf.Exp(-Mathf.Pow((t - .87f) / .11f, 2f));
                float tapered = Mathf.Lerp(1f, .55f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.9f, 1f, t)));
                float shaped = broad * tapered;
                float folds = Mathf.Sin(8f * angle + 1.2f * t + .4f * Mathf.Sin(11 * t));
                float fine = Mathf.Sin(15f * angle - 5.3f * t) * .0045f;
                float radius = shaped + (.012f + .016f * (1f - t)) * folds + fine;
                return new Vector3(Mathf.Cos(angle) * radius, h, Mathf.Sin(angle) * radius * .72f + .021f * t);
            });
        }

        static Mesh Hood()
        {
            const int Around = 100;
            const int Layers = 36;
            return RoundSurface("Carved hood", Around, Layers, (angle, t) =>
            {
                float opening = Mathf.Lerp(.18f, .15f, Mathf.SmoothStep(0f, 1f, t));
                float x = Mathf.Cos(angle) * opening * Mathf.Lerp(1f, .14f, Mathf.Pow(t, 1.6f));
                float y = 1.90f + Mathf.Sin(angle) * .241f * Mathf.Lerp(1f, .10f, Mathf.Pow(t, 1.6f))
                    + .146f * Mathf.Sin(t * 2.2f);
                float z = -.174f + Mathf.Sin(t * Mathf.PI * .5f) * .30f + .015f * Mathf.Sin(angle * 3f) * (1f - t);
                // 顶端收拢，正面留出真实凹口，脸位于帽沿后方。
                return new Vector3(x, Mathf.Min(2.25f, y), z);
            });
        }

        static Mesh Sleeve(float side)
        {
            return RoundSurface("Draped sleeve", 52, 42, (angle, t) =>
            {
                Vector3 from = new Vector3(.23f * side, 1.61f, .002f);
                Vector3 to = new Vector3(.054f * side, 1.43f, -.215f);
                Vector3 bend = new Vector3(.092f * side, -.19f, -.036f) * Mathf.Sin(Mathf.PI * t);
                Vector3 axis = (to - from).normalized;
                Vector3 across = Vector3.Cross(axis, Vector3.up).normalized;
                Vector3 tilt = Vector3.Cross(axis, across);
                float radius = Mathf.Lerp(.118f, .041f, t) + .012f * Mathf.Sin(7f * angle + t * 4f);
                return Vector3.Lerp(from, to, t) + bend + (across * Mathf.Sin(angle) + tilt * Mathf.Cos(angle)) * radius;
            });
        }

        static Mesh StoneOval(string name, Vector3 center, Vector3 radius) => RoundSurface(name, 36, 20, (angle, t) =>
        {
            float height = t * Mathf.PI;
            float rim = Mathf.Sin(height);
            return center + Vector3.Scale(radius, new Vector3(Mathf.Cos(angle) * rim, -Mathf.Cos(height), Mathf.Sin(angle) * rim));
        });

        static Mesh RoundSurface(string name, int sides, int rings, Func<float, float, Vector3> section)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int layer = 0; layer <= rings; layer++)
                for (int side = 0; side <= sides; side++)
                {
                    float t = layer / (float)rings;
                    float u = side / (float)sides;
                    vertices.Add(section(u * Mathf.PI * 2f, t));
                    uv.Add(new Vector2(u, t));
                    if (layer == 0 || side == 0) continue;
                    int i = layer * (sides + 1) + side;
                    triangles.AddRange(new[] { i, i - (sides + 1), i - 1, i - 1, i - (sides + 1), i - (sides + 2) });
                }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        static void BakeMesh(string name, Transform statue, Material material, params Mesh[] parts)
        {
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(parts.Select(part => new CombineInstance { mesh = part }).ToArray(), true, false);
            foreach (var part in parts) Object.DestroyImmediate(part);
            string path = "Assets/MVD/Prefabs/AlphaChurch/Church Statue " + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, path);
            var child = Node(statue, name, Vector3.zero);
            child.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
