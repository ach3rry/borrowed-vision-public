using System;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>沿既有街坊轴线生成有深窗洞、坡屋面和建筑排水的商住楼。</summary>
    internal sealed class IndustrialStreet
    {
        readonly BlockGeometry geo;
        readonly Material masonry, render, iron, slate, wood, baseStone, glass, warm;

        internal IndustrialStreet(BlockGeometry geometry)
        {
            geo = geometry;
            var source = RainyMaterialLibrary.LoadExisting();
            masonry = Finish("Masonry", source.Stone, "#6E4A35", .35f, new Vector2(2, 1));
            render = Finish("Render", source.Plaster, "#CFC4AE", .48f, new Vector2(2, 1));
            iron = Finish("Iron", source.Metal, "#3D434B", .70f, Vector2.one);
            slate = Finish("Slate", source.Roof, "#3D434B", .24f, new Vector2(4, 2));
            wood = Finish("Timber", source.Wood, "#6E4A35", .32f, Vector2.one);
            baseStone = Finish("Plinth", source.Stone, "#3D434B", .35f, new Vector2(2, 1));
            glass = BVBuilder.PbrMat("#14161A", .82f);
            // 保留暗处的灰泥纹理，只给背墙留一层弱暖底光。
            warm = Finish("WarmInterior", source.Plaster, "#6E4A35", .3f, Vector2.one);
            warm.EnableKeyword("_EMISSION");
            warm.SetColor("_EmissionColor", new Color(.075f, .043f, .024f));
            EditorUtility.SetDirty(warm);
        }

        internal void Build(BlockBuilding b)
        {
            Transform home = geo.Group(b.id, new Vector3(b.x, 0, b.z), b.yaw);
            float w = b.width, d = b.depth, h = b.height, wall = -d / 2f;
            bool bookshop = b.id == "Bookshop";
            Material fabric = b.style == 1 ? masonry : render;
            geo.Box("Foundation", new Vector3(0, -.045f, 0), new Vector3(w, .16f, d), baseStone, home, layer: 8);
            geo.Box("PartyWallRear", new Vector3(0, h / 2f, d / 2f), new Vector3(w, h, .28f), fabric, home);
            foreach (float side in new[] { -1f, 1f })
                geo.Box("PartyWall", new Vector3(side * (w - .28f) / 2f, h / 2f, 0), new Vector3(.28f, h, d), fabric, home);

            int upperFloors = h > 8f ? 2 : 1;
            int columns = b.style == 1 && w > 8f ? 4 : 3;
            float floorHeight = (h - 3.12f) / upperFloors;
            for (int row = 0; row < upperFloors; row++)
            {
                float bottom = 3.12f + row * floorHeight;
                float sill = bottom + .62f, head = bottom + floorHeight - .56f;
                float bayWidth = (w - .68f) / columns;
                float openingWidth = Mathf.Min(bayWidth * .65f, b.style == 1 ? 1.30f : 1.48f);
                WallStrip("Spandrel", -w / 2f, w / 2f, bottom, sill, fabric, wall, home);
                WallStrip("LintelCourse", -w / 2f, w / 2f, head, bottom + floorHeight, fabric, wall, home);
                float previous = -w / 2f;
                float doorLine = (b.style == 2 ? -1f : 1f) * (w / 2f - 1.13f);   // 与 Shopfront 同式的门洞中线
                for (int i = 0; i < columns; i++)
                {
                    float x = -w / 2f + .34f + (i + .5f) * bayWidth;
                    // R17b 竖棂对位：最贴近门洞的开间整体吸附到门中线——"门上窗同轴"的经典街屋构图
                    if (Mathf.Abs(x - doorLine) < bayWidth * .42f) x = doorLine;
                    WallStrip("MasonryPier", previous, x - openingWidth / 2f, sill, head, fabric, wall, home);
                    UpperWindow(home, b.id, i, x, wall, sill, head, openingWidth, b.style == 2);
                    previous = x + openingWidth / 2f;
                }
                WallStrip("MasonryPier", previous, w / 2f, sill, head, fabric, wall, home);
            }

            Shopfront(home, b, wall, fabric, bookshop);
            Roof(home, b, fabric);
            Drainage(home, w, h, wall);
        }

        void WallStrip(string name, float left, float right, float low, float high, Material material,
                       float wall, Transform home)
        {
            geo.Box(name, new Vector3((left + right) / 2f, (low + high) / 2f, wall),
                    new Vector3(right - left, high - low, .34f), material, home);
        }

        void UpperWindow(Transform home, string building, int column, float x, float wall, float sill, float head,
                         float width, bool steel)
        {
            float y = (sill + head) / 2f, height = head - sill;
            var bay = geo.Group("RecessedWindow", new Vector3(x, y, wall), parent: home);
            var frame = steel ? iron : wood;
            bool sash = building == "Hotel" && sill < 5f;
            Part("WindowGlass", 0, 0, sash ? P1WindowAssets.StreetPaneDepth : .16f, width, height, .045f, glass, bay, true);
            if (sash)
            {
                P1WindowAssets.PlaceStreet(bay, width, height, column);
                Part("StoneSill", 0, -height / 2f - .025f, -.095f, width + .10f, .064f, .26f, baseStone, bay);
                return;
            }
            foreach (float side in new[] { -1f, 1f })
                Part("WindowJamb", side * (width / 2f - .029f), 0, .091f, .058f, height, .11f, frame, bay);
            // R17b 分格纪律：两棂制——主横棂挂人视绝对高度（sill+1.05 全街同高），上亮子梃压 head-.34。
            // 棂条双层阶梯截面：底板贴玻璃(z.11)，面条在底板街面侧(z.07)——凸出玻璃街面 4.25cm 挂街灯。
            // 注：部件 local +Z = 室内（与 RecessedDoor 同约定），街面恒在 -Z 侧；面条曾误放 z.165(玻璃内侧)，
            // 被 T56 首次执行逮住（面在玻璃后 2.5mm）——面条必须在玻璃外侧，见经验录#17。
            float eyeEdge = Mathf.Clamp((sill + 1.05f - y) / height, -.40f, .40f);
            float topEdge = (head - .34f - y) / height;
            foreach (float edge in new[] { eyeEdge, topEdge, -.5f })
            {
                float ey = edge * (height - .045f);
                Part("Sash", 0, ey, .11f, width, .056f, .055f, frame, bay);
                Part("SashFace", 0, ey, .07f, width, .036f, .05f, frame, bay);
            }
            Part("Mullion", 0, 0, .11f, .056f, height, .055f, frame, bay);
            Part("MullionFace", 0, 0, .07f, .036f, height, .05f, frame, bay);
            Part("StoneSill", 0, -height / 2f - .025f, -.095f, width + .10f, .064f, .26f, baseStone, bay);
        }

        void Shopfront(Transform home, BlockBuilding b, float wall, Material fabric, bool bookshop)
        {
            float w = b.width, half = w / 2f;
            float door = b.style == 2 ? -half + 1.13f : half - 1.13f;
            float glazing = b.style == 2 ? .73f : -.73f;
            float span = w - 2.96f;
            float firstLeft = Mathf.Min(door - .61f, glazing - span / 2f);
            float firstRight = b.style == 2 ? door + .61f : glazing + span / 2f;
            float secondLeft = b.style == 2 ? glazing - span / 2f : door - .61f;
            float secondRight = Mathf.Max(door + .61f, glazing + span / 2f);
            WallStrip("GroundFloorHead", -half, half, 2.68f, 3.12f, fabric, wall, home);
            // 外侧门垛比山墙端面各内收 4mm：原来的端面与 WallSkin 的 Side 面精确共面，
            // 从斜角掠视店门门楣/门框时会出现同向 z-fighting。
            WallStrip("ShopPartyPier", -half + .004f, firstLeft, 0, 2.68f, masonry, wall, home);
            WallStrip("ShopCentralPier", firstRight, secondLeft, 0, 2.68f, masonry, wall, home);
            WallStrip("ShopPartyPier", secondRight, half - .004f, 0, 2.68f, masonry, wall, home);
            Part("ShopPlinth", glazing, .30f, wall - .075f, span, .60f, .30f, baseStone, home, true);
            Part("RecessedDoor", door, 1.30f, wall + .19f, 1.22f, 2.60f, .18f, wood, home, true);
            Part("StoneThreshold", door, .045f, wall - .20f, 1.29f, .09f, .43f, baseStone, home, true);
            Part("Latch", door + .36f, 1.09f, wall + .08f, .085f, .13f, .045f, iron, home);
            Part("Fascia", 0, 2.91f, wall - .205f, w - .55f, .32f, .12f, wood, home);
            Part("FasciaCornice", 0, 3.105f, wall - .227f, w - .48f, .065f, .19f, baseStone, home);
            var pane = Part("DisplayGlass", glazing, 1.63f, wall + .15f, span, 2.06f, .04f, glass, home, true);
            if (bookshop) pane.GetComponent<Renderer>().enabled = false;
            // R17b 棂条浮出玻璃面：阶梯截面（底板搭玻璃+面条前凸 5cm），棂条不再被橱窗玻璃吞掉
            for (int i = 0; i <= 4; i++)
            {
                float bx = glazing + (i / 4f - .5f) * span;
                float bw = i is 0 or 4 ? .085f : .045f;
                Part("ShopGlazingBar", bx, 1.62f, wall + .14f, bw, 2.07f, .06f, wood, home);
                Part("ShopGlazingBarFace", bx, 1.62f, wall + .195f, bw - .018f, 2.07f, .05f, wood, home);
            }
            Part("ShopTransom", glazing, 2.18f, wall + .14f, span, .062f, .06f, wood, home);
            Part("ShopTransomFace", glazing, 2.18f, wall + .193f, span - .05f, .038f, .05f, wood, home);
            if (bookshop)
            {
                Part("BookshopWarmBackwall", glazing, 1.63f, wall + 1.05f, span, 2.08f, .08f, warm, home);
                Part("BookshopWainscot", glazing, .43f, wall + .98f, span, .48f, .065f, wood, home);
                Part("BookshopWainscotCap", glazing, .667f, wall + .93f, span, .045f, .085f, wood, home);
                foreach (float side in new[] { -1f, 1f })
                    Part("DisplayReveal", glazing + side * (span - .09f) / 2f, 1.63f, wall + .57f,
                         .09f, 2.08f, .91f, wood, home);
                for (int i = 0; i < 3; i++)
                {
                    // R17d：书架行整体上移让出橱窗低空——kit_bookshop 陈列台(0.90m)+银行灯(顶1.34m)
                    // 落位后，旧行 .80/.123/.166 与桌面/灯罩穿模；1.44/1.85/2.26 顶行书高至 ~2.53 仍在洞口 2.66 内
                    float shelf = 1.44f + i * .41f;
                    Part("BookshopShelf", glazing, shelf, wall + .64f, span * .80f, .075f, .38f, wood, home);
                    for (int j = 0; j < 9; j++)
                    {
                        float height = .16f + ((i * 5 + j * 3) % 8) * .022f;
                        Part("AbandonedBook", glazing - span * .37f + j * .11f + (i % 2) * 1.12f,
                             shelf + .04f + height / 2f, wall + .59f, .078f, height, .16f, j % 3 == 0 ? render : wood, home);
                    }
                }
            }
            else if (b.style == 2)
                for (int i = 0; i < 5; i++)
                    Part("WorkshopShutterSlat", glazing, .81f + i * .29f, wall + .10f, span * .98f, .24f, .04f, iron, home);
        }

        void Roof(Transform home, BlockBuilding b, Material fabric)
        {
            float half = b.depth / 2f + .22f;
            float pitch = b.style == 1 ? 31f : 25f;
            float rise = half * Mathf.Tan(pitch * Mathf.Deg2Rad);
            float slope = Mathf.Sqrt(half * half + rise * rise);
            foreach (float side in new[] { -1f, 1f })
            {
                var roof = Part("PitchedSlate", 0, b.height + rise / 2f, side * half / 2f,
                                b.width + .40f, .16f, slope + .025f, slate, home);
                roof.transform.localRotation = Quaternion.Euler(side * pitch, 0, 0);
                var gable = Part("GableEnd", side * (b.width - .28f) / 2f, b.height, 0,
                                 .28f, 1, 1, fabric, home);
                gable.GetComponent<MeshFilter>().sharedMesh = GableMesh(b.depth, rise);
            }
            Part("RidgeCap", 0, b.height + rise, 0, b.width + .37f, .11f, .16f, slate, home);
            Part("Chimney", -b.width * .26f, b.height + rise * .81f, .79f,
                 .62f, 1.68f, .65f, masonry, home);
            Part("ChimneyCap", -b.width * .26f, b.height + rise * .81f + .85f, .79f,
                 .8f, .10f, .78f, baseStone, home);
        }

        void Drainage(Transform home, float width, float height, float wall)
        {
            Part("Eaves", 0, height - .05f, wall - .13f, width + .16f, .15f, .29f, wood, home);
            var gutter = geo.Round("EavesGutter", PrimitiveType.Cylinder,
                new Vector3(0, height - .11f, wall - .22f), new Vector3(.12f, (width + .26f) / 2f, .12f), iron, home);
            gutter.transform.localRotation = Quaternion.Euler(0, 0, 90);
            float x = width / 2f - .24f;
            geo.Round("Downpipe", PrimitiveType.Cylinder, new Vector3(x, (height - .51f) / 2f, wall - .23f),
                new Vector3(.085f, (height - .60f) / 2f, .085f), iron, home);
            for (float y = 1.1f; y < height - .2f; y += 2.15f)
                Part("PipeBracket", x, y, wall - .195f, .12f, .045f, .115f, iron, home);
            for (int i = 0; i < 4; i++)
                Part("DrainGrating", x + (i - 1.5f) * .06f, .008f, wall - .30f, .035f, .018f, .31f, iron, home);
        }

        GameObject Part(string name, float x, float y, float z, float w, float h, float d, Material mat,
                        Transform home, bool collision = false) =>
            geo.Box(name, new Vector3(x, y, z), new Vector3(w, h, d), mat, home, collision);

        internal static Mesh GableMesh(float depth, float rise)
        {
            string path = FormattablePath(depth, rise);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            float half = depth / 2f;
            mesh = new Mesh { name = "StreetGable" };
            mesh.vertices = new[] { new Vector3(-.5f, 0, -half), new Vector3(-.5f, rise, 0),
                new Vector3(-.5f, 0, half), new Vector3(.5f, 0, -half), new Vector3(.5f, rise, 0),
                new Vector3(.5f, 0, half) };
            mesh.uv = new[] { Vector2.zero, new Vector2(.5f, 1), Vector2.right,
                Vector2.zero, new Vector2(.5f, 1), Vector2.right };
            mesh.triangles = new[] { 0, 2, 1, 3, 4, 5 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static string FormattablePath(float depth, float rise) =>
            FormattableString.Invariant($"{BlockGeometry.ArtPath}Meshes/StreetGable_{depth:F1}_{rise:F2}.asset");

        static Material Finish(string name, Material source, string hex, float smoothness, Vector2 tiling)
        {
            string path = $"{BlockGeometry.ArtPath}Materials/Street_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source.shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.CopyPropertiesFromMaterial(source);
            ColorUtility.TryParseHtmlString(hex, out var tint);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetFloat("_BumpScale", Mathf.Min(1f, source.GetFloat("_BumpScale")));
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
