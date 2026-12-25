using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 正式 NPC 动作生产入口：把 CMU 动捕 FBX 作为 Humanoid 动画导入、按人名建控制器并接线到 Town。
    /// 同时取代旧的 5 段程序化 BV_Anthony 动作与“全员共用 NPC_Anthony.controller”的临时做法。
    /// </summary>
    public static class NpcAnimationSetup
    {
        const string ClipsDir = "Assets/MVD/Characters/Animations";
        const string ExtractedDir = ClipsDir + "/extracted";
        const string MocapDir = ClipsDir + "/Mocap";
        const string LegacyIdleFbx = ClipsDir + "/BV_Anthony_Idle_Tired.fbx";

        // CMU Graphics Lab Motion Capture Database，免费用于研究与商业项目；源文件在 Local/mocap（不入库），
        // 只有重定向后的 FBX 与该说明进入仓库。具体 subject/trial 见 Game/Documentation/Characters/MocapSources.md。
        static readonly (string file, string state, bool loop, string source)[] Takes =
        {
            ("BV_CMU_Idle.fbx", "Idle", true, "CMU 111_28 Standing Still"),
            ("BV_Mixamo_Walk.fbx", "Walk", true, "Mixamo Walking (normal pace loop)"),
            ("BV_CMU_TalkGesture.fbx", "TalkGesture", true, "CMU 18_08 conversation - explain with hand gestures"),
            ("BV_CMU_Drowsy.fbx", "Drowsy", true, "CMU 111_32 Stretch and yawn"),
            ("BV_CMU_Recover.fbx", "Recover", false, "CMU 111_25 Shrug"),
            ("BV_Mixamo_Pray.fbx", "Pray", true, "Mixamo Praying (hands pressed together)"),
            ("BV_CMU_Turn.fbx", "Turn", true, "CMU 69_16 turn in place"),
        };

        static readonly string[] Controllers = { "Anthony", "Ivan", "Bishop", "Ferryman" };

        [MenuItem("Tools/Group 9/Alpha/动作系统: 生成状态机并接线 NPC")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            if (!AssetDatabase.IsValidFolder(ExtractedDir)) AssetDatabase.CreateFolder(ClipsDir, "extracted");
            foreach (var take in Takes) ConfigureMocapImporter(take.file, take.state, take.loop);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var take in Takes) clips[take.state] = BuildTake(take.file, take.state, take.loop);
            // 12-20 用户：CMU 111_28 的首帧是半蹲/迈步，冻住像丧尸；改用旧 BV_Anthony 的 5 秒自然站姿 Idle（垂手，轻微呼吸）。
            // 摆渡人的新长袍只按 CMU Idle 参考帧裁/绑；换旧 Idle 会把背部裁片撕开，所以只有他保留 CMU Idle（正常循环、不再冻首帧）。
            var ferrymanIdle = UnityEngine.Object.Instantiate(clips["Idle"]);
            ferrymanIdle.name = "FerrymanIdle";
            clips["Idle"] = BuildLegacyIdle();
            var controllers = new Dictionary<string, RuntimeAnimatorController>(StringComparer.OrdinalIgnoreCase);
            foreach (var person in Controllers) controllers[person] = BuildController(person, clips, ferrymanIdle);

            int wired = 0, restored = 0;
            var missing = new List<string>();
            foreach (var npc in UnityEngine.Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (npc == null || npc.Animator == null) { missing.Add((npc != null ? npc.name : "null") + "(Animator)"); continue; }
                var key = string.IsNullOrEmpty(npc.PersonId) ? "Anthony" : char.ToUpperInvariant(npc.PersonId[0]) + npc.PersonId.Substring(1);
                if (!controllers.TryGetValue(key, out var controller)) { missing.Add(npc.name + "(无 " + key + " profile)"); continue; }
                npc.Animator.runtimeAnimatorController = controller;
                npc.Animator.applyRootMotion = false;
                npc.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // 每个角色必须使用自己模型经 Unity 验证的 Humanoid Avatar，不能沿用 Anthony 的。
                var sourceAnimator = PrefabUtility.GetCorrespondingObjectFromSource(npc.Animator);
                var sourceAvatar = sourceAnimator != null ? sourceAnimator.avatar : null;
                if (sourceAvatar != null && sourceAvatar.isValid && sourceAvatar.isHuman)
                {
                    if (npc.Animator.avatar != sourceAvatar) { npc.Animator.avatar = sourceAvatar; restored++; }
                }
                else { missing.Add(npc.name + "(Avatar)"); continue; }
                if (PrefabUtility.IsPartOfPrefabInstance(npc.Animator))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(npc.Animator);
                EditorUtility.SetDirty(npc);
                wired++;
            }
            if (missing.Count > 0)
                throw new InvalidOperationException("[动作系统] 正式 NPC 缺少有效动作绑定：" + string.Join("、", missing) + "。" +
                    "正式构建不得回退到胶囊或共享 Anthony controller。");
            if (wired != 4) throw new InvalidOperationException("[动作系统] 预期 4 个正式 NPC 实例（12-19 起主教只站中殿一个），实际 " + wired + " 个。");
            AssetDatabase.SaveAssets();
            Debug.Log("[动作系统] 动捕动作已导入并接线：" + string.Join(" / ", Takes.Select(t => t.state + "=" + t.source)) +
                      "；每人独立 controller，接线 " + wired + " 个，恢复各角色 Avatar " + restored + " 个。");
            Debug.Log("[动作系统] NPC_ANIMATION_WIRED");
        }

        static void ConfigureMocapImporter(string file, string state, bool loop)
        {
            string path = MocapDir + "/" + file;
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("缺少动捕 FBX：" + path);
            if (importer.animationType != ModelImporterAnimationType.Human ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || !importer.importAnimation)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.importBlendShapes = false;
                importer.SaveAndReimport();
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new InvalidOperationException("动捕 FBX 的 Humanoid Avatar 无效：" + path);
            var takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0) throw new InvalidOperationException("动捕 FBX 没有动画 Take：" + path);
            foreach (var take in takes)
            {
                take.name = state;
                if (state == "Walk")
                {
                    take.firstFrame = 1;
                    take.lastFrame = 32;
                }
                take.loopTime = loop;
                take.loopPose = loop;
                take.lockRootRotation = true;
                take.lockRootPositionXZ = true;
                take.lockRootHeightY = false;
            }
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
        }

        public static void RebuildWalk()
        {
            AssetDatabase.Refresh();
            var walk = Takes.Single(t => t.state == "Walk");
            ConfigureMocapImporter(walk.file, walk.state, walk.loop);
            var clip = BuildTake(walk.file, walk.state, walk.loop);
            AssetDatabase.SaveAssets();
            Debug.Log($"WalkCycleSaved {clip.length:F5}s");
        }

        /// <summary>重导所有被压过振幅的非 Walk 片段；不改 controller，控制器按 GUID 继续引用新曲线。</summary>
        public static void RebuildCalmClips()
        {
            AssetDatabase.Refresh();
            foreach (var state in new[] { "Drowsy", "Recover", "TalkGesture", "Turn" })
            {
                var take = Takes.Single(t => t.state == state);
                var clip = BuildTake(take.file, take.state, take.loop);
                Debug.Log($"[NPC] {state} calm clip {clip.length:F2}s");
            }
            BuildLegacyIdle();
            AssetDatabase.SaveAssets();
            Debug.Log("CalmClipsSaved");
        }

        /// <summary>重导 Mixamo Praying 合集（手已合十）为新的 Pray；不再用 CMU 111_02 Bow，也不再需要手部 IK。</summary>
        public static void RebuildPray()
        {
            AssetDatabase.Refresh();
            var take = Takes.Single(t => t.state == "Pray");
            ConfigureMocapImporter(take.file, take.state, take.loop);
            var clip = BuildTake(take.file, take.state, take.loop);
            AssetDatabase.SaveAssets();
            Debug.Log($"PrayerClipSaved {clip.length:F5}s");
        }

        /// <summary>旧 BV_Anthony 的 Idle（5 秒，自然垂手站姿，轻微呼吸；不是被压幅的 CMU 首帧）。</summary>
        static AnimationClip BuildLegacyIdle()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(LegacyIdleFbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal) && c.humanMotion
                            && c.length > 4.5f && c.name.EndsWith("|Idle", StringComparison.Ordinal))
                .OrderByDescending(c => c.length).ToArray();
            if (clips.Length == 0) throw new InvalidOperationException("旧 BV_Anthony Idle 找不到可用的 Humanoid Idle 片段：" + LegacyIdleFbx);
            var src = clips[0];
            const string path = ExtractedDir + "/Idle.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip != null) EditorUtility.CopySerialized(src, clip);
            else { clip = UnityEngine.Object.Instantiate(src); AssetDatabase.CreateAsset(clip, path); }
            clip.name = "Idle";
            var so = new SerializedObject(clip);
            var settings = so.FindProperty("m_AnimationClipSettings");
            if (settings != null)
            {
                settings.FindPropertyRelative("m_LoopTime").boolValue = true;
                settings.FindPropertyRelative("m_LoopBlend").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            Debug.Log($"[NPC] Idle ← legacy natural BV_Anthony Idle ({clip.length:F2}s) — replaces frozen CMU Idle frame");
            return clip;
        }

        static AnimationClip BuildTake(string file, string state, bool loop)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(MocapDir + "/" + file)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal) && c.humanMotion && c.length > .05f)
                .OrderByDescending(c => c.name == state)
                .ThenByDescending(c => c.length).ToArray();
            if (clips.Length == 0) throw new InvalidOperationException("动捕 FBX 里没有 Humanoid 动画片段：" + file);
            var src = clips[0];
            Debug.Log($"[NPC] {state} ← {src.name} ({src.length:F2}s, {state}) [{file}]");
            var take = UnityEngine.Object.Instantiate(src);
            take.name = state;
            take.hideFlags = HideFlags.None;
            // 111_28 Standing Still 实际含 56° 抬头/低头、28cm 手部大幅移动（孕妇扶肚）；
            // 111_02 Bow 是 1°→92° 的深鞠躬。二者都不能直接当常驻站姿/祷告：
            // 以首帧为静止基准压幅；Pray 是 Mixamo 原片段 + 手指并拢；Walk 是 Mixamo 原步态 + 摆臂收小。
            if (state == "Pray") ClosePrayerFingers(take);
            if (state == "Idle") CalmMotion(take, .08f, 0f);
            else if (state == "Drowsy") CalmMotion(take, .06f, 4.95f);
            else if (state == "Recover") CalmMotion(take, .10f, 2.1f);
            else if (state == "TalkGesture") CalmMotion(take, .08f, 0f);
            else if (state == "Turn") CalmMotion(take, .12f, 0f);
            else if (state == "Walk") { CalmWalkArms(take); FitWalkingStride(take); }
            var so = new SerializedObject(take);
            var settings = so.FindProperty("m_AnimationClipSettings");
            if (settings != null)
            {
                settings.FindPropertyRelative("m_LoopTime").boolValue = loop;
                settings.FindPropertyRelative("m_LoopBlend").boolValue = loop;
                so.ApplyModifiedProperties();
            }
            AssetDatabase.CreateAsset(take, $"{ExtractedDir}/{state}.anim");
            return take;
        }

        /// <summary>
        /// Mixamo Praying 原片手指是「十指交叉」的样式，手骨重定向到主教后显得像张开的爪。
        /// 把手指的 Spread 肌张力归零，让手指并拢；Stretched 保持原片，不做程序化指骨。
        /// 重定向后仍残留的指缝由 PrayerHandIK 按当前姿势做有限对齐，不在这里反复压幅。
        /// </summary>
        static void ClosePrayerFingers(AnimationClip clip)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var curves = new AnimationCurve[bindings.Length];
            int changed = 0;
            for (int i = 0; i < bindings.Length; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, bindings[i]);
                if (bindings[i].propertyName.EndsWith(".Spread"))
                {
                    var keys = curve.keys;
                    for (int k = 0; k < keys.Length; k++) { keys[k].value = 0f; keys[k].inTangent = 0f; keys[k].outTangent = 0f; }
                    curve.keys = keys;
                    changed++;
                }
                curves[i] = curve;
            }
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
            Debug.Log("[NPC] Pray finger spread closed on " + changed + " curves");
        }

        /// <summary>把整段曲线的动作幅度压到指定时刻的静止姿态附近；不改变时长，保留真实动捕的细小移位。</summary>
        static void CalmMotion(AnimationClip clip, float gain, float referenceTime)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var curves = new AnimationCurve[bindings.Length];
            for (int i = 0; i < bindings.Length; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, bindings[i]);
                var keys = curve.keys;
                if (keys.Length == 0) { curves[i] = curve; continue; }
                float rest = curve.Evaluate(referenceTime);
                for (int k = 0; k < keys.Length; k++)
                {
                    keys[k].value = rest + (keys[k].value - rest) * gain;
                    keys[k].inTangent *= gain;
                    keys[k].outTangent *= gain;
                }
                curve.keys = keys;
                curves[i] = curve;
            }
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
        }

        /// <summary>Mixamo Walking 原片的平举摆臂偏大；只把前臂/肩的前后摆动压到 .72，不动步幅和步速。</summary>
        static void CalmWalkArms(AnimationClip clip)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var curves = new AnimationCurve[bindings.Length];
            for (int i = 0; i < bindings.Length; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, bindings[i]);
                string name = bindings[i].propertyName;
                if (name.EndsWith("Arm Front-Back") || name.EndsWith("Shoulder Front-Back"))
                {
                    var keys = curve.keys;
                    float pivot = keys.Average(k => k.value);
                    float gain = .72f;
                    for (int k = 0; k < keys.Length; k++)
                    {
                        keys[k].value = pivot + (keys[k].value - pivot) * gain;
                        keys[k].inTangent *= gain;
                        keys[k].outTangent *= gain;
                    }
                    curve.keys = keys;
                }
                curves[i] = curve;
            }
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
        }


        /// <summary>用户要求主教步幅 50cm：按 0.816→0.50 的比例缩腿摆/足行程，不改步频/时长；WalkSpeed 同步乘同比例。</summary>
        static void FitWalkingStride(AnimationClip clip)
        {
            float scale = InnerRoomTableau.WalkStrideScale;
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var curves = new AnimationCurve[bindings.Length];
            for (int i = 0; i < bindings.Length; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, bindings[i]);
                var keys = curve.keys;
                string name = bindings[i].propertyName;
                float gain = 1f, pivot = 0f;
                if (name.EndsWith("Upper Leg Front-Back") || name.EndsWith("FootT.z") || name == "RootT.z")
                    gain = scale;
                else if (name.EndsWith("Lower Leg Stretch"))
                {
                    // 膝关节以伸直位为基准收小屈曲，避免摆腿过高。
                    pivot = 1f;
                    gain = scale;
                }
                else if (name.EndsWith("FootT.y"))
                {
                    pivot = keys.Min(k => k.value);
                    gain = scale;
                }
                if (gain == 1f) { curves[i] = curve; continue; }
                for (int k = 0; k < keys.Length; k++)
                {
                    keys[k].value = pivot + (keys[k].value - pivot) * gain;
                    keys[k].inTangent *= gain;
                    keys[k].outTangent *= gain;
                }
                curve.keys = keys;
                curves[i] = curve;
            }
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
        }

        static AnimationClip RelaxedIdle(AnimationClip source)
        {
            const string path = ExtractedDir + "/FerrymanIdle.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip) EditorUtility.CopySerialized(source, clip);
            else { clip = UnityEngine.Object.Instantiate(source); AssetDatabase.CreateAsset(clip, path); }
            clip.name = "FerrymanIdle";
            // CMU Idle 的原始手型偏抓；放松时食指舒展，小指保留更大的弧度（旧 12-19 校准）。
            var pose = new Dictionary<string,float[]> {
                ["Thumb"] = new[] { -.69f,.19f,.32f,.59f },
                ["Index"] = new[] { .51f,.46f,.51f,-.65f },
                ["Middle"] = new[] { .48f,.41f,.46f,0f },
                ["Ring"] = new[] { .44f,.37f,.43f,-.39f },
                ["Little"] = new[] { .39f,.34f,.39f,-.71f }
            };
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName == "Right Hand Down-Up")
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, source.length, .14f));
                if (binding.propertyName is "Left Hand In-Out" or "Right Hand In-Out")
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, source.length, .035f));
                var parts = binding.propertyName.Split('.');
                if (parts.Length != 3 || !parts[0].EndsWith("Hand") || !pose.TryGetValue(parts[1], out var values)) continue;
                int index = parts[2] == "Spread" ? 3 : parts[2][0] - '1';
                AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, source.length, values[index]));
            }
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            return clip;
        }

        static AnimatorController BuildController(string person, Dictionary<string, AnimationClip> clips, AnimationClip ferrymanIdle)
        {
            string path = $"{ExtractedDir}/NPC_{person}.controller";
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var layer = controller.layers[0];
            if (layer == null || layer.stateMachine == null) throw new InvalidOperationException("无法建立动作控制器：" + path);
            var machine = layer.stateMachine;
            foreach (var stateName in new[] { "Idle", "Walk", "TalkGesture", "Drowsy", "Recover", "Pray", "Turn" })
            {
                var state = machine.AddState(stateName);
                state.motion = clips[stateName] ?? throw new InvalidOperationException("缺少动作：" + stateName);
                if (person == "Ferryman" && stateName == "Idle") state.motion = RelaxedIdle(ferrymanIdle);
                state.writeDefaultValues = true;
                if (stateName == "Idle") machine.defaultState = state;
            }
            layer.iKPass = true;
            var layers = controller.layers;
            layers[0] = layer;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }
    }
}
