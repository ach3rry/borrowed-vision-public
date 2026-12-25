using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 导入《目之所及》五名主线人物（#28 维修师、#29 安东尼/伊万/主教/摆渡人）。
    /// 读取 Blender 产出的 FBX 与 *.materials.json，配置 Humanoid Avatar、五段动作控制器、
    /// 共用贴图库（Assets/MVD/Characters/CastTextures/）的 URP Lit 材质，并生成 Prefab。
    /// </summary>
    public static class StoryCastAssets
    {
        public const string Root = "Assets/MVD/Characters/";
        public static readonly string[] Names = { "Repairwoman", "Anthony", "Ivan", "Bishop", "Ferryman" };
        static readonly string[] Actions = { "Idle", "LookAround", "TalkGesture", "Walk", "Pray" };

        [Serializable]
        sealed class MaterialManifest
        {
            public int schemaVersion = 1;
            public string name;
            public string textures;
            public MaterialEntry[] materials;
        }

        [Serializable]
        sealed class MaterialEntry
        {
            public string id;
            public string material;
            public string texture;
            public string normalTexture;
            public string metallicSmoothnessTexture;
            public string occlusionTexture;
            public string detailNormalTexture;
            public float detailNormalStrength = 0.25f;
            public float detailTiling = 1f;
            public float[] color;
            public float roughness = 0.8f;
            public float metallic;
            public float alphaCutoff = 0.38f;
            public bool alphaTest;
            public bool doubleSided;
        }

        [MenuItem("Tools/Group 9/Characters/Import Story Cast")]
        public static void BuildAll()
        {
            foreach (string name in Names)
                BuildOne(name);
            AssetDatabase.SaveAssets();
            Debug.Log("[StoryCast] STORY_CAST_IMPORTED: " + string.Join(", ", Names));
        }

        [MenuItem("Tools/Group 9/Characters/Refresh Town NPCs")]
        public static void BuildTownCast()
        {
            foreach (string name in Names.Where(name => name != "Repairwoman")) BuildOne(name);
            AssetDatabase.SaveAssets();
            Debug.Log("[StoryCast] TOWN_CAST_IMPORTED");
        }

        public static void BuildOne(string name)
        {
            string dir = Root + name + "/";
            string modelPath = dir + name + ".fbx";
            string manifestPath = dir + name + ".materials.json";
            string controllerPath = dir + name + ".controller";
            string prefabPath = dir + name + ".prefab";
            if (!File.Exists(modelPath))
                throw new FileNotFoundException("缺少人物 FBX，请先运行 Blender 构建脚本：" + modelPath, modelPath);
            if (!File.Exists(manifestPath))
                throw new FileNotFoundException("缺少材质清单：" + manifestPath, manifestPath);

            Directory.CreateDirectory(dir + "Materials");
            AssetDatabase.Refresh();

            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            if (importer == null) throw new InvalidOperationException("无法读取 ModelImporter：" + modelPath);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importBlendShapes = true;
            importer.optimizeGameObjects = false;
            importer.globalScale = 1f;
            importer.useFileUnits = true;
            importer.addCollider = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();

            var takes = importer.defaultClipAnimations;
            foreach (var take in takes)
            {
                string action = Actions.FirstOrDefault(a => take.name == a || take.name.EndsWith("|" + a) || take.name.EndsWith("_" + a));
                if (action == null) continue;
                take.name = action;
                take.loopTime = true;
                take.loopPose = true;
                take.lockRootRotation = true;
                take.lockRootHeightY = true;
                take.lockRootPositionXZ = true;
            }
            if (Actions.Any(a => !takes.Any(t => t.name == a)))
                throw new InvalidDataException(name + " FBX 缺少必要动作，当前：" + string.Join(", ", takes.Select(t => t.name)));
            importer.clipAnimations = takes;
            importer.SaveAndReimport();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new InvalidDataException(name + " Humanoid Avatar 无效。");

            var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToArray();

            var manifest = JsonUtility.FromJson<MaterialManifest>(File.ReadAllText(manifestPath));
            if (manifest == null || manifest.schemaVersion is < 0 or > 2 || manifest.materials?.Length is null or 0
                || manifest.name != name || string.IsNullOrEmpty(manifest.textures))
                throw new InvalidDataException(name + " 材质清单不完整或版本不受支持。");
            var entries = manifest.materials.ToDictionary(entry => entry.material, StringComparer.Ordinal);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (!model) throw new InvalidDataException("无法加载人物模型：" + modelPath);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i] != null ? slots[i].name : "";
                    if (!entries.ContainsKey(key))
                        throw new InvalidDataException($"{name}/{renderer.name} 材质槽 {i}（{key}）未在 {manifestPath} 定义。");
                }
            }
            var byMaterial = entries.ToDictionary(pair => pair.Key, pair => BuildMaterial(dir, manifest.textures, pair.Value));

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (var state in machine.states.ToArray()) machine.RemoveState(state.state);
            foreach (string action in Actions)
            {
                var clip = clips.First(c => c.name == action);
                var state = machine.AddState(action);
                state.motion = clip;
                state.writeDefaultValues = true;
                if (action == "Idle") machine.defaultState = state;
            }
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = name;
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var animator = instance.GetComponent<Animator>();
                if (animator == null) animator = instance.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(slot => byMaterial[slot.name]).ToArray();
                    if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }
                if (name == "Ferryman") DressFerryman(instance);
                if (!PrefabUtility.SaveAsPrefabAsset(instance, prefabPath))
                    throw new IOException("无法保存人物 Prefab：" + prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
            Debug.Log("[StoryCast] Imported " + name + " -> " + prefabPath);
        }

        [MenuItem("Tools/Group 9/Alpha/Fit Ferryman Robe and Hood")]
        public static void UpdateHood()
        {
            const string path = Root + "Ferryman/Ferryman.prefab";
            using (var edit = new PrefabUtility.EditPrefabContentsScope(path))
                DressFerryman(edit.prefabContentsRoot);
            Debug.Log("[StoryCast] HOOD_SAVED");
        }

        public static void UpdateFerrymanBody()
        {
            using (var edit = new PrefabUtility.EditPrefabContentsScope(Root + "Ferryman/Ferryman.prefab"))
                FitFerrymanBody(edit.prefabContentsRoot);
            Debug.Log("[StoryCast] FERRYMAN_BODY_SAVED");
        }

        static void FitFerrymanBody(GameObject model)
        {
            const string dir = Root + "Ferryman/";
            const string path = dir + "FerrymanClothed.asset";
            SkinnedMeshRenderer Body(GameObject root) => root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(r => r.name == "Ferryman_Body_Game");
            var original = Body(AssetDatabase.LoadAssetAtPath<GameObject>(dir + "Ferryman.fbx"));
            var mesh = UnityEngine.Object.Instantiate(original.sharedMesh);
            mesh.name = "FerrymanClothed";
            // 长袍随髋部摆动，膝盖会独立弯曲。只剔除袍内腿部皮肤，靴子由独立网格显示。
            var leg = original.bones.Select(b => b.name.EndsWith("Leg", StringComparison.Ordinal)).ToArray();
            var covered = mesh.boneWeights.Select(w => leg[w.boneIndex0]).ToArray();
            int removed = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var faces = mesh.GetTriangles(sub);
                var visible = new List<int>(faces.Length);
                for (int i = 0; i < faces.Length; i += 3)
                {
                    if (covered[faces[i]] || covered[faces[i+1]] || covered[faces[i+2]]) { removed++; continue; }
                    visible.Add(faces[i]);
                    visible.Add(faces[i+1]);
                    visible.Add(faces[i+2]);
                }
                mesh.SetTriangles(visible, sub, false);
            }
            if (removed == 0) throw new InvalidDataException("摆渡人身体未找到腿部三角面");
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!asset) AssetDatabase.CreateAsset(mesh, path);
            else
            {
                EditorUtility.CopySerialized(mesh, asset);
                UnityEngine.Object.DestroyImmediate(mesh);
                AssetDatabase.SaveAssetIfDirty(asset);
            }
            Body(model).sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Debug.Log($"[StoryCast] 摆渡人袍内隐藏 {removed} 个三角面");
        }

        static void DressFerryman(GameObject model)
        {
            FitFerrymanBody(model);
            const string dir = Root + "Ferryman/";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "Vestments.fbx");
            var parts = source.GetComponentsInChildren<MeshFilter>(true);
            if (parts.Length != 2 || !parts.Any(p => p.name == "Cowl") || !parts.Any(p => p.name == "Mantle"))
                throw new InvalidDataException("摆渡人服装需要 Cowl 和 Mantle 两个网格");
            var rig = model.GetComponentsInChildren<Transform>(true);
            // 服装在内室 Idle 参考帧中裁制。逆绑定矩阵只描述裁衣时的骨架，不改变角色动作。
            var bones = new[] { "Hips", "Spine1", "Head", "LeftArm", "LeftForeArm", "RightArm", "RightForeArm" }
                .Select(id => rig.Single(t => t.name == "mixamorig:" + id)).ToArray();
            Matrix4x4 Bind(float x, float y, float z, float i, float j, float k, float w) =>
                Matrix4x4.TRS(new Vector3(x,y,z), new Quaternion(i,j,k,w).normalized, Vector3.one * (75.70f / .8513234f)).inverse;
            var poses = new[] {
                Bind(-.003069f,1.004333f,.010306f,.004932f,-.008456f,.012475f,.999874f),
                Bind(-.005579f,1.172795f,.024282f,-.016509f,.000382f,.001149f,.999863f),
                Bind(.002984f,1.711043f,.064019f,.057773f,-.032179f,-.059172f,.996055f),
                Bind(-.187477f,1.507714f,.051808f,.091338f,-.172716f,.976716f,.088623f),
                Bind(-.247489f,1.236602f,-.042367f,.065968f,.156292f,.984670f,.04059f),
                Bind(.174164f,1.504780f,.048291f,-.10286f,-.15832f,.977658f,-.092408f),
                Bind(.23669f,1.231276f,-.036905f,-.208708f,.137013f,.96673f,-.055691f)
            };
            foreach (var part in parts)
            {
                bool hood = part.name == "Cowl";
                var target = model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Single(r => r.name.EndsWith(hood ? "monk_robe_hood_Game" : "monk_robe_Game", StringComparison.Ordinal));
                var sourceMesh = part.sharedMesh;
                var meshName = hood ? "HoodOpen" : "FerrymanMantle";
                var meshPath = dir + meshName + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (!mesh) mesh = new Mesh { name = meshName };
                mesh.Clear(false);
                mesh.indexFormat = sourceMesh.indexFormat;
                mesh.vertices = sourceMesh.vertices;
                mesh.uv = sourceMesh.uv;
                mesh.subMeshCount = sourceMesh.subMeshCount;
                for (int i = 0; i < sourceMesh.subMeshCount; ++i)
                    mesh.SetTriangles(sourceMesh.GetTriangles(i), i);
                var points = mesh.vertices;
                var weights = new BoneWeight[points.Length];
                for (int n = 0; n < points.Length; n++)
                {
                    var p = part.transform.TransformPoint(points[n]);
                    if (hood) p.y += Mathf.SmoothStep(0f,.013f, Mathf.InverseLerp(1.55f,1.65f,p.y));
                    var fitted = (p - Vector3.up * .07882887f) / .8513234f;
                    // 12-20 用户：源长袍正面胸线继承的是女式轮廓，像胸肌。只压平正面中段。
                    if (!hood) fitted = FlattenChestFront(fitted);
                    points[n] = fitted;
                    float sleeve = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.142f,.21f,Mathf.Abs(p.x)))
                        * Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,.94f,p.y));
                    float elbow = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.22f,1.03f,p.y));
                    float upper = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.94f,1.24f,p.y));
                    float head = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.38f,1.49f,p.y));
                    int arm = p.x < 0 ? 3 : 5;
                    weights[n] = hood
                        ? new BoneWeight { boneIndex0=2, weight0=head, boneIndex1=1, weight1=1-head }
                        : new BoneWeight { boneIndex0=0, weight0=(1-upper)*(1-sleeve), boneIndex1=1, weight1=upper*(1-sleeve),
                            boneIndex2=arm, weight2=sleeve*(1-elbow), boneIndex3=arm+1, weight3=sleeve*elbow };
                }
                mesh.bindposes = poses;
                mesh.boneWeights = weights;
                target.bones = bones;
                target.enabled = true;
                var path = dir + "Materials/" + part.name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat)
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(mat, path);
                }
                // 12-20：深靛蓝绒布 + 金线神职披带/胸前三重环徽记/星座/下摆纹（2048 贴图，UV 是 fit.py 的平面 x,z 映射）。
                // 摆渡人不再是纯黑袍一块布；深色兜帽保留神秘感。
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(hood ? dir+"Cowl.png" : dir+"VestmentBrocade.png"));
                mat.SetColor("_BaseColor", hood ? new Color(.13f,.15f,.19f) : Color.white);
                mat.SetFloat("_Smoothness", hood ? .17f : .25f);
                mat.SetFloat("_Cull", 0);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
                Material Trim(string name, Color color, float metal)
                {
                    var file = dir + "Materials/" + name + ".mat";
                    var trim = AssetDatabase.LoadAssetAtPath<Material>(file);
                    if (!trim)
                    {
                        trim = new Material(mat.shader);
                        AssetDatabase.CreateAsset(trim, file);
                    }
                    trim.SetColor("_BaseColor", color);
                    trim.SetFloat("_Metallic", metal);
                    trim.SetFloat("_Smoothness", metal > 0 ? .46f : .24f);
                    trim.SetFloat("_Cull", 0);
                    if (name == "Clasp")
                    {
                        trim.EnableKeyword("_EMISSION");
                        trim.SetColor("_EmissionColor", new Color(.20f,.13f,.045f));
                    }
                    EditorUtility.SetDirty(trim);
                    AssetDatabase.SaveAssetIfDirty(trim);
                    return trim;
                }
                target.sharedMaterials = part.GetComponent<MeshRenderer>().sharedMaterials.Select(slot => slot.name switch
                {
                    "Cowl" or "Mantle" => mat,
                    "Facing" => Trim("Facing",new Color(.105f,.122f,.15f),0f),
                    "Braid" => Trim("Braid",new Color(.62f,.48f,.24f),.40f),
                    "Clasp" => Trim("Clasp",new Color(.86f,.67f,.36f),.82f),
                    _ => throw new InvalidDataException(slot.name)
                }).ToArray();
                SaveGarment(target, mesh, points, meshPath, model.transform);
            }
            AddIvanGreyHair(model, dir);
        }

        /// <summary>压平长袍正面胸部的多余前凸；x/y/z 均为绑定后的网格局部坐标。</summary>
        static Vector3 FlattenChestFront(Vector3 p)
        {
            if (p.z <= .05f || p.y <= 1.03f || p.y >= 1.45f || Mathf.Abs(p.x) >= .17f) return p;
            float wx = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.075f, .165f, Mathf.Abs(p.x)));
            float wy = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.03f, 1.15f, p.y)) *
                       (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.30f, 1.45f, p.y)));
            float wz = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .15f, p.z));
            p.z -= .042f * wx * wy * wz;
            return p;
        }



        /// <summary>
        /// 12-20 用户选「Ivan 的灰白短发」。Ferryman 原模型没有 hair 网格；Ivan 的 short04 是灰白短发，
        /// 但原头型偏后移、只有两鬓/后脑较多，直接 1.0 会被 Ferryman 较大的颅骨吞掉；1.3 倍后在帽口内可见灰发。
        /// 同时借用 Ivan 同款银灰胡须统一年龄感（单加两鬓白发仍像秃头）。都按 mixamorig 骨头名重绑到 Ferryman。
        /// </summary>
        static void AddIvanGreyHair(GameObject model, string dir)
        {
            foreach (var oldName in new[] { "Ferryman_hair", "Ferryman_beard" })
            {
                var old = model.transform.Find(oldName);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            var ivan = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Ivan/Ivan.prefab");
            if (ivan == null) throw new InvalidDataException("缺少 Ivan.prefab，无法借 Ivan 灰发");
            var rig = model.GetComponentsInChildren<Transform>(true);
            var byName = rig.GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            void Add(string donorPart, string childName, string assetName, float scale)
            {
                var donor = ivan.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .FirstOrDefault(r => r.name.Contains(donorPart));
                if (donor == null || donor.sharedMesh == null) throw new InvalidDataException("Ivan 缺少 " + donorPart);
                var use = donor.sharedMesh;
                if (Mathf.Abs(scale - 1f) > .001f)
                {
                    var scaled = UnityEngine.Object.Instantiate(donor.sharedMesh);
                    scaled.name = assetName;
                    var vs = scaled.vertices;
                    Vector3 center = Vector3.zero;
                    for (int i = 0; i < vs.Length; i++) center += vs[i];
                    center /= vs.Length;
                    for (int i = 0; i < vs.Length; i++) vs[i] = center + (vs[i] - center) * scale;
                    scaled.vertices = vs;
                    scaled.RecalculateBounds();
                    var meshPath = dir + assetName + ".asset";
                    var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if (existing != null)
                    {
                        EditorUtility.CopySerialized(scaled, existing);
                        use = existing;
                    }
                    else
                    {
                        AssetDatabase.CreateAsset(scaled, meshPath);
                        use = scaled;
                    }
                    EditorUtility.SetDirty(use);
                    AssetDatabase.SaveAssetIfDirty(use);
                }
                var go = new GameObject(childName);
                go.transform.SetParent(model.transform, false);
                go.transform.localPosition = donor.transform.localPosition;
                go.transform.localRotation = donor.transform.localRotation;
                go.transform.localScale = donor.transform.localScale;
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = use;
                smr.sharedMaterials = donor.sharedMaterials;
                smr.bones = donor.bones.Select(b => byName[b.name]).ToArray();
                smr.rootBone = byName[donor.rootBone.name];
                smr.localBounds = donor.localBounds;
                smr.updateWhenOffscreen = true;
                smr.quality = donor.quality;
                smr.shadowCastingMode = donor.shadowCastingMode;
                smr.receiveShadows = true;
            }
            Add("short04", "Ferryman_hair", "Ferryman_hair_short04", 1.3f);
            Add("elvs_scruffy_beard1", "Ferryman_beard", "Ferryman_beard_elvs", 1.0f);
        }

        static void SaveGarment(SkinnedMeshRenderer renderer, Mesh mesh, Vector3[] vertices, string path, Transform model)
        {
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (AssetDatabase.Contains(mesh))
            {
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
            renderer.sharedMesh = mesh;
            var toRoot = renderer.rootBone.worldToLocalMatrix * model.localToWorldMatrix;
            var bounds = new Bounds(toRoot.MultiplyPoint3x4(vertices[0]), Vector3.zero);
            foreach (var v in vertices) bounds.Encapsulate(toRoot.MultiplyPoint3x4(v));
            renderer.localBounds = bounds;
        }

        static Material BuildMaterial(string characterDir, string textureDir, MaterialEntry entry)
        {
            string path = characterDir + "Materials/" + entry.material + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            Color baseColor = entry.color != null && entry.color.Length >= 3
                ? new Color(entry.color[0], entry.color[1], entry.color[2], 1f)
                : Color.white;
            // 室内暖灯下保留雀斑和面部明暗，避免整张脸的红通道饱和。
            if (entry.material == "Anthony_Body") baseColor = new Color(.82f, .84f, .86f);
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Smoothness", Mathf.Clamp01(1f - entry.roughness));
            material.SetFloat("_Metallic", Mathf.Clamp01(entry.metallic));
            material.SetTexture("_BaseMap", ReadMap(textureDir, entry.texture, true, alphaCutout: entry.alphaTest));
            var normal = ReadMap(textureDir, entry.normalTexture, false, normal: true);
            var metallicSmoothness = ReadMap(textureDir, entry.metallicSmoothnessTexture, false);
            var occlusion = ReadMap(textureDir, entry.occlusionTexture, false);
            var detail = ReadMap(textureDir, entry.detailNormalTexture, false, normal: true);
            material.SetTexture("_BumpMap", normal);
            material.SetTexture("_MetallicGlossMap", metallicSmoothness);
            material.SetTexture("_OcclusionMap", occlusion);
            material.SetTexture("_DetailNormalMap", detail);
            material.SetFloat("_DetailNormalMapScale", Mathf.Clamp(entry.detailNormalStrength, 0f, 2f));
            material.SetTextureScale("_DetailAlbedoMap", Vector2.one * Mathf.Max(1f, entry.detailTiling));
            SetKeyword(material, "_NORMALMAP", normal);
            SetKeyword(material, "_METALLICSPECGLOSSMAP", metallicSmoothness);
            SetKeyword(material, "_OCCLUSIONMAP", occlusion);
            SetKeyword(material, "_DETAIL_MULX2", detail);
            if (metallicSmoothness) material.SetFloat("_Smoothness", 1f);

            if (entry.alphaTest)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", entry.alphaCutoff > 0f ? Mathf.Clamp01(entry.alphaCutoff) : 0.38f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                material.SetFloat("_AlphaClip", 0f);
                material.DisableKeyword("_ALPHATEST_ON");
                material.SetFloat("_Cull", entry.doubleSided ? 0f : 2f);
                material.renderQueue = (int)RenderQueue.Geometry;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D ReadMap(string directory, string name, bool srgb, bool normal = false, bool alphaCutout = false)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string path = directory + name;
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new FileNotFoundException("缺少人物贴图：" + path, path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != srgb || importer.maxTextureSize != 8192
                || importer.alphaIsTransparency != alphaCutout || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.maxTextureSize = 8192;
                importer.alphaIsTransparency = alphaCutout;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path)
                ?? throw new InvalidDataException("无法加载人物贴图：" + path);
        }

        static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }
    }
}
