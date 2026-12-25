using UnityEngine;
namespace Group9.MVD.ProceduralFire
{
    public enum FireField { FuelBed = 0, Wick = 1, DraftFlame = 2 }
    /// <summary>体积场形态：旧燃料床（兼容）与 v1.4 的定向薄火舌。</summary>
    public enum FireShape { LegacyFuelBed = 0, LuminousTongues = 1 }
    [CreateAssetMenu(menuName="MVD/Fire/Profile")]
    public sealed class ProceduralFireProfile : ScriptableObject
    {
        public FireField Field = FireField.FuelBed;
        [Tooltip("LuminousTongues 使用下方 8 个发射源；旧资产保持 LegacyFuelBed。")]
        public FireShape Shape = FireShape.LegacyFuelBed;
        [Header("Shape in normalized proxy coordinates")]
        [Range(.2f,3f)] public float Taper=1f;
        [Range(0,1)] public float Fragmentation=.65f;
        [Range(.1f,3f)] public float NoiseScale=1f;
        [Range(0,1)] public float BlueBase=0f;
        public Vector2 Draft=Vector2.zero;
        [Header("Optical response and wick section")]
        public Vector2 WickAspect=Vector2.one;
        [Range(0,1)] public float FlameOpacity=.08f;
        [Min(0)] public float DepthFadeMetres=.012f;
        [ColorUsage(false,true)] public Color LowColor=new Color(.42f,.012f,.001f);
        [ColorUsage(false,true)] public Color MidColor=new Color(1f,.16f,.008f);
        [ColorUsage(false,true)] public Color HighColor=new Color(1.5f,.66f,.08f);
        [ColorUsage(false,true)] public Color CoreColor=new Color(2f,1.55f,.75f);
        [Header("Independent secondary effects")]
        [Range(0,1)] public float FuelHeatScale=1f, SmokeStrength=.45f, CoolingSmoke=.12f;
        [Min(.01f)] public float SmokeDensity=2f, SmokeFlow=.75f;
        [Range(0,1)] public float SmokeSpread=.40f, FlickerAmount=.15f, ResidualLight=.08f;
        [Min(0)] public float FlickerSpeed=3.7f;
        public Color SmokeColor=new Color(.12f,.105f,.09f), LightColor=new Color(1f,.48f,.19f);
        [Min(.01f)] public float LightRange=2.5f;
        [Range(12,64)] public int SmokeSteps=16;
        public bool CastLightShadows=false;
        [Min(.01f)] public float IgnitionSeconds=.65f, FlameFadeSeconds=.7f, CoolingSeconds=4f;
        [Range(0,1)] public float FlameHeat=.85f;
        [Range(0,1)] public float Turbulence=.65f;
        [Range(.1f,4)] public float Flow=1.1f;
        [Range(.1f,64)] public float Density=7f;
        [Range(.1f,8)] public float Radiance=2.5f;
        [Range(1,3)] public int FuelCount=3;
        public Vector4 FuelA=new Vector4(-.19f,0,.23f,.8f), FuelB=new Vector4(.16f,.1f,.20f,.95f), FuelC=new Vector4(.01f,-.19f,.16f,.65f);
        [Range(12,64)] public int NearSteps=40, FarSteps=20;
        [Header("Directional tongues (v1.4, metres)")]
        [Range(0,8)] public int EmitterCount;
        public Vector4[] Emitters = new Vector4[8];      // x,z anchor offset (m), width, thickness (m)
        public Vector4[] EmitterParams = new Vector4[8]; // base Y (m), height (m), weight, orientation (rad)
        [Min(.001f)] public float TargetStepMetres=.006f;
        [Min(0)] public float TongueSigma=3.2f;
        [Range(0,1)] public float TongueBreakup=.55f;
        [Min(.1f)] public float LodDistance=5f;
        [Min(0)] public float LightIntensity=1f, SparksPerSecond=2f;
        [Range(0,1)] public float AudioVolume=.35f;
    }
}
