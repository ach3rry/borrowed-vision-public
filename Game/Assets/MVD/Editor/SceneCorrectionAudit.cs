using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class SceneCorrectionAudit
    {
        public const string Output = "Documentation/SceneCorrectionV03/";
        public static void Baseline()
        {
            Directory.CreateDirectory(Output + "GateA");
            EditorSceneManager.OpenScene(TownMVDGenerator.MvdScene);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null || game.Player == null || game.Door == null || game.Perspectives.Bridge == null || game.Perspectives.Alcove == null)
                throw new System.InvalidOperationException("基线场景缺少玩法引用。");
            var table = new StringBuilder("# Gate A 当前对象与玩法引用\n\n| 对象 | 位置 | 子对象数 | Collider数 | 运行组件 |\n|---|---|---|---|---|\n");
            foreach (string id in new[] { "GeneratedTown", "ArtOverrides", "Player", "npc_station_master", "npc_archivist", "A_Bridge", "B_Alcove", "NonB_AlcoveSeal", "archive_front_door", "final_trigger", "StationBuilding_Root", "ArchiveBuilding_Root", "Observatory_Root" })
            {
                var t = System.Array.Find(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include), x => x.name == id);
                if (t == null) throw new System.InvalidOperationException("对象缺失：" + id);
                string scripts = string.Join(", ", System.Array.ConvertAll(t.GetComponents<MonoBehaviour>(), x => x == null ? "MISSING" : x.GetType().Name));
                table.AppendLine($"| {id} | {t.position} | {t.GetComponentsInChildren<Transform>(true).Length} | {t.GetComponentsInChildren<Collider>(true).Length} | {scripts} |");
            }
            table.AppendLine("\n现有存档行为：本次运行内状态，跌落保持；未发现跨会话磁盘读档功能。后续保留此行为，不把场景重载称为磁盘读档。\n");
            table.AppendLine("材质和渲染：PC Quality URP；现有地面、站房、三家北侧门面和档案楼均为 Primitive 组合，档案立面缺少分节层次。\n");
            File.WriteAllText(Output + "GateA/ObjectInventory.md", table.ToString());
            var go = new GameObject("AuditTopCamera");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(new Vector3(0, 180, 12), Quaternion.Euler(90, 0, 0));
            cam.orthographic = true;
            cam.orthographicSize = 62;
            cam.farClipPlane = 400;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.35f, .4f, .43f);
            Capture(cam, Output + "GateA/00_BaselineTop.png");
            Object.DestroyImmediate(go);
            Debug.Log("V03_GATE_A_AUDIT_PASS");
        }
        public static void Capture(Camera cam, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var rt = new RenderTexture(1920, 1080, 24);
            var before = RenderTexture.active;
            var oldTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            cam.targetTexture = oldTarget;
            RenderTexture.active = before;
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(rt);
        }
    }
}
