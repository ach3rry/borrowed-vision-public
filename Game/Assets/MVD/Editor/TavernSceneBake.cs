using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 正式候选地图 LayoutB 里的酒馆接线：环境声（S09.ES01–04）与钢琴 30 秒低音补奏谱（S07.MS01）。
    /// 场景是生成/手工混合维护的；这里只增量补节点与引用，重复运行结果一致。
    /// </summary>
    public static class TavernSceneBake
    {
        const string LayoutB = "Assets/MVD/Scenes/Town.unity";
        const string V03 = "Assets/MVD/Scenes/Town_MVD_V03.unity";
        const string ClipRoot = "Assets/Art/Audio/Tavern/";

        [MenuItem("Tools/Group 9/Tavern/Wire LayoutB Tavern Audio + Piano")]
        public static void WireLayoutB()
        {
            ImportSettings();
            var scene = EditorSceneManager.OpenScene(LayoutB, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar") ?? GameObject.Find("P0_BasementBar");
            if (hall == null) throw new InvalidOperationException("LayoutB 缺 P0_BasementBar。");
            WireAmbience(hall.transform);
            WirePiano();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 LayoutB。");
            Debug.Log("[TavernScene] LayoutB 酒馆音频与钢琴已接线。");
        }

        [MenuItem("Tools/Group 9/Tavern/Wire V03 Tavern Audio")]
        public static void WireV03()
        {
            ImportSettings();
            var scene = EditorSceneManager.OpenScene(V03, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar") ?? GameObject.Find("P0_BasementBar");
            if (hall == null) throw new InvalidOperationException("V03 缺 P0_BasementBar。");
            WireAmbience(hall.transform);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 V03。");
            Debug.Log("[TavernScene] V03 酒馆音频已接线。");
        }

        internal static void WireAmbience(Transform hall)
        {
            var root = hall.Find("TavernAudio");
            if (root == null)
            {
                root = new GameObject("TavernAudio").transform;
                root.SetParent(hall, false);
            }
            var ambience = root.GetComponent<TavernAmbience>() ?? root.gameObject.AddComponent<TavernAmbience>();
            ambience.RoomTone = Clip("S09_ES01_724652_TSP-Talk");
            ambience.Drip = Clip("S09_ES02_466559_spanrucker");
            ambience.FloorCreak = Clip("S09_ES03_506660_Rudmer_Rotteveel");
            ambience.DoorCreak = Clip("S09_ES04_817035_Vein_Adams");
            ambience.ToneVolume = ambience.DripVolume = ambience.CreakVolume = 0f;
            var bounds = HallBounds(hall);
            ambience.DripPoints = new[]
            {
                hall.InverseTransformPoint(new Vector3(bounds.min.x + .9f, bounds.max.y - .9f, bounds.min.z + .9f)),
                hall.InverseTransformPoint(new Vector3(bounds.max.x - .9f, bounds.max.y - 1.05f, bounds.max.z - .9f)),
            };
            EditorUtility.SetDirty(ambience);
            Debug.Log($"[TavernScene] 环境声 {hall.name}：底噪 {ambience.RoomTone?.name}，滴水点 {ambience.DripPoints.Length}，厅包围盒 {bounds.size}");
        }

        static void WirePiano()
        {
            var piano = UnityEngine.Object.FindAnyObjectByType<UprightPiano>(FindObjectsInactive.Include);
            if (piano == null) { Debug.LogWarning("[TavernScene] 场景里没有 UprightPiano，钢琴谱未接。"); return; }
            var challenge = piano.GetComponent<PianoBassChallenge>() ?? piano.gameObject.AddComponent<PianoBassChallenge>();
            challenge.Piano = piano;
            challenge.UseTavernScore();
            EditorUtility.SetDirty(challenge);
            EditorUtility.SetDirty(piano);
            Debug.Log($"[TavernScene] 钢琴 {piano.name}：30 秒谱 {challenge.RoundDuration}s，低音目标 {challenge.Bass.Length} 个，容差 {challenge.Tolerance}");
        }

        static Bounds HallBounds(Transform hall)
        {
            var renderers = hall.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            if (renderers.Length == 0) return new Bounds(hall.position, Vector3.one);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static AudioClip Clip(string name)
        {
            var path = ClipRoot + name + ".ogg";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            return clip ? clip : throw new FileNotFoundException("找不到酒馆环境音。", path);
        }

        static void ImportSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { ClipRoot.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;
                var settings = importer.defaultSampleSettings;
                bool changed = false;
                var wanted = path.Contains("ES01") ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                if (settings.loadType != wanted) { settings.loadType = wanted; changed = true; }
                if (settings.compressionFormat != AudioCompressionFormat.Vorbis) { settings.compressionFormat = AudioCompressionFormat.Vorbis; changed = true; }
                if (!importer.forceToMono) { importer.forceToMono = true; changed = true; }
                if (changed) { importer.defaultSampleSettings = settings; importer.SaveAndReimport(); }
            }
        }
    }
}
