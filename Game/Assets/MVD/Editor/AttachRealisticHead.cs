using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 写实换头装配工具（写实路线 v1）：把 RealisticHead 扫描头按头身比挂到现有 NPC 身体上，建 URP 脸部材质。
    /// 比例先按标准成人 1/7.5 头身比；身材比例定制（用户已确认要做）在构图确认后单独一轮。
    /// </summary>
    public static class AttachRealisticHead
    {
        const string HeadKit = "Assets/MVD/Characters/RealisticHead";

        [MenuItem("Tools/Group 9/Alpha/写实换头: Anthony")]
        public static void RunAnthony() => Run("Anthony");

        [MenuItem("Tools/Group 9/Alpha/写实换头: Ivan")]
        public static void RunIvan() => Run("Ivan");

        [MenuItem("Tools/Group 9/Alpha/写实换头: Bishop")]
        public static void RunBishop() => Run("Bishop");

        [MenuItem("Tools/Group 9/Alpha/写实换头: Ferryman")]
        public static void RunFerryman() => Run("Ferryman");

        static void Run(string person)
        {
            var bodyAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/MVD/Characters/{person}/{person}.fbx");
            var headAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{HeadKit}/Head.fbx");
            if (bodyAsset == null || headAsset == null)
            {
                Debug.LogError($"[换头] 找不到 FBX：Assets/MVD/Characters/{person}/{person}.fbx 或 Head.fbx");
                return;
            }

            var root = new GameObject(person + "_RealisticHead");
            var body = Object.Instantiate(bodyAsset, root.transform);
            body.name = person + "_body";
            var head = Object.Instantiate(headAsset, root.transform);
            head.name = person + "_head";

            var bodyBounds = BoundsOf(body);
            if (bodyBounds.size == Vector3.zero) { Debug.LogError("[换头] 身体包围盒为空。"); return; }

            // 头身比 1/7.5：先缩放，再用缩放后的包围盒落位。
            float bodyHeight = bodyBounds.size.y;
            head.transform.localScale = Vector3.one * (bodyHeight / 7.5f);
            var headBounds = BoundsOf(head);

            // 头底落到身体顶点下方 2% 身高处（脖颈重叠），xz 对齐身体中心。
            float neckY = bodyBounds.max.y - bodyHeight * .02f;
            var pos = head.transform.position;
            head.transform.position = new Vector3(
                pos.x + bodyBounds.center.x - headBounds.center.x,
                pos.y + neckY - headBounds.min.y,
                pos.z + bodyBounds.center.z - headBounds.center.z);

            var face = BuildMat("M_Face_Realistic",
                $"{HeadKit}/Textures/Face/Face_Albedo_2k.jpg",
                $"{HeadKit}/Textures/Face/Face_Normal_2k.jpg");
            Assign(head, "Head", face);
            AssetDatabase.CreateAsset(face, $"{HeadKit}/M_Face_Realistic.mat");

            var eye = BuildMat("M_Eye_Realistic",
                $"{HeadKit}/Textures/Eyes/Eyes_Balls_Diffuse_2k.jpg",
                $"{HeadKit}/Textures/Eyes/Eyes_Balls_Normals_2k.jpg");
            Assign(head, "Realtime Eyeball", eye);
            AssetDatabase.CreateAsset(eye, $"{HeadKit}/M_Eye_Realistic.mat");

            PrefabUtility.SaveAsPrefabAsset(root, $"Assets/MVD/Characters/{person}_RealisticHead.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[换头] {person}: 身高 {bodyHeight:F2}m，头高 {headBounds.size.y:F2}m（1/7.5 头身比）。" +
                      "Prefab 已存 Assets/MVD/Characters/，拖进场景看效果；脖子高低改 Prefab 里 head 的 Y。");
        }

        static Bounds BoundsOf(GameObject go)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        static Material BuildMat(string name, string albedoPath, string normalPath)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo != null) mat.mainTexture = albedo;
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normal != null && shader.name.Contains("Universal"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            return mat;
        }

        static void Assign(GameObject head, string nameContains, Material mat)
        {
            foreach (var r in head.GetComponentsInChildren<Renderer>())
                if (r.gameObject.name.Contains(nameContains))
                    r.sharedMaterial = mat;
        }
    }
}
