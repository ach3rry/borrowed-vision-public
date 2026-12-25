using UnityEngine;

namespace Group9.MVD
{
    [CreateAssetMenu(menuName="Borrowed Vision/Vision Profile")]
    public sealed class VisionProfile : ScriptableObject
    {
        public PerspectiveId Id;
        public string Person,Description;
        public float FogDensity;
        public Color FogColor,SunColor;
    }
    [System.Serializable]public sealed class VisionBinding
    {
        public GameObject Target;
        public PerspectiveId VisibleIn;
    }
}
