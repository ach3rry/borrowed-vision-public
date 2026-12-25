using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// TownCompact 紧凑化施工（开发包 §3，审查指令 6）：把维修师住所整体迁到巨钟广场西南，
    /// 门口↔巨钟从 56.6m 压到目标 10-15m。同一批内完成：搬迁 → 同步出生/重生 → 重烘导航 → 集成验收。
    /// 卫星对象（电话/线索锚点/出生点/工作灯）若不是住宅子树则按同一位移搬运；住宅子树自动跟随。
    /// -executeMethod Group9.MVD.Editor.TownCompactMove.Run
    /// </summary>
    public static class TownCompactMove
    {
        static readonly Vector3 NewEntry = new Vector3(24f, .1f, 10f);
        static readonly string[] Satellites =
        {
            "Anchor_Phone", "Anchor_Clue_Aries", "Anchor_Clue_Libra", "Anchor_Clue_Aquarius",
            "Anchor_Spawn", "HomeWorkbenchLamp",
        };

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            var residence = Object.FindAnyObjectByType<RepairmanResidence>();
            if (residence == null || residence.Entry == null) throw new System.InvalidOperationException("场景缺 RepairmanResidence/Entry。");
            var homeGo = GameObject.Find("Alpha_RepairmanHouse");
            if (homeGo == null) throw new System.InvalidOperationException("场景缺 Alpha_RepairmanHouse。");
            var home = homeGo.transform;

            var oldEntry = residence.Entry.position;
            var delta = new Vector3(NewEntry.x - oldEntry.x, 0f, NewEntry.z - oldEntry.z);
            home.position += delta;
            Debug.Log($"[Compact] 住宅位移 {delta:F1}，Entry {oldEntry:F1} → {residence.Entry.position:F1}");

            // 卫星对象：住宅子树外的按同位移搬；子树内的已跟随，跳过。
            int moved = 0;
            foreach (var name in Satellites)
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (t.name != name || t.IsChildOf(home)) continue;
                    t.position += delta;
                    moved++;
                }
            Debug.Log($"[Compact] 卫星对象搬运 {moved} 个。");

            // 出生/重生链路同步：game 序列化字段 + 场景级 story spawn + 玩家落位。
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var spawn = residence.Spawn.position;
            float yaw = residence.Spawn.eulerAngles.y;
            if (game != null)
            {
                game.RespawnPoint = spawn;
                game.RespawnYaw = yaw;
            }
            var storySpawn = GameObject.Find("Alpha story spawn");
            if (storySpawn != null) storySpawn.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, yaw, 0f));
            var player = game != null ? game.Player : null;
            if (player != null) player.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, yaw, 0f));

            bool saved = EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Compact] 场景保存={saved}，新出生点 {spawn:F1}");

            // 重烘导航（门口补链在新入口动态推导）+ 集成验收截图，同一批完成。
            TownGuidanceBake.Run();
            IntegrationBatch.RunAll();
        }
    }
}
