using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD.Guidance
{
    /// <summary>
    /// 光尘对象池与路径采样（TownCompact 4.5）：低亮度暖白 billboard，沿可行走折线等距漂浮。
    /// 世界深度遮挡（ZTest LEqual、ZWrite Off、Alpha Blend），贴脸淡出，无碰撞体、不参与射线。
    /// </summary>
    public sealed class TownGuidanceVisual
    {
        sealed class Mote
        {
            public Transform Transform;
            public Renderer Renderer;
            public float Alpha;      // 当前透明度（含全局淡入淡出与相机距离淡出）
            public bool On;
        }

        readonly List<Mote> pool = new();
        Material material;
        Mesh quad;
        MaterialPropertyBlock properties;

        Vector3[] route = System.Array.Empty<Vector3>();
        float progress;
        float shownAt = -99f;
        float hideAt = -99f;

        public bool Visible => Time.unscaledTime < hideAt;

        /// <summary>
        /// 展示一条已验证的可行走折线。newRequest=false（同一次请求内的重规划）不重置期限与淡入，
        /// 请求期限由 Controller 控制。
        /// </summary>
        public void Show(List<Vector3> corners, GuidanceVisualProfile profile, bool newRequest = true)
        {
            route = corners.ToArray();
            progress = 0f;
            float now = Time.unscaledTime;
            if (newRequest)
            {
                shownAt = now;
                hideAt = now + profile.RequestSeconds;
            }
            EnsurePool(profile);
        }

        public void Hide() => hideAt = Time.unscaledTime - 1f;

        public float TrackPlayer(Vector3 feet)
        {
            float length = 0f, nearest = float.PositiveInfinity;
            for (int i = 1; i < route.Length; i++)
            {
                var edge = route[i] - route[i - 1];
                float distance = edge.magnitude;
                if (distance < .01f) continue;
                var offset = feet - route[i - 1];
                float t = Mathf.Clamp01(Vector3.Dot(offset, edge) / edge.sqrMagnitude);
                float gap = (offset - edge * t).sqrMagnitude;
                if (gap < nearest)
                {
                    nearest = gap;
                    progress = length + t * distance;
                }
                length += distance;
            }
            return Mathf.Sqrt(nearest);
        }

        /// <summary>每帧推进：对象池复用、弧长采样、贴脸/时间淡出。无每帧分配。</summary>
        public void Update(Camera view, Vector3 playerFeet, GuidanceVisualProfile p)
        {
            if (pool.Count == 0 || view == null) return;
            float now = Time.unscaledTime;
            bool alive = now < hideAt && route.Length >= 2;
            float globalFade = alive
                ? Mathf.Clamp01((now - shownAt) / Mathf.Max(.05f, p.FadeInSeconds)) *
                  Mathf.Clamp01((hideAt - now) / Mathf.Max(.05f, p.FadeOutSeconds))
                : 0f;
            if (alive && !p.ReducedMotion)
                globalFade *= .84f + .16f * Mathf.Cos((now - shownAt) * 2f * Mathf.PI / Mathf.Max(1f, p.BreathSeconds));

            int used = 0;
            if (alive && globalFade > .01f)
            {
                // 固定在整条路径的间距倍数上，走过后只移除身后的点。
                float traveled = 0f;
                float spacing = Mathf.Max(.2f, p.Spacing);
                float d = Mathf.Ceil(progress / spacing) * spacing;
                for (int i = 1; i < route.Length && used < p.MaxMotes; i++)
                {
                    Vector3 from = route[i - 1], to = route[i];
                    float seg = Vector3.Distance(from, to);
                    if (seg < .01f) continue;
                    while (d <= traveled + seg && used < p.MaxMotes)
                    {
                        if (d >= traveled)
                        {
                            Vector3 pos = Vector3.Lerp(from, to, (d - traveled) / seg);
                            float feetAhead = Vector3.Distance(
                                new Vector3(pos.x, 0f, pos.z), new Vector3(playerFeet.x, 0f, playerFeet.z));
                            if (feetAhead > p.VisibleAhead) { d = float.MaxValue; break; }
                            float tail = Mathf.Clamp01((p.VisibleAhead - (d - progress)) / 1.6f);
                            PlaceMote(pool[used], pos, globalFade * tail, p, view);
                            used++;
                        }
                        d += spacing;
                    }
                    traveled += seg;
                }
            }
            for (int i = used; i < pool.Count; i++) SetOn(pool[i], false);
        }

        void PlaceMote(Mote m, Vector3 pos, float globalFade,
            GuidanceVisualProfile p, Camera view)
        {
            float camDist = Vector3.Distance(view.transform.position, pos);
            float nearFade = Mathf.Clamp01((camDist - p.CameraFadeNear) / Mathf.Max(.05f, p.CameraFadeFull - p.CameraFadeNear));
            float alpha = globalFade * nearFade;
            var t = m.Transform;
            t.position = pos + Vector3.up * p.GroundOffset;
            if (alpha <= .01f) { SetOn(m, false); return; }
            t.forward = view.transform.forward;   // billboard
            var color = p.MoteColor;
            color.a = alpha * p.CoreAlpha;
            properties.SetColor("_Tint",color);
            properties.SetFloat("_Core",Mathf.Clamp(p.CoreDiameter / Mathf.Max(.01f,p.SoftDiameter),.05f,.8f));
            properties.SetFloat("_Edge",p.EdgeAlpha);
            m.Renderer.SetPropertyBlock(properties);
            SetOn(m, true);
        }

        static void SetOn(Mote m, bool on)
        {
            if (m.On == on) return;
            m.On = on;
            m.Renderer.enabled = on;
        }

        void EnsurePool(GuidanceVisualProfile p)
        {
            if (quad == null)
            {
                quad = new Mesh { name = "GuidanceMoteQuad" };
                quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
                quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            }
            if (material == null)
            {
                var shader = Resources.Load<Shader>("GuidanceMote");
                if (!shader) throw new System.InvalidOperationException("缺少光尘着色器 GuidanceMote。");
                material = new Material(shader) { name = "M_GuidanceMote" };
                properties = new MaterialPropertyBlock();
            }

            while (pool.Count < p.MaxMotes)
            {
                var go = new GameObject("GuidanceMote");
                go.layer = 0;
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = quad;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                renderer.enabled = false;
                pool.Add(new Mote { Transform = go.transform, Renderer = renderer });
                SetScale(pool[^1], p);
            }
            foreach (var m in pool) SetScale(m, p);
        }

        void SetScale(Mote m, GuidanceVisualProfile p) => m.Transform.localScale = Vector3.one * p.SoftDiameter;

        public void Teardown()
        {
            foreach (var m in pool)
                if (m.Transform != null)
                    Object.Destroy(m.Transform.gameObject);
            pool.Clear();
            if (material) Object.Destroy(material);
            if (quad) Object.Destroy(quad);
            material = null;
            quad = null;
            hideAt = -99f;
        }
    }
}
