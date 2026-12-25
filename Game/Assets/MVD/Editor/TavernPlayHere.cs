using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 想直接进酒馆试玩：菜单 → Tools/Group 9/Tavern/Play From Tavern，进 Play 后约 2 秒会把你放在酒馆门口内，
    /// 模式切到 Explore。等 2 秒是因为主线导演进场时会先按 StartAtHome 把玩家搬回住所，等它落定再放。
    /// 只在编辑器里用，不影响正式开局流程与存档。
    /// </summary>
    [InitializeOnLoad]
    public static class TavernPlayHere
    {
        const string Key = "Group9.Tavern.PlayHere";
        static readonly Vector3 Landing = new Vector3(10f, -2.7f, -3.2f);   // 厅内 (6,1.2)：门口内两步
        static readonly Vector3 Look = new Vector3(10.3f, -1.6f, 3.2f);

        static TavernPlayHere()
        {
            if (EditorApplication.isPlaying) EditorApplication.update += Watch;
        }

        [MenuItem("Tools/Group 9/Tavern/Play From Tavern")]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Drop();
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.update -= Watch;
            EditorApplication.update += Watch;
            EditorApplication.EnterPlaymode();
        }

        static void Watch()
        {
            if (!EditorApplication.isPlaying)
            {
                if (SessionState.GetBool(Key, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                    EditorApplication.update -= Watch;
                return;
            }
            if (!SessionState.GetBool(Key, false))
            {
                EditorApplication.update -= Watch;
                return;
            }
            if (Time.time < 2f) return;          // 等主线导演的进场黑场与 StartAtHome 搬位结束
            Drop();
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Watch;
        }

        static void Drop()
        {
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null || game.Player == null) return;
            var player = game.Player;
            game.SetMode(GameplayMode.Explore);
            player.enabled = true;
            var eye = Landing + Vector3.up * 1.65f;
            var dir = Look - eye;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Place(Landing, yaw);
            player.RestoreLook(pitch);
            Debug.Log("[TavernPlay] 已放到酒馆门口：WASD 走，E 交互，Esc 暂停");
        }
    }
}
