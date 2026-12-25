using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Group9.MVD
{
    [System.Serializable]
    public sealed class EndingShot : PlayableAsset, ITimelineClipAsset
    {
        public enum View { Town, Factory, Clock }
        public View Scene;
        public Texture2D[] Plates = new Texture2D[3];
        [Tooltip("按远、中、近排列，每层依次为起、中、末帧。单位为画板像素，左上角为原点。")]
        public Rect[] Frames = new Rect[9];
        public Vector2 Window;
        public ClipCaps clipCaps => ClipCaps.None;
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);

        public Rect At(int layer, float t)
        {
            int i = layer * 3;
            Vector4 V(int k)
            {
                var r = Frames[i + k];
                return new Vector4(r.x, r.y, r.width, r.height);
            }
            // 穿过三帧的二次曲线，镜头中点保持连续速度。
            Vector4 a = V(0), b = V(1), c = V(2);
            var p = Vector4.Lerp(a, c, t) + (b - (a + c) * .5f) * (4f * t * (1f - t));
            return new Rect(p.x, p.y, p.z, p.w);
        }
    }
}
