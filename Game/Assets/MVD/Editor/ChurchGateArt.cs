using System.IO;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 用 large_iron_gate_4k（CC0）替换教堂升降栅栏的可见体。
    /// 保留 ChurchBarrier.Grate/Blocker、ColumnOrderPuzzle 与升降/存档逻辑；只改 Gr ate 下的 Renderer。
    /// </summary>
    public static class ChurchGateArt
    {
        const string ModelPath = "Assets/Art/Props/ChurchKit/GateModel/large_iron_gate.fbx";
        const string TexDir = "Assets/Art/Props/ChurchKit/GateModel/Textures/";
        const string MatPath = "Assets/Art/Props/ChurchKit/GateModel/Gate_Iron.mat";

        [MenuItem("Tools/Group 9/Church/Apply Carved Gate")]
        public static void Apply()
        {
            var prefab = PrefabUtility.LoadPrefabContents(P1ChurchNave.PrefabPath);
            try
            {
                var barrier = prefab.GetComponentInChildren<ChurchBarrier>(true);
                if (barrier == null || barrier.Grate == null) throw new System.InvalidOperationException("教堂 Prefab 缺 ChurchBarrier.Grate");
                var grate = barrier.Grate;
                var oldBounds = Bounds(grate.gameObject);
                for (int i = grate.childCount - 1; i >= 0; i--)
                {
                    var child = grate.GetChild(i);
                    if (child.name is "Carved Gate" or "Gate side fillers") Object.DestroyImmediate(child.gameObject);
                }
                var holder = grate.parent != null ? grate.parent : grate;
                for (int i = holder.childCount - 1; i >= 0; i--)
                {
                    var child = holder.GetChild(i);
                    if (child.name == "Gate side fillers") Object.DestroyImmediate(child.gameObject);
                }

                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                if (model == null) throw new FileNotFoundException(ModelPath);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, grate);
                inst.name = "Carved Gate";
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                var mb = Bounds(inst);
                float factor = Mathf.Min(3.32f / Mathf.Max(.01f, mb.size.x), 3.04f / Mathf.Max(.01f, mb.size.y)) * .98f;
                var gs = grate.lossyScale;
                inst.transform.localScale = new Vector3(factor / Mathf.Max(.001f, gs.x),
                    factor / Mathf.Max(.001f, gs.y), factor / Mathf.Max(.001f, gs.z));
                mb = Bounds(inst);
                inst.transform.position += new Vector3(oldBounds.center.x - mb.center.x,
                    oldBounds.min.y - mb.min.y, oldBounds.center.z - mb.center.z);

                foreach (var r in grate.GetComponentsInChildren<Renderer>(true))
                    if (r.transform != inst.transform && !r.transform.IsChildOf(inst.transform)) r.enabled = false;

                var material = MaterialFor();
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = material;
                // 等比缩放后门扇比 3.32 m 的拱洞窄，两侧各留一条窄缝。补固定栅片把缝填满，
                // 不拉伸扫描花纹，也不加挡视线的实心板（CH-04）。
                AddGateFillers(grate.parent != null ? grate.parent : grate, mb, material);
                if (!PrefabUtility.SaveAsPrefabAsset(prefab, P1ChurchNave.PrefabPath))
                    throw new IOException("教堂 Prefab 保存失败");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssets();
            Debug.Log("[ChurchGate] CARVED_GATE_APPLIED");
        }

        const float OpeningWidth = 3.32f;

        /// <summary>门扇左右各补一条固定栅片：上下横档、两侧立柱和与门扇同材质的细竖条。</summary>
        static void AddGateFillers(Transform holder, Bounds gate, Material material)
        {
            float left = gate.center.x - OpeningWidth * .5f;
            float right = gate.center.x + OpeningWidth * .5f;
            var root = new GameObject("Gate side fillers");
            root.transform.SetParent(holder, false);
            float bottom = gate.min.y, top = gate.max.y, z = gate.center.z;
            Panel(root.transform, left, gate.min.x, bottom, top, z, material);
            Panel(root.transform, gate.max.x, right, bottom, top, z, material);
        }

        static void Panel(Transform parent, float x0, float x1, float bottom, float top, float z, Material material)
        {
            float width = x1 - x0;
            if (width < .03f) return;
            float mid = (x0 + x1) * .5f;
            Cube(parent, "Gate filler bottom rail", new Vector3(mid, bottom + .025f, z), new Vector3(width, .05f, .05f), material);
            Cube(parent, "Gate filler top rail", new Vector3(mid, top - .025f, z), new Vector3(width, .05f, .05f), material);
            Cube(parent, "Gate filler inner post", new Vector3(x0 + .025f, (bottom + top) * .5f, z), new Vector3(.05f, top - bottom, .05f), material);
            Cube(parent, "Gate filler outer post", new Vector3(x1 - .025f, (bottom + top) * .5f, z), new Vector3(.05f, top - bottom, .05f), material);
            int bars = Mathf.Max(1, Mathf.FloorToInt((width - .10f) / .11f));
            for (int i = 0; i < bars; i++)
            {
                float x = Mathf.Lerp(x0 + .07f, x1 - .07f, bars == 1 ? .5f : i / (float)(bars - 1));
                Cube(parent, "Gate filler bar", new Vector3(x, (bottom + top) * .5f, z),
                    new Vector3(.018f, top - bottom - .10f, .018f), material);
            }
        }

        static void Cube(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, true);
            var scale = parent.lossyScale;
            go.transform.localScale = new Vector3(size.x / Mathf.Max(.001f, scale.x),
                size.y / Mathf.Max(.001f, scale.y), size.z / Mathf.Max(.001f, scale.z));
            go.transform.position = center;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Bounds Bounds(GameObject go)
        {
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        static Material MaterialFor()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Gate_Iron" };
                AssetDatabase.CreateAsset(material, MatPath);
            }
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "large_iron_gate_diff_4k.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "large_iron_gate_nor_gl_4k.exr");
            var importer = AssetImporter.GetAtPath(TexDir + "large_iron_gate_nor_gl_4k.exr") as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            { importer.textureType = TextureImporterType.NormalMap; importer.SaveAndReimport(); }
            if (diff != null) material.SetTexture("_BaseMap", diff);
            if (normal != null) { material.SetTexture("_BumpMap", normal); material.EnableKeyword("_NORMALMAP"); }
            material.SetFloat("_Metallic", .82f);
            material.SetFloat("_Smoothness", .32f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
