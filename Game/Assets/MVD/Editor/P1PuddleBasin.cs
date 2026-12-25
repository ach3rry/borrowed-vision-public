using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>#22 试作单元：浅碟形凹陷（主街 JSON 布局第 2 号水坑，贴南排水沟）。
    /// 几何针而非贴地薄片：**附着到可见的套件路面（R17g StreetSurface_*）**——旧 MainStreetAsphalt 是
    /// layer 8（ReflectionOnly）且顶面被套件面抬高约 12mm，贴错附着面等于没做（第一轮实拍 diff=0 的教训）。
    /// 原套件顶面由带矩形孔的周边网格替代，原 Renderer 失活、Collider 保留；盆面 = 套件面顶点高度 +
    /// 0.3mm 抬升；UV 用套件面网格顶点仿射拟合，贴图连续。水面为低于盘缘的独立水平面，反射用独立小 RT
    /// 按真实水面高度取像。盘内重叠旧水片按米制椭圆退役。湿润平滑度渐变尚未接入，留待顶点色湿微件后续单元。</summary>
    public static class P1PuddleBasin
    {
        const string ArtDir = TownMVDGenerator.Root + "Art/Dressing/";
        const string MeshDir = "Assets/Art/RainyTown/Meshes/";

        /// <summary>布局 JSON 里的试作水坑（x=-44, z=-3.8，radiusX=1.5, radiusZ=.7）。</summary>
        public const int LayoutIndex = 2;

        public const float WetSmoothness = .95f;      // 盆心饱和湿面
        public const float BaseSmoothness = .63f;

        [MenuItem("Tools/Group 9/P1/P1 Puddle Basin (Prototype #22)")]
        public static void RunFromMenu()
        {
            if (Application.isBatchMode || EditorSceneManager.GetActiveScene().path != TitleSceneBuilder.GameScenePath)
                EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);   // 批处理/空场景时自开主场景
            Apply();
        }

        /// <summary>幂等：容器由 BVBuilder.Root 清空重建；材质/网格资产按路径复用。</summary>
        public static string Apply()
        {
            var root = BVBuilder.Root("P1_PuddleBasin");
            var data = JsonUtility.FromJson<RainyStreetPolish.PuddleLayout>(
                File.ReadAllText(TownMVDGenerator.Root + "Data/town_rainy_layout.json"));
            var p = data.puddles[LayoutIndex];
            float rx = p.radiusX * BasinGrowX, rz = p.radiusZ * BasinGrowZ;
            var center = new Vector2(p.x, p.z);
            float hx = rx + PuddleBasinMath.RingFade + .15f;
            float hz = rz + PuddleBasinMath.RingFade + .15f;

            int retired = RetireOverlaps(new[] { GameObject.Find("P0_StreetPolish")?.transform,
                                                 GameObject.Find("P1_Dressing")?.transform },
                center, rx, rz);

            var surface = FindSurface(center);
            float baseY = surface.bounds.max.y;
            var surfaceMat = surface.sharedMaterial;

            var uvFit = FitSurfaceUv(surface);
            float vRow = uvFit(0f, 0f).y;

            // 原套件顶面必须真正让位：生成「原侧面/底面 + 顶面矩形孔周边」的替换网格，
            // 原 Renderer 失活但 Collider 原样保留；否则盆和低于原路面的水面仍被原顶面遮住。
            var surroundMesh = SaveMesh(BuildSurroundMesh(surface, center, hx, hz, baseY, uvFit),
                MeshDir + "P1_StreetSurround02.asset");
            var surroundGo = new GameObject("BasinRoadSurround02") { layer = surface.gameObject.layer };
            surroundGo.transform.SetParent(root, false);   // 网格顶点已是世界坐标
            surroundGo.AddComponent<MeshFilter>().sharedMesh = surroundMesh;
            var surroundRenderer = surroundGo.AddComponent<MeshRenderer>();
            surroundRenderer.sharedMaterial = surfaceMat;
            surroundRenderer.shadowCastingMode = surface.shadowCastingMode;
            surface.enabled = false;

            // 套件面 UV 实测为一维条带（u 沿路长平铺、v 恒定——见 [P1] UV 拟合诊断日志）：
            // 盆 UV 钉在同一条采样行上，albedo/法线与路面同源，天然无缝。
            // 湿润环的平滑度渐变无法在 1D UV 上用贴图表达（窗口退化为单行）——留给后续单元用
            // 顶点色湿润微件着色器做（议题方法 B 本就预留顶点色/局部遮罩路线）；本单元盆面统一湿面平滑度。
            var wetMat = LoadOrCreate(ArtDir + "P1_Basin_Road_Wet.mat", () =>
            {
                var m = new Material(surfaceMat) { name = "P1_Basin_Road_Wet" };
                AssetDatabase.CreateAsset(m, ArtDir + "P1_Basin_Road_Wet.mat");
                return m;
            });
            wetMat.shader = surfaceMat.shader;            // 材质资产复用但跟随套件面升级
            wetMat.CopyPropertiesFromMaterial(surfaceMat);
            wetMat.name = "P1_Basin_Road_Wet";
            wetMat.SetFloat("_Smoothness", WetSmoothness);
            wetMat.SetFloat("_Metallic", 0f);
            wetMat.SetTextureScale("_MetallicGlossMap", Vector2.one);
            wetMat.SetTextureOffset("_MetallicGlossMap", Vector2.zero);
            wetMat.SetTexture("_MetallicGlossMap", null);   // 上轮可能写入过遮罩，幂等清掉
            // 套件面 UV 一维条带（v 恒定）：法线贴图在同一退化 UV 上会采出高频条纹伪影，克隆面直接用平法线。
            wetMat.SetTexture("_BumpMap", null);
            wetMat.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(wetMat);

            var basinMesh = SaveMesh(BuildBasinMesh(rx, rz, hx, hz, 56, 35,
                (x, z) => new Vector2(uvFit(x + center.x, z + center.y).x, vRow)), MeshDir + "P1_BasinRoad02.asset");
            var basinGo = new GameObject("BasinRoad02") { layer = surface.gameObject.layer };
            basinGo.transform.SetParent(root, false);
            basinGo.transform.position = new Vector3(center.x, baseY, center.y);
            basinGo.AddComponent<MeshFilter>().sharedMesh = basinMesh;
            var basinRenderer = basinGo.AddComponent<MeshRenderer>();
            basinRenderer.sharedMaterial = wetMat;
            basinRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 水面：低于盘缘 WaterDrop 的水平面，复用 P0 的椭圆水面网格与 Puddle.shader
            float waterY = baseY + PuddleBasinMath.RimBias - PuddleBasinMath.WaterDrop;
            float frac = PuddleBasinMath.WaterlineFraction(rx, rz);
            var waterMat = LoadOrCreate(ArtDir + "P1_BasinPuddle_Water.mat", () =>
            {
                var m = new Material(RainyMaterialLibrary.LoadExisting().Puddle)
                {
                    name = "P1_BasinPuddle_Water"   // 名含 puddle：IsWaterMaterial 保护不被大气针覆写
                };
                AssetDatabase.CreateAsset(m, ArtDir + "P1_BasinPuddle_Water.mat");
                return m;
            });
            waterMat.SetFloat("_RippleStrength", .0015f);   // 无雨世界：只留轻微环境波动（幂等重设）
            waterMat.SetFloat("_RingStrength", 0f);         // 无雨：雨滴同心环关闭（#22 点名项；P0 旧材质默认 1 不动）
            // 编辑态回退矩阵：反射 uv 恒映射到 (2,2)（valid=0），Puddle.shader 干净回退纯水色——
            // 未设矩阵时单位阵会在编辑器取景里产出带状伪影（QA 俯拍条纹的教训）；运行态由反射 rig 覆写。
            waterMat.SetMatrix("_WorldToReflectionClip", new Matrix4x4(
                new Vector4(0, 0, 0, 2), new Vector4(0, 0, 0, 2),
                new Vector4(0, 0, 0, 0), new Vector4(0, 0, 0, 1)));
            EditorUtility.SetDirty(waterMat);   // 材质属性 setter 不自动标脏，缺这行回退矩阵不落盘
            var waterMesh = new RainyMesh();
            waterMesh.WaterOval(frac * rx * .94f, frac * rz * .94f, 220415);
            var waterGo = new GameObject("BasinWater02") { layer = 11 };
            waterGo.transform.SetParent(root, false);
            waterGo.transform.position = new Vector3(center.x, waterY, center.y);
            waterGo.AddComponent<MeshFilter>().sharedMesh = waterMesh.Save(MeshDir + "P1_BasinWater02.asset");
            var waterRenderer = waterGo.AddComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = waterMat;
            waterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 独立反射：水面高度与 P0 的 .019 不同，按议题不能共用同一反射平面
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game != null && game.Player != null && game.Player.View != null)
            {
                var rigGo = new GameObject("BasinReflection02");
                rigGo.transform.SetParent(root, false);
                var rig = rigGo.AddComponent<PlanarPuddleReflection>();
                rig.Source = game.Player.View;
                rig.WaterMaterials = new[] { waterMat };
                rig.PlaneY = waterY;
                rig.Width = 480; rig.Height = 270;   // 单坑小 RT：性能门留待 #17 实测
                rig.MaxUpdatesPerSecond = 12;
            }
            else
            {
                Debug.LogWarning("[P1] 场景缺玩家相机——凹盆反射未接线（水面仍以湿面回退渲染）。");
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"水坑凹陷试作：附着 {surface.name}（顶 {baseY * 1000:0.#}mm）、盘心 ({center.x:0.#},{center.y:0.#}) " +
                   $"深 {PuddleBasinMath.DishDepth * 1000:0}mm、水面低于盘缘 {PuddleBasinMath.WaterDrop * 1000:0}mm、" +
                   $"周边带宽 {PuddleBasinMath.RingFade:0.##}m（平滑度渐变未接入）、退役重叠水片 {retired} 片。";
        }

        /// <summary>盆缘相对 JSON 水坑半径的放大系数：湿碟略大于水面。</summary>
        public const float BasinGrowX = 1.45f, BasinGrowZ = 1.6f;

        /// <summary>找到覆盖盆心的可见套件路面（R17g StreetSurface_*），同点重叠取顶面最低者（路面而非缘石）。</summary>
        public static MeshRenderer FindSurface(Vector2 center)
        {
            MeshRenderer best = null;
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.name.StartsWith("StreetSurface") || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds;
                if (center.x < b.min.x - .5f || center.x > b.max.x + .5f) continue;
                if (center.y < b.min.z - .5f || center.y > b.max.z + .5f) continue;
                if (best == null || b.max.y < best.bounds.max.y) best = r;
            }
            if (best == null)
                throw new MissingReferenceException("盆心没有 StreetSurface_* 套件路面——R17g 换装未跑或布局位置越界。");
            return best;
        }

        /// <summary>退役盘形范围内的旧贴地水片（P0/P1 两套都查），只动名字以 Puddle 开头的。</summary>
        public static int RetireOverlaps(Transform[] containers, Vector2 center, float rx, float rz)
        {
            int count = 0;
            foreach (var container in containers)
            {
                if (container == null) continue;
                foreach (Transform child in container)
                {
                    if (!child.name.StartsWith("Puddle") || !child.gameObject.activeSelf) continue;
                    var pos = child.position;
                    float dx = (pos.x - center.x) / (rx * 1.05f), dz = (pos.z - center.y) / (rz * 1.05f);
                    if (dx * dx + dz * dz < 1f)
                    {
                        child.gameObject.SetActive(false);
                        count++;
                    }
                }
            }
            return count;
        }

        /// <summary>可见路面的局部替换：原侧面/底面原样保留，原顶面替换为围绕矩形孔的四块平面。
        /// 输出网格使用世界坐标；原对象失活的只是 Renderer，碰撞与源网格资产均不动。</summary>
        public static Mesh BuildSurroundMesh(MeshRenderer surface, Vector2 holeCenter, float hx, float hz,
            float topY, Func<float, float, Vector2> uvMap)
        {
            var source = surface.GetComponent<MeshFilter>().sharedMesh;
            var sourceVertices = source.vertices;
            var sourceUv = source.uv;
            var sourceTriangles = source.triangles;
            var vertices = new List<Vector3>(sourceVertices.Length + 16);
            var uvs = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(sourceTriangles.Length + 24);
            var remap = new int[sourceVertices.Length];
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;
            var xf = surface.transform;

            int CopyVertex(int sourceIndex)
            {
                if (remap[sourceIndex] < 0)
                {
                    remap[sourceIndex] = vertices.Count;
                    vertices.Add(xf.TransformPoint(sourceVertices[sourceIndex]));
                    uvs.Add(sourceIndex < sourceUv.Length ? sourceUv[sourceIndex] : Vector2.zero);
                }
                return remap[sourceIndex];
            }

            for (int i = 0; i < sourceTriangles.Length; i += 3)
            {
                int ia = sourceTriangles[i], ib = sourceTriangles[i + 1], ic = sourceTriangles[i + 2];
                var a = xf.TransformPoint(sourceVertices[ia]);
                var b = xf.TransformPoint(sourceVertices[ib]);
                var c = xf.TransformPoint(sourceVertices[ic]);
                if (Vector3.Cross(b - a, c - a).normalized.y > .65f) continue;   // 原顶面整体由周边网格替代
                triangles.Add(CopyVertex(ia)); triangles.Add(CopyVertex(ib)); triangles.Add(CopyVertex(ic));
            }

            var bounds = surface.bounds;
            float x0 = Mathf.Max(bounds.min.x, holeCenter.x - hx), x1 = Mathf.Min(bounds.max.x, holeCenter.x + hx);
            float z0 = Mathf.Max(bounds.min.z, holeCenter.y - hz), z1 = Mathf.Min(bounds.max.z, holeCenter.y + hz);
            AddTopRect(bounds.min.x, x0, bounds.min.z, bounds.max.z);
            AddTopRect(x1, bounds.max.x, bounds.min.z, bounds.max.z);
            AddTopRect(x0, x1, bounds.min.z, z0);
            AddTopRect(x0, x1, z1, bounds.max.z);

            var mesh = new Mesh { name = "P1_StreetSurround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;

            void AddTopRect(float minX, float maxX, float minZ, float maxZ)
            {
                if (maxX - minX < 1e-5f || maxZ - minZ < 1e-5f) return;
                int start = vertices.Count;
                foreach (var corner in new[] { new Vector2(minX, minZ), new Vector2(maxX, minZ),
                    new Vector2(maxX, maxZ), new Vector2(minX, maxZ) })
                {
                    vertices.Add(new Vector3(corner.x, topY, corner.y));
                    uvs.Add(uvMap(corner.x, corner.y));
                }
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
        }

        /// <summary>浅盆网格：矩形网格叠加椭圆碟形凹陷，盆缘 C1 相切、盆外严格回平，整体抬 RimBias 防 z-fighting。
        /// uv0 = 世界 (x,z) 的路面 UV 仿射拟合（贴图连续）。</summary>
        public static Mesh BuildBasinMesh(float rx, float rz, float hx, float hz, int nx, int nz,
            Func<float, float, Vector2> uvMap)
        {
            var mesh = new Mesh { name = "P1_BasinRoad" };
            var verts = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[verts.Length];
            int i = 0;
            for (int iz = 0; iz <= nz; iz++)
                for (int ix = 0; ix <= nx; ix++)
                {
                    float x = -hx + 2f * hx * ix / nx, z = -hz + 2f * hz * iz / nz;
                    verts[i] = new Vector3(x, PuddleBasinMath.RimBias - PuddleBasinMath.Depression(rx, rz, x, z), z);
                    uvs[i] = uvMap(x, z);
                    i++;
                }
            var tris = new int[nx * nz * 6];
            int t = 0;
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = iz * (nx + 1) + ix, b = a + 1, c = a + nx + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>套件面顶面顶点（世界 y 距最高点 2mm 内）对 (u,v)=f(x,z) 做最小二乘仿射拟合。</summary>
        public static Func<float, float, Vector2> FitSurfaceUv(MeshRenderer surface)
        {
            var mesh = surface.GetComponent<MeshFilter>().sharedMesh;
            var xf = surface.transform;
            var verts = mesh.vertices;
            var uvs = mesh.uv;
            float top = surface.bounds.max.y;
            double sx = 0, sz = 0, sxx = 0, szz = 0, sxz = 0;
            double su = 0, sux = 0, suz = 0, sv = 0, svx = 0, svz = 0;
            int n = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                var w = xf.TransformPoint(verts[i]);
                if (Mathf.Abs(w.y - top) > .002f) continue;
                double x = w.x, z = w.z;
                double u = i < uvs.Length ? uvs[i].x : 0, v = i < uvs.Length ? uvs[i].y : 0;
                sx += x; sz += z; sxx += x * x; szz += z * z; sxz += x * z;
                su += u; sux += u * x; suz += u * z;
                sv += v; svx += v * x; svz += v * z;
                n++;
            }
            if (n < 3) throw new InvalidOperationException("套件路面顶面顶点不足，UV 仿射拟合失败。");
            var M = new double[3, 3] { { n, sx, sz }, { sx, sxx, sxz }, { sz, sxz, szz } };
            var a = Solve3(M, new[] { su, sux, suz });
            var b = Solve3(M, new[] { sv, svx, svz });
            double rss = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                var w = xf.TransformPoint(verts[i]);
                if (Mathf.Abs(w.y - top) > .002f) continue;
                double ex = w.x, ez = w.z;
                double eu = a[0] + a[1] * ex + a[2] * ez - (i < uvs.Length ? uvs[i].x : 0);
                double ev = b[0] + b[1] * ex + b[2] * ez - (i < uvs.Length ? uvs[i].y : 0);
                rss += eu * eu + ev * ev;
            }
            Debug.Log($"[P1] UV 拟合 n={n} u=({a[0]:0.###}+{a[1]:0.#####}x{a[2]:+0.#####}z) v=({b[0]:0.###}+{b[1]:0.#####}x{b[2]:+0.#####}z) RMS={Mathf.Sqrt((float)(rss / n)):0.####}");
            return (x, z) => new Vector2((float)(a[0] + a[1] * x + a[2] * z), (float)(b[0] + b[1] * x + b[2] * z));
        }

        /// <summary>网格资产落地（存在则覆写内容），返回资产网格供渲染器引用。</summary>
        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.vertices = mesh.vertices; existing.uv = mesh.uv; existing.triangles = mesh.triangles;
            existing.RecalculateNormals(); existing.RecalculateTangents(); existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            return existing;
        }

        static Material LoadOrCreate(string path, Func<Material> create)
            => AssetDatabase.LoadAssetAtPath<Material>(path) ?? create();

        static double[] Solve3(double[,] M, double[] rhs)
        {
            double Det(double a, double b, double c, double d, double e, double f, double g, double h, double i)
                => a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
            double d0 = Det(M[0, 0], M[0, 1], M[0, 2], M[1, 0], M[1, 1], M[1, 2], M[2, 0], M[2, 1], M[2, 2]);
            if (Math.Abs(d0) < 1e-12) throw new InvalidOperationException("路面 UV 退化（共线），无法拟合。");
            var out_ = new double[3];
            for (int k = 0; k < 3; k++)
            {
                var T = (double[,])M.Clone();
                T[0, k] = rhs[0]; T[1, k] = rhs[1]; T[2, k] = rhs[2];
                out_[k] = Det(T[0, 0], T[0, 1], T[0, 2], T[1, 0], T[1, 1], T[1, 2], T[2, 0], T[2, 1], T[2, 2]) / d0;
            }
            return out_;
        }
    }

    /// <summary>凹盆纯数学（EditMode 可测）：椭圆碟形剖面、水面线、湿润渐变。</summary>
    public static class PuddleBasinMath
    {
        /// <summary>碟深 24mm（议题建议 1–4cm 起点）。</summary>
        public const float DishDepth = .024f;
        /// <summary>水面低于盘缘 10mm：凹底可见 ≥14mm。</summary>
        public const float WaterDrop = .010f;
        /// <summary>盘缘外的湿润过渡环宽度（米）。</summary>
        public const float RingFade = .45f;
        /// <summary>整体抬升量：盆面严格高于路面，杜绝共面 z-fighting（0.3mm 不可见）。</summary>
        public const float RimBias = .0003f;

        /// <summary>椭圆归一化半径（盘缘=1）。</summary>
        public static float Ellipse(float rx, float rz, float x, float z)
            => Mathf.Sqrt((x / rx) * (x / rx) + (z / rz) * (z / rz));

        /// <summary>凹陷深度：盘缘 C1 相切（smoothstep 端点导数为零），盘外为 0。</summary>
        public static float Depression(float rx, float rz, float x, float z)
        {
            float r = Ellipse(rx, rz, x, z);
            if (r >= 1f) return 0f;
            float s = 1f - (3f * r * r - 2f * r * r * r);   // 1 - smoothstep(0,1,r)
            return DishDepth * Mathf.Pow(s, 1.6f);
        }

        /// <summary>湿润度：盘内全湿，盘缘外约 RingFade 米内平滑渐干，之外为 0。</summary>
        public static float Wetness(float x, float z, float rx, float rz)
        {
            float r = Ellipse(rx, rz, x, z);
            float fade = RingFade / Mathf.Max(rx, rz);   // 米 → 归一化半径（椭圆近似）
            return 1f - Mathf.Clamp01((r - 1f) / fade);
        }

        /// <summary>水面线：凹陷深度恰为 WaterDrop 的归一化半径（二分），恒在 (0,1) 内。</summary>
        public static float WaterlineFraction(float rx, float rz)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * .5f;
                if (Depression(rx, rz, mid * rx, 0f) > WaterDrop) lo = mid; else hi = mid;
            }
            return (lo + hi) * .5f;
        }
    }
}
