using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Group9.MVD.Editor
{
    public static class AlphaFoleyPreviewBake
    {
        const string Folder = "Assets/MVD/Audio/AlphaFoley/";
        const string ScenePath = "Assets/MVD/Scenes/Examples/AlphaFoleyPreview.unity";

        [MenuItem("Tools/Group 9/Assets/Build Alpha Foley Preview")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var mixer = Require<AudioMixer>("Assets/MVD/Audio/Immersive/TownSoundscape.mixer");
            var environment = mixer.FindMatchingGroups("Environment").Single();
            var interaction = mixer.FindMatchingGroups("Interaction").Single();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("听音位置").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BVUi.Hex("#161A1C");
            camera.gameObject.AddComponent<AudioListener>();
            var panel = BVUi.CreateCanvas(null, "α0.1 音效试听");
            var title = BVUi.Txt(panel.transform, "Title", "α0.1 音效试听", 58, BVUi.Hex("#E9E0CD"), TextAnchor.MiddleCenter);
            BVUi.Place(title.rectTransform, new Vector2(.5f, .5f), new Vector2(900, 90), new Vector2(0, 440));
            var desc = BVUi.Txt(panel.transform, "Instructions", "单击播放。循环音可以叠加，按下方按钮停止。", 25,
                BVUi.Hex("#B3AEA0"), TextAnchor.MiddleCenter);
            BVUi.Place(desc.rectTransform, new Vector2(.5f, .5f), new Vector2(1050, 45), new Vector2(0, 363));
            var stop = ButtonAt(panel.transform, "StopAll", "全部停止", 0, -382);

            Add("PhoneRatchet", "拨盘齿声", 0, 0, interaction, .90f);
            Add("PhoneExchange", "接通铃", 0, 1, interaction, 1f);
            Add("TerminalContact", "端子触碰", 0, 2, interaction, .55f);
            Add("TerminalLatch", "锁舌复位", 0, 3, interaction, .60f);
            Add("ClockThreeChimes", "巨钟三响", 0, 4, environment, .84f);
            Add("ClockMechanism", "巨钟机构 · 循环", 0, 5, environment, .48f, true);

            for (int i = 1; i <= 4; i++)
            {
                Add("WoodStep" + i, "木地板 " + i, 1, i - 1, interaction, .57f);
                Add("StoneStep" + i, "石板路 " + i, 2, i - 1, interaction, .54f);
            }
            Add("RoomAir", "室内底噪 · 循环", 1, 4, environment, 1f, true);
            Add("WorkshopAir", "工坊机器 · 循环", 2, 4, environment, .75f, true);
            Add("OpenAir", "室外干风 · 循环", 2, 5, environment, .86f, true);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("音效试听场景未能保存。");
            Debug.Log("[AlphaFoley] Audition scene saved.");

            void Add(string id, string label, int column, int row, AudioMixerGroup group, float volume, bool loop = false)
            {
                var button = ButtonAt(panel.transform, id, label, (column - 1) * 400, 260 - row * 97);
                var source = button.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = Require<AudioClip>(Folder + id + ".wav");
                source.loop = loop;
                source.volume = volume;
                source.outputAudioMixerGroup = group;
                UnityEventTools.AddPersistentListener(button.onClick, source.Play);
                UnityEventTools.AddPersistentListener(stop.onClick, source.Stop);
            }
        }

        static Button ButtonAt(Transform parent, string id, string label, float x, float y)
        {
            var button = BVUi.Btn(parent, id, null, null, label, 30, BVUi.Hex("#E9E0CD"), BVUi.Hex("#333735"));
            BVUi.Place((RectTransform)button.transform, new Vector2(.5f, .5f), new Vector2(350, 72), new Vector2(x, y));
            return button;
        }

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
    }
}
