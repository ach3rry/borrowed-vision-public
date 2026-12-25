using System;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    static partial class ChurchStep12Layout
    {
        const string StoneAssets = "Assets/Art/Environment/Architecture/Church/";
        const float OuterHalf = 7f;
        const float Wall = .55f;
        const float SideX = OuterHalf - Wall / 2f;
        const float GateZ = 20.25f;
        const float InnerWallZ = GateZ + .225f + 3.5f + Wall / 2f;
        const float Extension = InnerWallZ - 22f;
        internal const float RearZ = 28f + Extension;
        const float InnerTop = 5.74f;
        const float Platform = .24f;
        const float BayStep = 3.5f;

        static Material ChurchMaterial(string id) => Need<Material>(StoneAssets + "Church_" + id + "_Urp.mat");

        static void BuildArchitecture(Transform parent)
        {
            var p = Node(parent, ArchitectureName, Vector3.zero);
            var stone = Need<Material>("Assets/Art/Environment/EnvKit/Materials/Env_Stone_OldMasonry.mat");
            var trim = ChurchMaterial("Stone_DressedEdges");
            var roof = ChurchMaterial("Roof_Slate");
            var floor = Need<Material>("Assets/Art/Props/RoomKit/Tavern/ChurchMonasteryStone.mat");
            var blue = Glass("Cold blue", "#364E7E");
            var copper = Glass("Patina amber", "#B79A5D");
            var ruby = Glass("Oxide red", "#763D48");
            var lead = ChurchMaterial("Iron");

            Slab(p, "Foundation", 14f, 0f, RearZ, -.45f, -.12f, stone);
            Slab(p, "Floor nave", 12.9f, 0f, 18f, -.12f, 0f, floor);
            Slab(p, "Floor raised chancel and inner room", 12.9f, 18f, RearZ, -.12f, Platform, floor);
            Slab(p, "Floor chancel lower step", 3.8f, 17.4f, 18f, 0f, .12f, trim);
            Slab(p, "Floor chancel upper step", 3.8f, 17.7f, 18f, .12f, Platform, trim);
            Slab(p, "Floor aisle inlay", 1.9f, .56f, 17.35f, 0f, .009f, trim, false);
            Slab(p, "Forecourt paving", 7.8f, -6f, -.96f, -.56f, -.45f, floor);
            for (int step = 0; step < 3; step++)
                Slab(p, "Entry step " + (step + 1), 3.2f, -.96f + step * .32f, 0f, -.45f, -.30f + step * .15f, trim);

            Facade(p, stone, trim, roof, lead, new[] { blue, copper, ruby });
            foreach (int side in new[] { -1, 1 })
            {
                float x = SideX * side;
                float aisle = 3.75f * side;
                float cursor = Wall;
                for (int bay = 0; bay < 4; bay++)
                {
                    float z = 5.75f + BayStep * bay;
                    float gap = .925f;
                    WallRun(p, "Aisle wall", x, cursor, z - gap, 0f, 5.5f, stone);
                    WallRun(p, "Aisle sill", x, z - gap, z + gap, 0f, .90f, stone);
                    WallRun(p, "Aisle head", x, z - gap, z + gap, 4.25f, 5.5f, stone);
                    var turn = Quaternion.Euler(0f, 90f, 0f);
                    Lancet(p, new Vector3(x, .9f, z), turn, 1.85f, 3.35f, trim, lead, blue, copper);

                    WallRun(p, "Clerestory sill", aisle, z - 1.75f, z + 1.75f, 5.2f, 7.6f, stone);
                    WallRun(p, "Clerestory crown", aisle, z - 1.75f, z + 1.75f, 9.9f, 10.45f, stone);
                    WallRun(p, "Clerestory mull pier", aisle, z - 1.75f, z - .90f, 7.6f, 9.9f, stone);
                    WallRun(p, "Clerestory mull pier", aisle, z + .90f, z + 1.75f, 7.6f, 9.9f, stone);
                    Lancet(p, new Vector3(aisle, 7.6f, z), turn, 1.8f, 2.3f, trim, lead, copper, blue);
                    cursor = z + gap;
                }
                WallRun(p, "Aisle wall rear", x, cursor, RearZ, 0f, 5.5f, stone);
                WallRun(p, "Chancel high wall", aisle, 18f, RearZ, 5.5f, 10.45f, stone);
                WallRun(p, "Porch high return", aisle, Wall, 4f, 5.5f, 10.45f, stone);
                WallRun(p, "Inner side wall", side * 2.925f, InnerWallZ + Wall/2, RearZ - Wall, Platform, InnerTop, stone);
                // 檐口前端原来正好切在立面上（z=0），端面和塔身石墙共面 → 塔身正面一条深色闪烁横带。
                // 往内收 0.1 m，让端面埋进塔身体积里。
                Box(p, "Aisle eave", new Vector3(side * 5.22f, 5.51f, RearZ/2 + .1f), new Vector3(3.55f, .26f, RearZ), roof, false);

                for (int pier = 0; pier <= 4; pier++)
                {
                    float z = 4f + pier * BayStep;
                    MasonryPier(p, aisle, z, stone, trim);
                    Box(p, "Buttress lower", new Vector3(side * 6.54f, 1.92f, z), new Vector3(.92f, 3.84f, .9f), trim);
                    Box(p, "Buttress upper", new Vector3(side * 6.61f, 4.22f, z), new Vector3(.78f, .76f, .68f), trim);
                    Box(p, "Buttress cap", new Vector3(side * 6.6f, 4.68f, z), new Vector3(.8f, .18f, .74f), roof, false);

                    Rib(p, new Vector3(0f, 12f, z), new Vector3(aisle, 7.4f, z), 1.75f, .22f, trim);
                    if (pier < 4)
                    {
                        var next = new Vector3(aisle, 7.4f, z + BayStep);
                        var boss = new Vector3(0f, 12f, z + BayStep * .5f);
                        Rib(p, boss, new Vector3(aisle, 7.4f, z), 1.75f, .22f, trim);
                        Rib(p, boss, next, 1.75f, .22f, trim);
                        Rib(p, new Vector3(aisle, 5.2f, z + BayStep * .5f), new Vector3(aisle, 3.36f, z), .85f, .20f, trim);
                        Rib(p, new Vector3(aisle, 5.2f, z + BayStep * .5f), new Vector3(aisle, 3.36f, z + BayStep), .85f, .20f, trim);
                    }
                }
            }
            Box(p, "Rear stone wall", new Vector3(0f, 2.87f, RearZ-Wall/2), new Vector3(14f, 5.74f, Wall), stone);
            Box(p, "Rear upper wall", new Vector3(0f, 8.12f, RearZ-Wall/2), new Vector3(8.05f, 4.76f, Wall), stone);
            Box(p, "Inner ceiling", new Vector3(0f, InnerTop + .08f, 24.8625f+Extension), new Vector3(6.4f, .16f, 5.175f), trim, false);
            FullScreen(p, "Chancel screen", GateZ, 3.32f, 3.04f, 10.45f, stone, trim);
            FullScreen(p, "Inner front wall", InnerWallZ, 1.9f, 3.09f, 10.45f, stone, trim);
            Box(p, "Inner niche", new Vector3(0f, 2.29f, 27.365f+Extension), new Vector3(2.55f, 4.1f, .12f), stone, false);
            ArchBorder(p, new Vector3(0f, .24f, 27.29f+Extension), Quaternion.identity, 2.55f, 4.1f, .13f, trim);

            for (int side = -1; side <= 1; side += 2)
            {
                var eave = new Vector3(side * 4.13f, 10.32f, RearZ/2);
                var ridge = new Vector3(0f, 12.12f, RearZ/2);
                var plate = Box(p, "Nave slate roof", (eave + ridge) * .5f, new Vector3(Vector3.Distance(eave, ridge), .22f, RearZ), roof, false);
                plate.rotation = Quaternion.Euler(0f, 0f, -side * Mathf.Atan2(1.8f, 4.13f) * Mathf.Rad2Deg);
            }
            Box(p, "Roof lead ridge", new Vector3(0f, 12.19f, RearZ/2), new Vector3(.23f, .18f, RearZ), ChurchMaterial("Roof_LeadFlashing"), false);
        }

        static void Facade(Transform p, Material stone, Material trim, Material roof, Material lead, Material[] panes)
        {
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 4.9f;
                Box(p, "Tower stone base", new Vector3(x, 4.2f, 2.1f), new Vector3(4.2f, 8.4f, 4.2f), stone);
                Box(p, "Tower stone shaft", new Vector3(x, 10.25f, 2.1f), new Vector3(4.2f, 3.7f, 4.2f), stone, false);
                // 线脚/隅石必须比塔身凸出 3–5 cm：原先正面与塔身墙面同在 z=0，深度的 z-fighting 会在
                // 塔身上刷出一片闪烁的浅灰网格。尺寸在这里写死，别再改回 4.2/.23/.30。
                foreach (float y in new[] { .38f, 4.5f, 8.4f, 12.0f, 16.5f, 17.7f })
                    Box(p, "Tower moulded course", new Vector3(x, y, 2.1f), new Vector3(4.3f, .20f, 4.3f), trim, false);
                foreach (float dx in new[] { -1.925f, 1.925f })
                {
                    Box(p, "Tower dressed quoin", new Vector3(x + dx, 8.45f, .20f), new Vector3(.37f, 16.9f, .46f), trim, false);
                    Box(p, "Belfry jamb", new Vector3(x + dx * .75f, 14.2f, .29f), new Vector3(1.3f, 4.4f, .6f), stone, false);
                }
                Box(p, "Belfry back", new Vector3(x, 14.2f, 3.98f), new Vector3(4.2f, 4.4f, .44f), stone, false);
                foreach (float dx in new[] { -1.86f, 1.86f })
                    Box(p, "Belfry return", new Vector3(x + dx, 14.2f, 2.1f), new Vector3(.46f, 4.4f, 4.2f), stone, false);
                ArchBorder(p, new Vector3(x, 12.1f, -.03f), Quaternion.identity, 1.65f, 4.23f, .2f, trim);
                for (int slat = 0; slat < 9; slat++)
                    Box(p, "Belfry louver", new Vector3(x, 12.36f + slat * .29f, .21f), new Vector3(1.58f, .09f, .19f), lead, false);
                Box(p, "Belfry cap", new Vector3(x, 17.14f, 2.1f), new Vector3(4.2f, 1.28f, 4.2f), stone, false);
                Pyramid(p, "Slate spire", new Vector3(x, 17.78f, 2.1f), 2.02f, 7.22f, roof);
            }
            foreach (int side in new[] { -1, 1 })
                Box(p, "Portal side", new Vector3(side * 2f, 2f, .275f), new Vector3(1.6f, 4f, Wall), stone);
            Box(p, "Portal lintel stone", new Vector3(0f, 4.57f, .275f), new Vector3(5.6f, 1.14f, Wall), stone);
            ArchBorder(p, new Vector3(0f, 0f, -.045f), Quaternion.identity, 2.48f, 5.08f, .28f, trim);
            ArchBorder(p, new Vector3(0f, 0f, -.11f), Quaternion.identity, 2.78f, 5.30f, .13f, trim);

            var rose = new Vector3(0f, 6.8f, .275f);
            const float radius = 1.60f;
            for (int slice = 0; slice < 24; slice++)
            {
                float y = -radius + (slice + .5f) * (radius / 12f);
                float edge = Mathf.Sqrt(radius * radius - y * y);
                foreach (int side in new[] { -1, 1 })
                    Box(p, "Rose aperture stone", rose + new Vector3(side * (edge + 2.8f) * .5f, y, 0f),
                        new Vector3(2.8f - edge, radius / 12f, Wall), stone);
            }
            for (int j = 0; j < 48; j++)
            {
                var a = RosePoint(rose, radius, j * 7.5f);
                var b = RosePoint(rose, radius, (j + 1) * 7.5f);
                Bar(p, "Rose dressed ring", a + Vector3.back * .29f, b + Vector3.back * .29f, .105f, trim);
                Bar(p, "Rose inner leading", RosePoint(rose, .44f, j * 7.5f), RosePoint(rose, .44f, (j + 1) * 7.5f), .032f, lead);
                var lobe = RosePoint(rose, (j % 4 == 2) ? 1.42f : .99f, j * 7.5f);
                var next = RosePoint(rose, (j % 4 == 1) ? 1.42f : .99f, (j + 1) * 7.5f);
                Bar(p, "Rose petal leading", lobe, next, .032f, lead);
                Triangle(p, "Rose stained panel", a, b, rose, panes[(j / 4 + j % 2) % panes.Length]);
            }
            Box(p, "Facade rose cap", new Vector3(0f, 9.55f, .275f), new Vector3(5.6f, 2.30f, Wall), stone);
            Box(p, "Facade horizontal moulding", new Vector3(0f, 9.15f, .02f), new Vector3(5.65f, .19f, .58f), trim, false);
            Box(p, "Facade cornice", new Vector3(0f, 10.62f, .11f), new Vector3(5.75f, .24f, .55f), trim, false);
        }

        static Vector3 RosePoint(Vector3 center, float r, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return center + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
        }

        static void Lancet(Transform p, Vector3 origin, Quaternion turn, float width, float height,
            Material trim, Material lead, Material main, Material accent)
        {
            ArchBorder(p, origin, turn, width, height, .095f, trim);
            const int panels = 12;
            for (int i = 0; i < panels; i++)
            {
                float first = width * (i / (float)panels - .5f);
                float second = first + width / panels;
                Vector3 a = origin + turn * new Vector3(first, 0f, 0f);
                Vector3 b = origin + turn * new Vector3(second, 0f, 0f);
                Vector3 c = origin + turn * new Vector3(second, ArchHeight(second, width, height), 0f);
                Vector3 d = origin + turn * new Vector3(first, ArchHeight(first, width, height), 0f);
                Triangle(p, "Lancet blue glass", a, b, d, main);
                Triangle(p, "Lancet amber glass", b, c, d, i % 3 == 0 ? accent : main);
                if (i % 3 == 0) Bar(p, "Lancet leading", a, d, .026f, lead);
            }
            for (int line = 1; line <= 3; line++)
                Bar(p, "Lancet saddle bar", origin + turn * new Vector3(-width * .5f, line * (height - width * .5f) / 4f, 0),
                    origin + turn * new Vector3(width * .5f, line * (height - width * .5f) / 4f, 0), .027f, lead);
            var fill = Box(p, "Lancet sealed opening", origin + turn * Vector3.up * (height * .5f),
                new Vector3(width, height, .04f), trim);
            fill.rotation = turn;
            fill.GetComponent<MeshRenderer>().enabled = false;
        }

        static void ArchBorder(Transform p, Vector3 origin, Quaternion turn, float width, float hgt, float thickness, Material mat)
        {
            float left = -width * .5f;
            var a = origin + turn * new Vector3(left, ArchHeight(left, width, hgt), 0f);
            Bar(p, "Pointed arch jamb", origin + turn * (Vector3.right * left), a, thickness, mat);
            for (int i = 1; i <= 16; i++)
            {
                float x = left + width * (i / 16f);
                var b = origin + turn * new Vector3(x, ArchHeight(x, width, hgt), 0f);
                Bar(p, "Pointed arch voussoir", a, b, thickness, mat);
                a = b;
            }
            Bar(p, "Pointed arch jamb", a, origin + turn * (Vector3.right * -left), thickness, mat);
        }

        static float ArchHeight(float x, float width, float height)
        {
            float t = 2f * Mathf.Abs(x) / width;
            return height - width * .41f * (1f - Mathf.Sqrt(1f - Mathf.Clamp01(t)));
        }

        static void FullScreen(Transform p, string name, float z, float doorWidth, float lintel, float top, Material stone, Material trim)
        {
            float thickness = z == GateZ ? .45f : Wall;
            float halfGap = doorWidth * .5f;
            float sideWidth = 6.45f - halfGap;
            foreach (int side in new[] { -1, 1 })
            {
                Box(p, name + " side", new Vector3(side * (halfGap + sideWidth / 2f), (5.5f + Platform) / 2f, z),
                    new Vector3(sideWidth, 5.5f - Platform, thickness), stone);
                // 内沿比门洞侧边多压进 1 cm：原先两者同在 x=±halfGap 共面，会沿门洞边闪 z-fighting。
                Box(p, name + " dressed jamb", new Vector3(side * (halfGap + .09f), (lintel + Platform) / 2f, z - thickness / 2f),
                    new Vector3(.20f, lintel - Platform, .14f), trim, false);
            }
            Box(p, name + " lintel", new Vector3(0f, (5.5f + lintel) / 2f, z), new Vector3(doorWidth, 5.5f - lintel, thickness), stone);
            Box(p, name + " upper closure", new Vector3(0f, (5.5f + top) / 2f, z), new Vector3(7.5f, top - 5.5f, thickness), stone);
            ArchBorder(p, new Vector3(0f, Platform, z - thickness / 2f - .03f), Quaternion.identity, doorWidth + .22f, 3.5f, .14f, trim);
        }

        static void MasonryPier(Transform p, float x, float z, Material stone, Material trim)
        {
            Box(p, "Pier masonry", new Vector3(x, 3.70f, z), new Vector3(.47f, 7.4f, .47f), stone);
            Box(p, "Pier plinth", new Vector3(x, .15f, z), new Vector3(.60f, .30f, .60f), trim);
            foreach (float y in new[] { .38f, 3.4f, 7.36f })
                Box(p, "Pier carved collar", new Vector3(x, y, z), new Vector3(.60f, .14f, .60f), trim, false);
            foreach (int side in new[] { -1, 1 })
                Box(p, "Pier attached shaft", new Vector3(x + side * .23f, 3.86f, z), new Vector3(.13f, 6.88f, .22f), trim, false);
        }

        static void Rib(Transform p, Vector3 apex, Vector3 spring, float bulge, float width, Material mat)
        {
            Vector3 a = spring;
            for (int i = 1; i <= 10; i++)
            {
                float t = i / 10f;
                Vector3 b = Vector3.Lerp(spring, apex, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * bulge);
                Bar(p, "Vault dressed rib", a, b, width, mat);
                a = b;
            }
        }

        static void Bar(Transform p, string name, Vector3 a, Vector3 b, float width, Material mat)
        {
            var bar = Box(p, name, (a + b) * .5f, new Vector3(width, width, Vector3.Distance(a, b) + .018f), mat, false);
            bar.rotation = Quaternion.LookRotation(b - a, Vector3.right);
        }

        static void Slab(Transform p, string name, float width, float start, float end, float bottom, float top,
            Material mat, bool collision = true) => Box(p, name, new Vector3(0f, (bottom + top) / 2f, (start + end) / 2f),
            new Vector3(width, top - bottom, end - start), mat, collision);

        static void WallRun(Transform p, string name, float x, float start, float end, float bottom, float top, Material mat) =>
            Box(p, name, new Vector3(x, (bottom + top) / 2f, (start + end) / 2f), new Vector3(Wall, top - bottom, end - start), mat);

        static Transform Box(Transform p, string name, Vector3 at, Vector3 size, Material mat, bool collision = true) =>
            BVBuilder.Box(name, size, at, mat, p, 0f, collision).transform;

        static void Triangle(Transform p, string name, Vector3 a, Vector3 b, Vector3 c, Material material) =>
            AttachMesh(p, name, new[] { a, b, c, a, b, c }, new[] { 0, 1, 2, 5, 4, 3 }, material);

        static void Pyramid(Transform p, string name, Vector3 center, float half, float height, Material mat)
        {
            var corners = new[] { new Vector3(-half, 0, -half), new Vector3(-half, 0, half),
                new Vector3(half, 0, half), new Vector3(half, 0, -half) };
            for (int i = 0; i < corners.Length; i++)
                Triangle(p, name, center + corners[i], center + corners[(i + 1) % corners.Length], center + Vector3.up * height, mat);
        }

        // 自定义窗格和塔尖网格存为同一个资源，Prefab 可独立加载。
        static void AttachMesh(Transform p, string name, Vector3[] vertices, int[] indices, Material mat)
        {
            var mesh = new Mesh { name = name, vertices = vertices, triangles = indices };
            mesh.uv = Array.ConvertAll(vertices, vertex => new Vector2(vertex.x + vertex.z, vertex.y));
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            MeshParts.Add((mesh, mat));
        }

        static Material Glass(string name, string hex)
        {
            string path = "Assets/MVD/Prefabs/AlphaChurch/Church Glass " + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var color = BVUi.Hex(hex);
            material.SetColor("_BaseColor", color);
            material.SetColor("_EmissionColor", color * .30f);
            material.SetFloat("_Smoothness", .44f);
            material.EnableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
