using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class ImmersionApiProbe
    {
        public static void Run()
        {
            Directory.CreateDirectory("Documentation/Immersion");
            using(var file=new StreamWriter("Documentation/Immersion/AudioApi.txt"))
                foreach(string name in new[]{"UnityEditor.Audio.AudioMixerController","UnityEditor.Audio.AudioMixerGroupController","UnityEditor.Audio.AudioMixerEffectController","UnityEditor.Audio.AudioMixerSnapshotController"})
                {
                    var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).First(t=>t!=null);
                    file.WriteLine(name);
                    foreach(var method in type.GetMethods(BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))file.WriteLine(method.ToString());
                    foreach(var property in type.GetProperties(BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))file.WriteLine(property.ToString());
                }
            Debug.Log("IMMERSION_AUDIO_API_PROBED");
        }
    }
}
