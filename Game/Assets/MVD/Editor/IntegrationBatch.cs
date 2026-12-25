using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 集成批处理：开正式图 → NPC 动作接线 → 壁炉质感应用 → 教堂文物落位 → Z-fight 扫描 → 存场景 →
    /// 记录教堂、住宅入口、壁炉和酒馆的场景视图。批处理入口：
    /// -executeMethod Group9.MVD.Editor.IntegrationBatch.RunAll
    /// </summary>
    public static class IntegrationBatch
    {
        public static void RunAll()
        {
            // 集中执行（工程规范 3）：剧情数据烘焙 → 场景集成 → 验收截图，一次批处理完成。
            AlphaStoryBake.Run();

            var scene = EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);

            NpcAnimationSetup.Run();
            HearthQualityPass.Apply();
            PlaceChurchArtifacts();

            HearthQualityPass.ScanZFighting();

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("场景集成保存失败。");
            TownGuidanceBake.Run();
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            ValidateCast();

            var altarLook = FindRendererTop("Embroidered fall");
            var altarCam = altarLook + new Vector3(0f, .8f, -6.2f);
            Capture("church_altar", altarCam, altarLook);
            var figure = GameObject.Find("Alpha_Ferryman").transform;
            var face = figure.position + Vector3.up * 1.69f;
            Capture("ferryman", face + figure.forward * 1.03f + figure.right * .21f, face);
            var house = GameObject.Find("Alpha_AnthonyHouse").transform;
            Capture("anthony_entry", house.TransformPoint(new Vector3(1.65f, 1.57f, -2.65f)),
                house.TransformPoint(new Vector3(2.85f, 1.16f, 0f)));
            var home = GameObject.Find("Alpha_RepairmanHouse").GetComponent<RepairmanResidence>();
            Capture("home_entry", home.Entry.position + new Vector3(1.4f, 1.58f, 3.4f),
                home.Entry.position + new Vector3(0, 1.14f, .65f));
            void OpenView(string id, HouseDoor door, Vector3 eyePos, Vector3 target)
            {
                var leaf = door.Leaf;
                var closed = leaf.localRotation;
                try
                {
                    leaf.localRotation = closed * Quaternion.Euler(0, door.OpenAngle, 0);
                    Capture(id, eyePos, target);
                }
                finally { leaf.localRotation = closed; }
            }
            OpenView("anthony_open", house.Find("Doors/FrontDoor").GetComponent<HouseDoor>(),
                house.TransformPoint(new Vector3(2.46f, 1.48f, -1.5f)), house.TransformPoint(new Vector3(3f, 1.24f, .35f)));
            OpenView("home_open", home.FrontDoor, home.Entry.position + new Vector3(-.4f, 1.48f, 2.1f),
                home.Entry.position + new Vector3(.12f, 1.24f, .25f));
            var seat = GameObject.Find("Anchor_PianoSeat").transform;
            var piano = Object.FindObjectsByType<UprightPiano>(FindObjectsInactive.Exclude).First();
            var toward = Vector3.ProjectOnPlane(piano.transform.position - seat.position, Vector3.up).normalized;
            Capture("tavern_piano", seat.position + Vector3.up * 1.48f - toward * .75f,
                seat.position + toward + Vector3.up * .84f);
            var street = TownLayoutConfig.TavernStairs;
            Capture("tavern_street", street + new Vector3(3f, 3.5f, -3f), street + Vector3.right * 2.5f);
            var corner = home.Entry.position + new Vector3(-3.05f, 1.5f, .7f);
            Capture("home_corner", corner + new Vector3(-3.3f, .2f, 3.3f), corner);
            // 住宅壁炉：用预制体自带的 "Fire inspection eye" 观察点当机位（自动猜方向会怼墙）。
            var fires = Object.FindObjectsByType<ProceduralFire.ProceduralFireController>(FindObjectsInactive.Exclude);
            var eye = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Fire inspection eye");
            var hearth = eye != null
                ? fires.OrderBy(f => (f.transform.position - eye.position).sqrMagnitude).FirstOrDefault()
                : fires.FirstOrDefault();
            if (hearth != null)
            {
                var p = hearth.transform.position;
                var camPos = eye != null ? eye.position : p + new Vector3(0f, 1.35f, -1.7f);
                Capture("hearth", camPos, p + Vector3.up * .3f);
            }

        }

        internal static void ValidateCast()
        {
            var director = Object.FindObjectsByType<AlphaStoryDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            var church = GameObject.Find("Alpha_ChurchNave").transform;
            var house = GameObject.Find("Alpha_AnthonyHouse").transform;
            var bar = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar").transform;
            if (director.Npcs.Count != 4 || !director.Tableau || !director.Tableau.Bishop || !director.Tableau.Ferryman)
                throw new InvalidDataException("剧情人物或内室引用不完整。");
            void Check(string name, Transform parent, Vector3 expected)
            {
                var actor = director.Npcs.Single(n => n && n.name == name).transform;
                if (!actor.IsChildOf(parent) || Vector3.Distance(actor.position,expected) > .015f)
                    throw new InvalidDataException($"{name} 实际 {actor.position:F3}，锚点 {expected:F3}");
                Debug.Log($"[Cast] {name} {actor.position:F3}");
            }
            Check("Alpha_Anthony", house, house.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Anchor_Bedroom").position);
            Check("Alpha_Ivan", bar, bar.GetComponentsInChildren<Transform>(true).Single(t=>t.name==P1TavernInterior.AnchorIvan).position);
            Check("Alpha_Bishop", church, church.TransformPoint(ChurchStep12Layout.BishopNave));
            Check("Alpha_Ferryman", church, church.Find("Anchor_FerrymanReveal").position);
        }

        static void PlaceChurchArtifacts()
        {
            // 扫描件以底面中心定位，坐标以教堂模型原点为基准。
            var church = GameObject.Find("Alpha_ChurchNave");
            if (!church) throw new InvalidDataException("场景缺 Alpha_ChurchNave。");
            var artifacts = new (string path, string name, Vector3 at, float scale)[]
            {
                ("CrossLiudolf/Cross_Liudolf_LOD0", "Cross_Liudolf", new Vector3(-.54f, 1.217f, 18.74f), 1f),
                ("PortableAltarGertrude/Altar_Gertrude_LOD0", "Altar_Gertrude", new Vector3(0f, 1.22f, 18.35f), .85f),
                ("CrossGertrude/Cross_Gertrude_LOD0", "Cross_Gertrude", new Vector3(.54f, 1.217f, 18.74f), 1f),
            };
            foreach (var a in artifacts)
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Props/ClevelandMuseum/{a.path}.fbx") == null)
                    throw new FileNotFoundException("教堂文物缺失", a.path);

            var holder = church.transform.Find("GeneratedArtifacts");
            if (holder == null)
            {
                var go = new GameObject("GeneratedArtifacts");
                holder = go.transform;
                holder.SetParent(church.transform, false);
            }
            while (holder.childCount > 0) Object.DestroyImmediate(holder.GetChild(holder.childCount - 1).gameObject);

            foreach (var a in artifacts)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Props/ClevelandMuseum/{a.path}.fbx");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                instance.name = a.name;
                instance.transform.SetParent(holder, false);
                instance.transform.localScale = Vector3.one * a.scale;
                if (a.name == "Cross_Liudolf")
                    instance.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                else if (a.name == "Cross_Gertrude")
                    // 保留扫描件的轴向校正，镶嵌面朝向中殿。
                    instance.transform.localRotation = new Quaternion(.77048934f, 0f, .6374529f, 0f);
                // 扫描件 pivot 不统一：底面贴台面 y、xz 中心对齐目标点——全部在容器局部空间完成。
                var target = church.transform.TransformPoint(a.at);
                instance.transform.position = target;
                var bounds = CombinedBounds(instance);
                instance.transform.position += target - new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                Debug.Log($"[Artifact] {a.name} {CombinedBounds(instance)}");
            }
            Debug.Log($"[集成] 教堂文物落位 {artifacts.Length} 件（容器 {holder.name}，局部锚点，随教堂迁移）。");
        }

        static Bounds CombinedBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        static Vector3 FindRendererTop(string namePart)
        {
            var r = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(x => x.name.Contains(namePart));
            return r != null ? r.bounds.center + Vector3.up * r.bounds.extents.y
                             : (AnchorNamed("Anchor_NaveCenter")?.position + Vector3.up ?? Vector3.up);
        }

        static Transform AnchorNamed(string name)
        {
            var anchors = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name).ToList();
            return anchors.Count > 0 ? anchors[0] : null;
        }

        static void Capture(string id, Vector3 pos, Vector3 look)
        {
            var go = new GameObject("Capture_" + id);
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = .03f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 55f;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            const int W = 1600, H = 900;
            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            var previousActive = RenderTexture.active;
            Texture2D image = null;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Game/Logs/VisualAudit/integration"));
            try
            {
                RenderTexture.active = rt;
                cam.Render();
                cam.Render();
                image = new Texture2D(W, H, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                image.Apply();
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, id + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (image != null) Object.DestroyImmediate(image);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
            Debug.Log("[集成] 截图 " + id + " → " + folder);
        }
    }
}
