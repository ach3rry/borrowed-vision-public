using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>住宅可见道具修复：抽屉内容不再两份一样、衣帽架布料换成深色粗呢、门口木桶只留完整桶。</summary>
    public static class ResidencePropRepair
    {
        const string Home = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";
        const string Town = "Assets/MVD/Scenes/Town.unity";
        const string BarrelPrefab = "Assets/Art/Props/Tavern/Prefabs/PolyHaven_wooden_barrels_01.prefab";
        const string FabricMat = "Assets/MVD/MechanicHomeLab/Textures/Residence/RepairCoatFabric.mat";

        [MenuItem("Tools/Group 9/住宅/修复抽屉内容与衣帽架")]
        public static void FixHomeProps()
        {
            var root = PrefabUtility.LoadPrefabContents(Home);
            try
            {
                FixDrawers(root);
                FixCoat(root);
                FinishChimney(root);
                ResidenceTextiles.Apply(root);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Home))
                    throw new System.IO.IOException("无法保存维修师住宅 Prefab。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[ResidenceProp] HOME_PROPS_FIXED");
        }

        public static void BakeChimney()
        {
            using(var scope=new PrefabUtility.EditPrefabContentsScope(Home))
                FinishChimney(scope.prefabContentsRoot);
            AssetDatabase.SaveAssets();
            Debug.Log("CHIMNEY_SAVED");
        }

        static void FinishChimney(GameObject root)
        {
            const string folder="Assets/MVD/MechanicHomeLab/Meshes/";
            var shell=root.transform.Find("Building/Shell");
            var source=AssetDatabase.LoadAllAssetsAtPath(folder+"Home_C.asset").OfType<Mesh>().Single(m=>m.name=="Shell");
            var mesh=UnityEngine.Object.Instantiate(source);
            mesh.name="Residence shell";
            var vertices=mesh.vertices.ToList();
            var normals=mesh.normals.ToList();
            var uv=mesh.uv.ToList();
            var faces=new List<int>();
            var original=mesh.GetTriangles(0);
            // 顶部只留天花板，背面由原墙封闭，正面上半段由 Interior 的灰泥面封闭。
            int removed=0;
            for(int i=0;i<original.Length;i+=3)
            {
                int a=original[i], b=original[i+1], c=original[i+2];
                var center=(vertices[a]+vertices[b]+vertices[c])/3;
                if(center.z>5.8f && center.z<6.5f && center.x>5.43f && center.x<5.81f)
                {
                    var normal=normals[a];
                    if((normal.y>.99f && center.y>3.09f) || normal.x>.99f)
                    {
                        removed++;
                        continue;
                    }
                    if(normal.x<-.99f && center.y>.76f && center.x<5.45f)
                    {
                        foreach(int k in new[]{a,b,c})
                            if(vertices[k].y>3) vertices[k]=new Vector3(5.44f,.82f,vertices[k].z);
                    }
                }
                faces.Add(a); faces.Add(b); faces.Add(c);
            }
            if(removed!=22) throw new InvalidOperationException("烟囱网格分组变化 "+removed);
            foreach(bool near in new[]{true,false})
            {
                int start=vertices.Count;
                foreach(float y in new[]{0f,3.1f})
                foreach(float x in new[]{5.4385f,5.8f})
                {
                    vertices.Add(new Vector3(x,y,near?5.8f:6.5f));
                    normals.Add(near?Vector3.back:Vector3.forward);
                    uv.Add(new Vector2(x,y)/2.4f);
                }
                foreach(int index in near?new[]{0,2,1,1,2,3}:new[]{0,1,2,1,3,2}) faces.Add(start+index);
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            const string path=folder+"Residence shell.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!saved) { AssetDatabase.CreateAsset(mesh,path); saved=mesh; }
            else
            {
                EditorUtility.CopySerialized(mesh,saved);
                EditorUtility.SetDirty(saved);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            shell.GetComponent<MeshFilter>().sharedMesh=saved;
            var volume=shell.Find("Chimney solid");
            if(!volume)
            {
                volume=new GameObject("Chimney solid",typeof(BoxCollider)).transform;
                volume.SetParent(shell,false);
            }
            volume.localPosition=new Vector3(5.62f,1.55f,6.15f);
            volume.GetComponent<BoxCollider>().size=new Vector3(.36f,3.1f,.7f);
        }

        [MenuItem("Tools/Group 9/城镇/修复木桶组")]
        public static void FixBarrels()
        {
            var scene = EditorSceneManager.OpenScene(Town, OpenSceneMode.Single);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(BarrelPrefab);
            if (!template) throw new System.IO.FileNotFoundException("缺木桶 Prefab。", BarrelPrefab);
            var groups = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(node => node.name == "CC0_wooden_barrels_01").ToArray();
            int replaced = 0;
            foreach (var group in groups)
            {
                var position = group.position;
                var rotation = group.rotation;
                var scale = group.localScale;
                UnityEngine.Object.DestroyImmediate(group.gameObject);
                var clean = (GameObject)PrefabUtility.InstantiatePrefab(template);
                clean.name = "CC0_wooden_barrels_01";
                clean.transform.SetPositionAndRotation(position, rotation);
                clean.transform.localScale = scale;
                foreach (var piece in clean.GetComponentsInChildren<Transform>(true).ToArray())
                    if (piece != clean.transform && piece.name.Contains("piece")) UnityEngine.Object.DestroyImmediate(piece.gameObject);
                Physics.SyncTransforms();
                // 桶底落在原组最低点，不再半个桶埋进地面。
                var renderers = clean.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                    clean.transform.position += Vector3.up * (position.y - bounds.min.y);
                }
                replaced++;
            }
            if (replaced == 0) Debug.LogWarning("[ResidenceProp] 没找到 CC0_wooden_barrels_01");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ResidenceProp] BARRELS_FIXED " + replaced);
        }

        [MenuItem("Tools/Group 9/城镇/清理酒馆门口重叠门头")]
        public static void FixTavernEntrance()
        {
            var scene = EditorSceneManager.OpenScene(Town, OpenSceneMode.Single);
            int removed = 0;
            foreach (var path in new[]
                     {
                         "ArtOverrides/P0_BasementBar/DoorHeader",
                         "ArtOverrides/P0_BasementBar/TavernInterior/DoorHead",
                     })
            {
                var old = GameObject.Find(path);
                if (old == null) continue;
                UnityEngine.Object.DestroyImmediate(old);
                removed++;
            }
            if (removed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[ResidenceProp] TAVERN_DOORHEAD_FIXED " + removed);
            }
            else Debug.LogWarning("[ResidenceProp] 没找到重叠门头");
        }

        static void FixDrawers(GameObject root)
        {
            var drawers = root.GetComponentsInChildren<ResidenceFixture>(true)
                .Where(fixture => fixture.OpenPrompt == "拉开工作台抽屉" && fixture.Moving)
                .OrderBy(fixture => fixture.Moving.position.x)
                .ThenBy(fixture => fixture.Moving.position.z)
                .ToArray();
            for (int i = 0; i < drawers.Length; i++)
            {
                var parts = drawers[i].Moving.GetComponentsInChildren<Transform>(true);
                foreach (var part in parts)
                {
                    string name = part.name;
                    bool hide = (i % 3) switch
                    {
                        0 => name.Contains("pliers"),
                        1 => name.Contains("flathead_screwdriver") || name.Contains("combination_wrench"),
                        _ => !name.Contains("flathead_screwdriver"),
                    };
                    if (hide) part.gameObject.SetActive(false);
                }
            }
            Debug.Log("[ResidenceProp] drawers=" + drawers.Length);
        }

        static void FixCoat(GameObject root)
        {
            var coat = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(node => node.name == "Coat stand and work apron");
            if (coat == null) { Debug.LogWarning("[ResidenceProp] 找不到衣帽架"); return; }
            var renderer = coat.GetComponent<Renderer>();
            if (renderer == null) return;
            var fabric = AssetDatabase.LoadAssetAtPath<Material>(FabricMat);
            if (!fabric)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/MVD/MechanicHomeLab/Textures/Residence/rough_linen_nometal.png");
                fabric = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RepairCoatFabric" };
                if (texture) fabric.SetTexture("_BaseMap", texture);
                fabric.color = new Color(.20f, .21f, .17f);
                fabric.SetFloat("_Smoothness", .12f);
                fabric.SetFloat("_Metallic", 0f);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FabricMat));
                AssetDatabase.CreateAsset(fabric, FabricMat);
            }
            var materials = renderer.sharedMaterials;
            if (materials.Length >= 5)
            {
                materials[3] = fabric;   // Canvas
                materials[4] = fabric;   // Blanket / apron
                renderer.sharedMaterials = materials;
            }
        }
    }
}
