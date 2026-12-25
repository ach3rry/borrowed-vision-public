using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 酒馆南墙砖皮收到梯井侧墙里。砖皮原先一直铺到侧墙的内侧面，端面和梯井墙面落在同一个平面上，
    /// 被壁灯照亮的砖皮从墙面里透出来，两面梯井墙上各有一条竖的细线。数值和 P1TavernInterior.Alpha.AlphaSurfaces 一致，
    /// 可以重复执行。
    /// </summary>
    public static class TavernSouthBrickSkin
    {
        const string Scene = "Assets/MVD/Scenes/Town.unity";
        const string Interior = "ArtOverrides/P0_BasementBar/TavernInterior";
        // 西段 x[-23.85,-19.12]，东段 x[-16.88,-12.15]（酒馆局部坐标）。
        const float SkinWidth = 4.73f, WestCentre = -21.485f, EastCentre = -14.515f;

        [MenuItem("Tools/Group 9/Tavern/Recess South Brick Skin")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var interior = GameObject.Find(Interior)?.transform ?? throw new InvalidOperationException("Town 里找不到 " + Interior);
            var skins = interior.Cast<Transform>().Where(t => t.name == "Brick_S").ToArray();
            if (skins.Length != 2) throw new InvalidOperationException("酒馆陈设下的 Brick_S 应有 2 段，实际 " + skins.Length);
            foreach (var skin in skins)
            {
                bool west = skin.localPosition.x < -18f;
                var position = skin.localPosition;
                position.x = west ? WestCentre : EastCentre;
                skin.localPosition = position;
                var scale = skin.localScale;
                scale.x = SkinWidth;
                skin.localScale = scale;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 Town 场景。");
            Debug.Log("[TavernSouthBrickSkin] SKIN_RECESSED");
        }
    }
}
