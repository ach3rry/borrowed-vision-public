using System;
using System.IO;
#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
#endif

namespace Group9.MVD.Editor
{
    public static class ImmersivePcm
    {
        const int Rate = 22050;
        static readonly string[] Names = { "Rain", "Wind", "City", "Bell", "Canopy", "Interior", "ArchiveAir", "Paper", "Clock", "DistantHorn", "Train", "Device", "WetStep", "WoodStep", "ConcreteStep", "Door", "Switch", "Page" };

        public static void Generate(string directory)
        {
            Directory.CreateDirectory(directory);
            for (int kind = 0; kind < Names.Length; kind++)
            {
                string path = Path.Combine(directory, Names[kind] + ".wav");
                if (File.Exists(path)) continue;
                bool loop = kind < 12;
                double duration = loop ? 16 : kind == 15 ? .9 : .48;
                int count = (int)(Rate * duration);
                var random = new System.Random(891 + kind * 59);
                var samples = new short[count];
                double low = 0, slow = 0, tone = 0;
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)Rate;
                    double n = random.NextDouble() * 2 - 1;
                    low += .08 * (n - low); slow += .004 * (n - slow);
                    double v;
                    switch (kind)
                    {
                        case 0: v = low * 1.3 + n * .035; break;
                        case 1: v = slow * 3.8 * (.6 + .4 * Math.Sin(t * Math.PI / 4)); break;
                        case 2: v = slow * 1.8 + Math.Sin(t * 2 * Math.PI * 72) * .025 * Math.Pow(Math.Sin(t * Math.PI / 16), 2); break;
                        case 3:
                            double b = t % 16;
                            v = b > 2 ? 0 : Math.Sin(b * 2 * Math.PI * 247) * Math.Exp(-b * 2) * .6 + Math.Sin(b * 2 * Math.PI * 659) * Math.Exp(-b * 3) * .15;
                            break;
                        case 4: v = low * .35 + n * Math.Pow(Math.Max(0, Math.Sin(t * 72) * Math.Sin(t * 137)), 18) * .9; break;
                        case 5: v = slow * 1.4 + Math.Sin(t * 2 * Math.PI * 54) * .018; break;
                        case 6: v = slow * 1.0; break;
                        case 7: v = n * .26 * Math.Pow(Math.Max(0, Math.Sin(t * Math.PI / 4)), 16); break;
                        case 8: v = (n * .24 + Math.Sin(t * 2 * Math.PI * 910) * .35) * Math.Exp(-(t % .8) * 130); break;
                        case 9:
                            tone = Math.Sin(t * 2 * Math.PI * 98) * .18 + Math.Sin(t * 2 * Math.PI * 146) * .10;
                            v = tone * Math.Pow(Math.Max(0, Math.Sin(t * Math.PI / 16)), 10); break;
                        case 10:
                            v = slow * 2.6 + low * .38 * Math.Exp(-(t % .43) * 28) + Math.Sin(t * 2 * Math.PI * 43) * .09; break;
                        case 11: v = Math.Sin(t * 2 * Math.PI * 730) * .25 * Math.Exp(-(t % 2.7) * 60) + n * .015; break;
                        case 12: v = low * 2 * Math.Exp(-t * 30) + n * .30 * Math.Exp(-Math.Abs(t - .055) * 55); break;
                        case 13: v = (Math.Sin(t * 2 * Math.PI * 170) * .58 + low * 1.1) * Math.Exp(-t * 27); break;
                        case 14: v = (Math.Sin(t * 2 * Math.PI * 82) * .48 + low * 1.7) * Math.Exp(-t * 42); break;
                        case 15: v = low * .9 * Math.Exp(-t * 4) + Math.Sin(t * 2 * Math.PI * (180 + 25 * Math.Sin(t * 5))) * .10 * Math.Exp(-t * 3); break;
                        case 16: v = n * .65 * Math.Exp(-t * 100) + Math.Sin(t * 2 * Math.PI * 340) * .2 * Math.Exp(-t * 70); break;
                        default: v = n * .52 * Math.Pow(Math.Sin(Math.PI * Math.Min(1, t / duration)), 2); break;
                    }
                    // 短淡入淡出确保循环拼接和单次触发均无直流跳变。
                    double edge = Math.Min(1, Math.Min(t / .008, (duration - t) / (loop ? .12 : .02)));
                    samples[i] = (short)(Math.Max(-.95, Math.Min(.95, v * edge)) * 32767);
                }
                Write(path, samples);
            }
        }

        static void Write(string path, short[] samples)
        {
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples.Length * 2);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
                writer.Write((short)1); writer.Write((short)1); writer.Write(Rate); writer.Write(Rate * 2);
                writer.Write((short)2); writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(samples.Length * 2);
                foreach (short sample in samples) writer.Write(sample);
            }
        }
    }

#if UNITY_EDITOR
    public static class ImmersiveAudioAssets
    {
        public const string DirectoryPath = TownMVDGenerator.Root + "Audio/Immersive";
        const string MixerPath = DirectoryPath + "/TownSoundscape.mixer";
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static void Configure(SpatialSoundscape sound)
        {
            ImmersivePcm.Generate(DirectoryPath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) mixer = CreateMixer();
            sound.Mixer = mixer;
            sound.EnvironmentGroup = Group(mixer, "Environment");
            sound.VoiceGroup = Group(mixer, "Voice");
            sound.InteractionGroup = Group(mixer, "Interaction");
            sound.MusicGroup = Group(mixer, "Music");
            foreach (FieldInfo field in typeof(SpatialSoundscape).GetFields())
                if (field.FieldType == typeof(AudioClip))
                {
                    string path = DirectoryPath + "/" + field.Name + ".wav";
                    var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    if (importer == null) throw new FileNotFoundException("缺少自有音频源文件", path);
                    var settings = importer.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    importer.defaultSampleSettings = settings;
                    importer.forceToMono = true;
                    importer.SaveAndReimport();
                    field.SetValue(sound, AssetDatabase.LoadAssetAtPath<AudioClip>(path));
                }
            EditorUtility.SetDirty(sound);
            AssetDatabase.SaveAssets();
        }

        static AudioMixerGroup Group(AudioMixer mixer, string name)
        {
            AudioMixerGroup[] groups = mixer.FindMatchingGroups(name);
            if (groups.Length != 1) throw new InvalidOperationException("AudioMixer 缺少唯一分组 " + name);
            return groups[0];
        }

        static AudioMixer CreateMixer()
        {
            // 使用编辑器本身的工厂创建子资产与衰减效果，不手写或解析 Mixer 序列化格式。
            Type controller = null;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type candidate = assembly.GetType("UnityEditor.Audio.AudioMixerController", false);
                if (candidate == null) continue;
                if (controller != null && controller != candidate)
                    throw new InvalidOperationException("编辑器包含不同的 AudioMixerController 类型。");
                controller = candidate;
            }
            if (controller == null) throw new TypeLoadException("未加载 UnityEditor.Audio.AudioMixerController。");
            var mixer = (AudioMixer)controller.GetMethod("CreateMixerControllerAtPath", Flags).Invoke(null, new object[] { MixerPath });
            object master = controller.GetProperty("masterGroup", Flags).GetValue(mixer);
            PropertyInfo exposedProperty = controller.GetProperty("exposedParameters", Flags);
            Type parameter = exposedProperty.PropertyType.GetElementType();
            Array exposed = Array.CreateInstance(parameter, 4);
            string[] names = { "Environment", "Voice", "Interaction", "Music" };
            for (int i = 0; i < names.Length; i++)
            {
                object group = controller.GetMethod("CreateNewGroup", Flags).Invoke(mixer, new object[] { names[i], false });
                controller.GetMethod("AddChildToParent", Flags).Invoke(mixer, new[] { group, master });
                object guid = group.GetType().GetMethod("GetGUIDForVolume", Flags).Invoke(group, null);
                object value = Activator.CreateInstance(parameter);
                parameter.GetField("guid", Flags).SetValue(value, guid);
                parameter.GetField("name", Flags).SetValue(value, names[i] + "Volume");
                exposed.SetValue(value, i);
            }
            exposedProperty.SetValue(mixer, exposed);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            return mixer;
        }
    }
#endif
}
