using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Timeline;

namespace Group9.MVD.Editor
{
    public static class EndingBookBake
    {
        const string Folder = "Assets/MVD/Resources/UI/Ending/";
        const string Preview = "Assets/MVD/Scenes/EndingPreview.unity";

        [MenuItem("Tools/Group 9/Ending/Preview")]
        public static void PreviewEnding()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Preview);
            EditorApplication.isPlaying = true;
        }

        public static void Build()
        {
            // 重新生成：Unity -batchmode -executeMethod Group9.MVD.Editor.EndingBookBake.Build
            // Timeline 的 ScheduleRuntimeClip 会用 easeIn/easeOut 做淡入淡出权重；EndingIllustration.Voice 还会
            // 叠加自己的包络并把 Town wind 开场 5 秒整段让掉（去掉开场「刷」的风声）。改音轨名 / 时长要同步它。
            var script = AlphaStoryBake.BuildEnding();
            var path = Folder + "Storybook.playable";
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
            if (!timeline)
            {
                timeline = ScriptableObject.CreateInstance<TimelineAsset>();
                AssetDatabase.CreateAsset(timeline,path);
                var visual = timeline.CreateTrack<PlayableTrack>(null,"绘本");
                void Shot(EndingShot.View view,double start,double duration,Vector2 window,Rect[] frames)
                {
                    var clip = visual.CreateClip<EndingShot>();
                    clip.start = start;
                    clip.duration = duration;
                    clip.displayName = view.ToString();
                    var data = (EndingShot)clip.asset;
                    data.Scene = view;
                    data.Window = window;
                    data.Frames = frames;
                    for(int i=0;i<3;i++)
                    {
                        string file = Folder + view + i + ".png";
                        data.Plates[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(file) ?? throw new FileNotFoundException(file);
                    }
                    EditorUtility.SetDirty(data);
                }
                Rect Town(float x,float y,float w) => new Rect(x,y,w,w*941/1672);
                Rect Wide(float x,float y,float w) => new Rect(x,y,w,w*941/1671);
                var town = Town(-100.125f,-149.395f,1748.208f);
                Shot(EndingShot.View.Town,0,13,new Vector2(1589.28f,624.96f),new[]{
                    town,Town(-121.143f,-156.375f,1772.047f),Town(-142.162f,-163.355f,1795.886f),
                    town,Town(-156.175f,-168.009f,1811.779f),Town(-212.224f,-186.622f,1875.35f),
                    town,Town(-188.199f,-177.315f,1843.565f),Town(-276.274f,-205.236f,1938.922f)});
                var factory = Wide(-54.868f,-188.912f,1954.178f);
                var window = new Vector2(1892,744);
                Shot(EndingShot.View.Factory,13,15,window,new[]{
                    factory,Wide(-65.611f,-191.394f,1963.061f),Wide(-76.355f,-193.876f,1971.944f),
                    factory,Wide(-80.355f,-195.376f,1971.944f),Wide(-105.842f,-201.84f,1989.709f),
                    factory,Wide(-101.842f,-201.84f,1989.709f),Wide(-148.815f,-214.768f,2025.239f)});
                var last = Wide(0,-119.04f,1892);
                Shot(EndingShot.View.Clock,28,17,window,new[]{
                    Wide(-3.406f,0,2005.52f),Wide(-1.09f,-80.947f,1928.326f),last,
                    Wide(-6.811f,0,2119.04f),Wide(-2.18f,-80.947f,1964.653f),last,
                    Wide(-10.217f,0,2232.56f),Wide(-3.269f,-80.947f,2000.979f),last});
                void Audio(string name,string file,double start,double seconds)
                {
                    var track = timeline.CreateTrack<AudioTrack>(null,name);
                    var sound = AssetDatabase.LoadAssetAtPath<AudioClip>(file) ?? throw new FileNotFoundException(file);
                    var clip = track.CreateClip(sound);
                    clip.start=start;
                    clip.duration=seconds;
                    clip.easeInDuration=1.8;
                    clip.easeOutDuration=2.6;
                    ((AudioPlayableAsset)clip.asset).loop=true;
                }
                Audio("Music","Assets/MVD/Resources/Audio/MenuNocturne.wav",0,45);
                // Town wind 仍从 0 秒排到 15 秒；前 5 秒在运行时按 EndingIllustration.WindLeadIn 整段让掉，再淡入。
                Audio("Town wind","Assets/MVD/Audio/Immersive/Wind.wav",0,15);
                Audio("Factory","Assets/MVD/Audio/AlphaStory/FactoryHum.wav",11,19);
                timeline.CreateTrack<AudioTrack>(null,"Narration");
                EditorUtility.SetDirty(timeline);
            }
            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var camera = new GameObject("Preview Camera",typeof(Camera),typeof(AudioListener));
            camera.tag="MainCamera";
            camera.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor=Color.black;
            new GameObject("Ending").AddComponent<EndingPreview>().Script=script;
            if (!EditorSceneManager.SaveScene(scene,Preview)) throw new IOException(Preview);
            Debug.Log("STORYBOOK_READY");
        }
    }
}