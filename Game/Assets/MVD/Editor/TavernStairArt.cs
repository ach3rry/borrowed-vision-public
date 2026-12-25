using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Group9.MVD.Editor
{
    /// <summary>TV01 石阶模型只有 4 级，不适配 15 级梯井；把它的 4K 石材 PBR 用到现有踏步上，保留碰撞/净空。</summary>
    public static class TavernStairArt
    {
        const string TexDir = "Assets/Art/Props/RoomKit/Tavern/StairStone/";
        const string MatPath = "Assets/Art/Props/RoomKit/Tavern/StairStone/Stair_Stone.mat";
        [MenuItem("Tools/Group 9/Tavern/Apply Stone Stair Material")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (!hall) { Debug.LogError("[TSA] no hall"); return; }
            var material = Material();
            int n = 0;
            foreach (var r in hall.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("Stair") && !r.name.StartsWith("StairWall") && !r.name.StartsWith("StairGuard"))
                { r.sharedMaterial = material; n++; }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TSA] stone stairs material on {n} renderers");
        }
        static Material Material()
        {
            // 4K 石阶原图是碎砖拼贴，铺在 15 级梯井上噪声太大。改用酒馆统一的暖灰石色，
            // 只保留低对比的纹理和轻微粗糙度，和周围砖墙/木栏更协调。
            var calm = AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/Materials/Tavern/Roles/T_Stone.mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m == null)
            {
                m = new Material(calm ? calm.shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "Stair_Stone" };
                AssetDatabase.CreateAsset(m, MatPath);
            }
            if (calm) m.CopyPropertiesFromMaterial(calm);
            m.color = new Color(.36f, .335f, .30f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", .22f);
            m.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.4f));
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
