using UnityEngine;
namespace Group9.MVD.ProceduralFire
{
    public enum FireUse { Brazier, Hearth, Candle, OilLamp, Torch, Furnace }
    public static class FirePresetDefaults
    {
        // Only for newly created profiles. Never reset an existing tuned asset on rebuild.
        public static Vector3 Size(FireUse use)
        {
            switch(use){case FireUse.Hearth:return new Vector3(.58f,.46f,.32f);case FireUse.Candle:return new Vector3(.026f,.045f,.026f);case FireUse.OilLamp:return new Vector3(.043f,.065f,.035f);case FireUse.Torch:return new Vector3(.19f,.42f,.19f);case FireUse.Furnace:return new Vector3(.85f,.65f,.55f);default:return new Vector3(.34f,.32f,.34f);}
        }
        public static void ConfigureNew(ProceduralFireProfile p,FireUse use)
        {
            switch(use)
            {
                case FireUse.Brazier:
                    p.FuelA=new Vector4(-.18f,0,.23f,.70f);p.FuelB=new Vector4(.17f,.09f,.19f,.92f);p.FuelC=new Vector4(0,-.19f,.16f,.54f);
                    p.Shape=FireShape.LuminousTongues;p.TargetStepMetres=.006f;p.TongueSigma=3.0f;p.TongueBreakup=.55f;
                    p.Turbulence=.65f;p.Fragmentation=.8f;p.Density=9;p.CoolingSeconds=5;p.SmokeStrength=.14f;p.CoolingSmoke=.04f;p.LightRange=2.2f;p.SparksPerSecond=1.2f;break;
                case FireUse.Hearth:
                    p.FuelA=new Vector4(-.24f,.02f,.18f,.75f);p.FuelB=new Vector4(.16f,.1f,.25f,.98f);p.FuelC=new Vector4(.02f,-.17f,.2f,.55f);
                    p.Shape=FireShape.LuminousTongues;p.TargetStepMetres=.006f;p.TongueSigma=3.2f;p.TongueBreakup=.55f;
                    p.Taper=.8f;p.Fragmentation=.95f;p.NoiseScale=1.3f;p.Turbulence=.78f;p.Flow=1.25f;p.Density=7;p.CoolingSeconds=12;p.SmokeStrength=.09f;p.CoolingSmoke=.06f;p.LightIntensity=1.2f;p.LightRange=3.2f;p.SparksPerSecond=2.6f;p.AudioVolume=.45f;break;
                case FireUse.Candle:
                case FireUse.OilLamp:
                    bool oil=use==FireUse.OilLamp;
                    p.WickAspect=oil?new Vector2(1.1f,.65f):Vector2.one;p.DepthFadeMetres=.002f;p.FlameOpacity=.03f;
                    p.Field=FireField.Wick;p.FuelCount=1;p.FuelA=new Vector4(0,0,.30f,.94f);p.Taper=oil?.56f:.74f;p.Turbulence=oil?.16f:.23f;p.Flow=.55f;p.Fragmentation=0;p.Density=64;p.Radiance=oil?3.1f:3.6f;p.BlueBase=oil?.35f:.55f;
                    p.FuelHeatScale=.12f;p.SmokeStrength=0;p.CoolingSmoke=0;p.ResidualLight=0;p.CoolingSeconds=.7f;p.FlameFadeSeconds=.18f;p.IgnitionSeconds=.18f;p.NearSteps=24;p.FarSteps=12;p.SparksPerSecond=0;p.AudioVolume=0;p.LightIntensity=oil?.15f:.07f;p.LightRange=oil?1.25f:.8f;p.FlickerAmount=.07f;break;
                case FireUse.Torch:
                    p.Field=FireField.DraftFlame;p.FuelCount=2;p.FuelA=new Vector4(-.08f,0,.25f,.94f);p.FuelB=new Vector4(.08f,0,.16f,.68f);p.Draft=new Vector2(.13f,.025f);p.Turbulence=.8f;p.Fragmentation=.85f;p.Flow=1.6f;p.Density=12;p.SmokeStrength=.32f;p.SmokeFlow=1.4f;p.SmokeSpread=.38f;p.SparksPerSecond=2;p.LightRange=2.8f;break;
                case FireUse.Furnace:
                    p.Field=FireField.DraftFlame;p.FuelA=new Vector4(-.24f,.04f,.25f,.8f);p.FuelB=new Vector4(.22f,.04f,.24f,.85f);p.FuelC=new Vector4(0,-.18f,.23f,.68f);p.Draft=new Vector2(.02f,.10f);p.Taper=1.6f;p.Turbulence=.85f;p.Fragmentation=.9f;p.Flow=2.2f;p.Density=13;p.Radiance=3.1f;p.CoolingSeconds=25;p.SmokeStrength=.05f;p.CoolingSmoke=.12f;p.SparksPerSecond=3.4f;p.LightIntensity=1.5f;p.LightRange=3;break;
            }
        }
    }
}
