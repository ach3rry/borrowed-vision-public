using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    internal static class AlphaStreetFixtures
    {
        const string Industrial = "Assets/Art/Environment/Industrial/";
        const string Materials = "Assets/Art/Environment/EnvKit/Materials/";

        internal static void Apply(Transform root, Scene scene)
        {
            var art = scene.GetRootGameObjects().Single(item => item.name == BVBuilder.RootName).transform;
            var square = art.Find("LayoutB/Clock square streets");
            if (square == null) throw new InvalidOperationException("正式地图缺少钟表广场街屋。");
            AlignNorthRow(square);
            InstallBridge(root);
            // TownCompact 3.3：文字指路牌取消，方向引导交给环境构图与按需光尘（G）。
            InstallDrainage(root);
            InstallSmoke(root, square);
        }

        static void AlignNorthRow(Transform square)
        {
            var bookshop = square.Find("Bookshop street frontage");
            var grocery = square.Find("Grocery street frontage");
            if (bookshop == null || grocery == null) throw new InvalidOperationException("正式地图缺少书店或杂货铺立面。");
            // 实模的雨棚与柱脚都计入边界。街沿到书店约 1.3 m，西巷和主石阶在 x=15.2 以东。
            var bookBounds = P1RoomAssets.Bounds(bookshop.gameObject);
            var groceryBounds = P1RoomAssets.Bounds(grocery.gameObject);
            float width = bookBounds.size.x + groceryBounds.size.x;
            float measuredScale = Mathf.Min(1f, 18.44f / width);
            float westernEdge = -3.43f;
            foreach (var store in new[] { bookshop, grocery })
            {
                var scale = store.localScale;
                store.localScale = new Vector3(scale.x * measuredScale, scale.y, scale.z);
                var bounds = P1RoomAssets.Bounds(store.gameObject);
                store.position += new Vector3(westernEdge - bounds.min.x, 0f, .81f - bounds.min.z);
                westernEdge += bounds.size.x - .025f;
            }
        }

        static void InstallBridge(Transform root)
        {
            var bridge = Model(root, "StreetPipeBridge", new Vector3(.22f, 0f, -3.51f),
                Quaternion.Euler(0, 90, 0));
            foreach (string foot in new[] { "Anchor_GantryFootWest", "Anchor_GantryFootEast" })
            {
                Vector3 place = Anchor(bridge, foot).position + Vector3.up * 2.30f;
                var post = new GameObject("Gantry post collision");
                post.transform.SetParent(root, false);
                post.transform.position = place;
                post.AddComponent<BoxCollider>().size = new Vector3(.78f, 4.60f, .47f);
            }
        }

        static void InstallDrainage(Transform root)
        {
            foreach (float x in new[] { -14.9f, -6.4f, .95f, 6.15f, 13.6f, 20.3f })
                Model(root, "StreetGully", new Vector3(x, .082f, -5.32f), Quaternion.identity);
            var drain = (GameObject)PrefabUtility.InstantiatePrefab(
                Require<GameObject>(Industrial + "DrainSet.prefab"), root);
            drain.transform.SetPositionAndRotation(new Vector3(3.14f, .02f, -8.35f), Quaternion.Euler(0f, 180f, 0f));
            foreach (var collider in drain.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(collider);

            var template = Require<GameObject>(Industrial + "RoadModule.prefab");
            var lidParts = template.GetComponentsInChildren<MeshRenderer>()
                .Where(item => item.name.StartsWith("Road_Manhole", StringComparison.Ordinal)).ToArray();
            var lid = lidParts.Single(item => item.name == "Road_Manhole");
            var center = lid.transform.TransformPoint(lid.GetComponent<MeshFilter>().sharedMesh.bounds.center);
            foreach (var position in new[] { new Vector3(-5.98f, .069f, -2.62f), new Vector3(14.4f, .069f, -3.2f) })
            {
                var group = new GameObject("Road cast iron manhole").transform;
                group.SetParent(root, false);
                group.position = position;
                foreach (var original in lidParts)
                {
                    var copy = new GameObject(original.name);
                    copy.transform.SetParent(group, false);
                    copy.transform.SetLocalPositionAndRotation(original.transform.position - center, original.transform.rotation);
                    copy.transform.localScale = original.transform.lossyScale;
                    copy.AddComponent<MeshFilter>().sharedMesh = original.GetComponent<MeshFilter>().sharedMesh;
                    copy.AddComponent<MeshRenderer>().sharedMaterials = original.sharedMaterials;
                }
            }
        }

        static void InstallSmoke(Transform root, Transform square)
        {
            var clock = Object.FindAnyObjectByType<TownClockLandmark>();
            if (clock == null) throw new InvalidOperationException("工业烟气需要接入正式巨钟。");
            var stacks = square.GetComponentsInChildren<MeshRenderer>()
                .Where(item => item.name == "Chimney_PotLip0").ToArray();
            if (stacks.Length != 2) throw new InvalidOperationException("正式厂区应有两座带烟道的烟囱。");
            var material = Require<Material>("Assets/MVD/Art/Materials/P0_DustSmoke.mat");
            for (int i = 0; i < stacks.Length; i++)
            {
                var bounds = stacks[i].bounds;
                var flue = new GameObject("Factory chimney smoke");
                flue.transform.SetParent(root, false);
                flue.transform.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                flue.transform.rotation = Quaternion.LookRotation(new Vector3(1f, .90f, .15f));
                var smoke = flue.AddComponent<ParticleSystem>();
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                smoke.useAutoRandomSeed = false;
                smoke.randomSeed = 781u + (uint)i;
                var main = smoke.main;
                main.playOnAwake = false;
                main.prewarm = true;
                main.duration = 14;
                main.startLifetime = new ParticleSystem.MinMaxCurve(11f, 14f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.05f, 1.34f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.14f, 1.6f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                main.maxParticles = 96;
                var shape = smoke.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.radius = .14f;
                shape.angle = 11f;
                var life = smoke.colorOverLifetime;
                life.enabled = true;
                var blend = new Gradient();
                blend.SetKeys(
                    new[] { new GradientColorKey(new Color(.71f, .70f, .67f), 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(.08f, 0f), new GradientAlphaKey(.43f, .18f),
                        new GradientAlphaKey(.27f, .55f), new GradientAlphaKey(0f, 1f) });
                life.color = blend;
                var growth = smoke.sizeOverLifetime;
                growth.enabled = true;
                growth.size = new ParticleSystem.MinMaxCurve(3.3f, AnimationCurve.EaseInOut(0f, .23f, 1f, 1f));
                var renderer = smoke.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                flue.AddComponent<TownChimneySmoke>().Clock = clock;
            }
        }

        static Transform Model(Transform parent, string name, Vector3 point, Quaternion rotation)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(Industrial + name + ".fbx"), parent);
            model.transform.SetPositionAndRotation(point, rotation);
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) throw new InvalidOperationException(name + " 缺少 FBX 材质槽。");
                    materials[i] = Require<Material>(Materials + materials[i].name.Split('.')[0] + ".mat");
                }
                renderer.sharedMaterials = materials;
            }
            return model.transform;
        }

        static Transform Anchor(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>().Single(item => item.name == name);

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("街区资产缺失。", path);
    }
}
