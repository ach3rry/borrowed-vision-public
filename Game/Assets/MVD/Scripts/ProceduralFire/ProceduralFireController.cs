using UnityEngine;
namespace Group9.MVD.ProceduralFire
{
    public enum FireQuality { High, Balanced }
    [DisallowMultipleComponent]
    public sealed class ProceduralFireController : MonoBehaviour
    {
        public ProceduralFireProfile Profile;
        public Renderer Volume, SmokeVolume;
        public Renderer[] Fuel = new Renderer[0];
        // Optional A/B/C positions at actual wood/coal/wick roots; radius/height remain in Profile.
        public Transform[] FuelAnchors = new Transform[0];
        public Light Glow;
        public Light[] FillLights = new Light[0];
        public ParticleSystem Sparks;
        public ParticleSystem[] FuelParticles = new ParticleSystem[0];
        public AudioSource Crackle;
        public bool StartLit;
        public int Seed=1;
        public bool Burning {get; private set;}
        public float FlameHeat {get; private set;}
        public float FuelHeat {get; private set;}
        // Integrate with existing graphics settings if needed. No independent adaptive manager.
        public static FireQuality Quality {get; set;} = FireQuality.High;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetQuality() { Quality=FireQuality.High; }
        static readonly int HeatId=Shader.PropertyToID("_Heat"), SeedId=Shader.PropertyToID("_Seed"), StepsId=Shader.PropertyToID("_Steps"), DraftId=Shader.PropertyToID("_Draft");
        MaterialPropertyBlock block;
        readonly Vector4[] emitters = new Vector4[8];
        readonly Vector4[] emitterParams = new Vector4[8];
        float[] fuelWeight = new float[0];
        Camera view;
        bool initialized, far, dirty=true;
        float[] fillBase;
        float[] emissionBase;
        ProceduralFireProfile appliedProfile;
        Renderer appliedVolume, appliedSmoke;
        Vector2 runtimeDraft;
        float output=1f;
        void Awake() { Ensure(); }
        void Ensure()
        {
            if(initialized)return;
            block = new MaterialPropertyBlock();
            initialized=true;
            fillBase=new float[FillLights?.Length??0];
            for(int i=0;i<fillBase.Length;i++) if(FillLights[i]) fillBase[i]=FillLights[i].intensity;
            emissionBase = new float[FuelParticles.Length];
            for (int i = 0; i < emissionBase.Length; i++)
                if (FuelParticles[i]) emissionBase[i] = FuelParticles[i].emission.rateOverTimeMultiplier;
            Burning=StartLit;
            FlameHeat=StartLit&&Profile?Profile.FlameHeat:0;
            FuelHeat=Profile?FlameHeat*Profile.FuelHeatScale:0;
        }
        void OnEnable() { Ensure(); RefreshProfile(); }
        // Gameplay owns puzzle state. Never fire a completion event from a visual transition.
        public void SetBurning(bool value,bool animate=true)
        {
            Ensure(); Burning=value; dirty=true;
            if(!animate)
            {
                FlameHeat=value&&Profile?Profile.FlameHeat*output:0;
                FuelHeat=Profile?FlameHeat*Profile.FuelHeatScale:0;
                if(Sparks) Sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                ClearFuelParticles();
            }
            if(isActiveAndEnabled)Apply();
        }
        // Local normalized XZ bend, not a physical wind velocity. Existing scenes can leave this at zero.
        public void SetAirflow(Vector2 localDraft) { runtimeDraft=Vector2.ClampMagnitude(localDraft,.35f); dirty=true; }
        // Optional stove/door intensity input; no oxygen or fuel-consumption simulation.
        public void SetOutput(float fraction) { output=Mathf.Clamp01(fraction); dirty=true; }
        [ContextMenu("Refresh fire profile and anchors (Play Mode)")]
        public void RefreshProfile()
        {
            if(!Application.isPlaying)return;
            Ensure();
            if(!Profile){HideAndClear();appliedProfile=null;return;}
            ApplyStatic(); dirty=true;
            if(isActiveAndEnabled) Apply();
        }
        void Update()
        {
            if(!Profile){if(appliedProfile)HideAndClear();appliedProfile=null;return;}
            if(appliedProfile!=Profile||appliedVolume!=Volume||appliedSmoke!=SmokeVolume){ApplyStatic();dirty=true;}
            float target=Burning?Profile.FlameHeat*output:0f;
            float fuelTarget=target*Profile.FuelHeatScale;
            if(!dirty&&target<=0&&FlameHeat<=0&&FuelHeat<=0)return;
            FlameHeat=Mathf.MoveTowards(FlameHeat,target,Time.deltaTime*Mathf.Max(.001f,Profile.FlameHeat)/Mathf.Max(.01f,target>FlameHeat?Profile.IgnitionSeconds:Profile.FlameFadeSeconds));
            FuelHeat=Mathf.MoveTowards(FuelHeat,fuelTarget,Time.deltaTime*Mathf.Max(.001f,Profile.FlameHeat*Profile.FuelHeatScale)/Mathf.Max(.01f,fuelTarget>FuelHeat?Profile.IgnitionSeconds:Profile.CoolingSeconds));
            Apply();
        }
        void ResolveAnchor(int i,ref Vector4 fuel,ref Vector4 bases)
        {
            if(!Volume||FuelAnchors==null||i>=FuelAnchors.Length||!FuelAnchors[i])return;
            Vector3 p=Volume.transform.InverseTransformPoint(FuelAnchors[i].position);
            if(Mathf.Abs(p.x)>.5f||Mathf.Abs(p.z)>.5f||p.y<-.5f||p.y>.49f){Debug.LogWarning("Fire anchor outside unit volume: adjust proxy/anchor",this);return;}
            fuel.x=p.x; fuel.y=p.z; bases[i]=p.y+.5f;
        }
        /// <summary>
        /// v1.4：把实际燃料挂点换算成体积代理内的米制发射源；没有挂点时退回旧 FuelA/B/C。
        /// 只在 Profile / 挂点变化时调用，不在每帧分配数组。
        /// </summary>
        void BuildEmitters()
        {
            Vector3 scale = Volume ? Volume.transform.lossyScale : Vector3.one;
            int count = 0;
            if (FuelAnchors != null)
                foreach (var anchor in FuelAnchors)
                {
                    if (count >= 8 || !anchor) continue;
                    Vector3 local = Volume.transform.InverseTransformPoint(anchor.position);
                    if (Mathf.Abs(local.x) > .5f || Mathf.Abs(local.z) > .5f || local.y < -.5f || local.y > .5f)
                        continue;
                    Vector3 dir = Volume.transform.InverseTransformDirection(anchor.forward);
                    float angle = Mathf.Atan2(dir.x, dir.z);
                    Vector4 config = count < Profile.Emitters.Length ? Profile.Emitters[count] : Vector4.zero;
                    Vector4 tuning = count < Profile.EmitterParams.Length ? Profile.EmitterParams[count] : Vector4.zero;
                    float width = config.z > .001f ? config.z : .05f;
                    float thickness = config.w > .001f ? config.w : width * .4f;
                    float height = tuning.y > .001f ? tuning.y : .22f;
                    float weight = tuning.z > .001f ? tuning.z : 1f;
                    emitters[count] = new Vector4(local.x * scale.x, local.z * scale.z, width, thickness);
                    emitterParams[count] = new Vector4((local.y + .5f) * scale.y, height, weight, angle);
                    count++;
                }
            if (count == 0)
            {
                int legacy = Mathf.Clamp(Profile.FuelCount, 1, 3);
                Vector4[] fuels = { Profile.FuelA, Profile.FuelB, Profile.FuelC };
                for (int i = 0; i < legacy; i++)
                {
                    Vector4 fuel = fuels[i];
                    float width = fuel.z * scale.x;
                    emitters[i] = new Vector4(fuel.x * scale.x, fuel.y * scale.z, width, width * .42f);
                    emitterParams[i] = new Vector4(0f, fuels[i].w * scale.y, 1f, 0f);
                    count++;
                }
            }
            for (int i = count; i < 8; i++)
            {
                emitters[i] = Vector4.zero;
                emitterParams[i] = Vector4.zero;
            }
            if (Volume)
            {
                Volume.GetPropertyBlock(block);
                block.SetVectorArray("_Emitters", emitters);
                block.SetVectorArray("_EmitterParams", emitterParams);
                block.SetFloat("_EmitterCount", count);
                block.SetVector("_ProxyScale", new Vector4(scale.x, scale.y, scale.z, 0f));
                block.SetFloat("_Shape", (float)Profile.Shape);
                block.SetFloat("_TargetStep", Mathf.Max(.001f, Profile.TargetStepMetres));
                block.SetFloat("_TongueSigma", Mathf.Max(0f, Profile.TongueSigma));
                block.SetFloat("_TongueBreakup", Mathf.Clamp01(Profile.TongueBreakup));
                Volume.SetPropertyBlock(block);
            }
            // 每个燃料渲染器按到最近火源的距离分配热量，远离燃烧处的木柴不会被整片照白。
            if (Fuel != null)
            {
                if (fuelWeight.Length != Fuel.Length) fuelWeight = new float[Fuel.Length];
                for (int f = 0; f < Fuel.Length; f++)
                {
                    var renderer = Fuel[f];
                    if (!renderer) { fuelWeight[f] = 0f; continue; }
                    float nearest = 10f;
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 anchor = Volume.transform.TransformPoint(new Vector3(
                            emitters[i].x / Mathf.Max(.001f, scale.x), 0f, emitters[i].y / Mathf.Max(.001f, scale.z)));
                        Vector3 point = renderer.bounds.ClosestPoint(anchor);
                        nearest = Mathf.Min(nearest, Vector3.Distance(point, anchor));
                    }
                    fuelWeight[f] = count == 0 ? 1f : Mathf.Clamp(1f - nearest / .35f, .12f, 1f);
                }
            }
        }

        void ApplyStatic()
        {
            if(!Profile)return;
            if(appliedVolume&&appliedVolume!=Volume)appliedVolume.enabled=false;
            if(appliedSmoke&&appliedSmoke!=SmokeVolume)appliedSmoke.enabled=false;
            appliedProfile=Profile;appliedVolume=Volume;appliedSmoke=SmokeVolume;
            if(Volume){
                Vector4 a=Profile.FuelA,b=Profile.FuelB,c=Profile.FuelC,bases=Vector4.zero;
                ResolveAnchor(0,ref a,ref bases);ResolveAnchor(1,ref b,ref bases);ResolveAnchor(2,ref c,ref bases);
                Volume.GetPropertyBlock(block);block.SetFloat("_Smoke",0);block.SetFloat("_Turbulence",Profile.Turbulence);
                block.SetFloat("_Flow",Profile.Flow);block.SetFloat("_Density",Profile.Density);block.SetFloat("_Radiance",Profile.Radiance);
                block.SetFloat("_FuelCount",Mathf.Clamp(Profile.FuelCount,1,3));block.SetVector("_FuelA",a);block.SetVector("_FuelB",b);block.SetVector("_FuelC",c);block.SetVector("_FuelBaseY",bases);
                block.SetFloat("_Field",(float)Profile.Field);block.SetFloat("_Taper",Profile.Taper);block.SetFloat("_Fragmentation",Profile.Fragmentation);block.SetFloat("_NoiseScale",Profile.NoiseScale);block.SetFloat("_BlueBase",Profile.BlueBase);
                block.SetVector("_WickAspect",new Vector4(Profile.WickAspect.x,Profile.WickAspect.y,0,0));block.SetFloat("_FlameOpacity",Profile.FlameOpacity);block.SetFloat("_DepthFade",Profile.DepthFadeMetres);
                block.SetColor("_LowColor",Profile.LowColor);block.SetColor("_MidColor",Profile.MidColor);block.SetColor("_HighColor",Profile.HighColor);block.SetColor("_CoreColor",Profile.CoreColor);Volume.SetPropertyBlock(block);
                BuildEmitters();
            }
            if(SmokeVolume){
                SmokeVolume.GetPropertyBlock(block);block.SetFloat("_Smoke",1);block.SetFloat("_Density",Profile.SmokeDensity);block.SetFloat("_Flow",Profile.SmokeFlow);block.SetFloat("_SmokeSpread",Profile.SmokeSpread);block.SetColor("_SmokeColor",Profile.SmokeColor);block.SetFloat("_DepthFade",Profile.DepthFadeMetres);SmokeVolume.SetPropertyBlock(block);
            }
            if(Glow){Glow.color=Profile.LightColor;Glow.range=Profile.LightRange;Glow.shadows=Profile.CastLightShadows?LightShadows.Soft:LightShadows.None;}
        }
        int Steps()
        {
            if(!view||!view.isActiveAndEnabled)view=Camera.main;
            if(view&&Volume){
                Bounds b=Volume.bounds;
                float distance=Vector3.Distance(view.transform.position,b.center);
                float radius=b.extents.magnitude;
                // Conservative angular size estimate; use both distance and size with hysteresis.
                float height=view.orthographic?radius/Mathf.Max(.01f,view.orthographicSize):radius/(Mathf.Max(.01f,distance-radius)*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad));
                float threshold=far?.10f:.075f;
                far=distance>Profile.LodDistance*(far?.85f:1.15f)&&height<threshold;
            }else far=false;
            int near=Mathf.Max(Profile.NearSteps,48), distant=Mathf.Max(Profile.FarSteps,20);
            if(Quality==FireQuality.Balanced){near=Mathf.Min(near,32);distant=Mathf.Min(distant,16);}
            return Mathf.Clamp(far?distant:near,12,96);
        }
        void Apply()
        {
            if(!Profile){HideAndClear();return;}
            if(appliedProfile!=Profile||appliedVolume!=Volume||appliedSmoke!=SmokeVolume)ApplyStatic();
            float time=Time.time;
            float flicker=1f-Profile.FlickerAmount*(1f-Mathf.PerlinNoise(time*Profile.FlickerSpeed,Seed*.173f));
            Vector2 draft=Vector2.ClampMagnitude(Profile.Draft+runtimeDraft,.45f);
            Vector4 draft4=new Vector4(draft.x,draft.y,0,0);
            if(Volume){Volume.GetPropertyBlock(block);block.SetFloat(HeatId,FlameHeat);block.SetFloat(SeedId,Seed);block.SetFloat(StepsId,Steps());block.SetVector(DraftId,draft4);Volume.SetPropertyBlock(block);Volume.enabled=FlameHeat>.0001f;}
            if(SmokeVolume){float h=Mathf.Max(FlameHeat*Profile.SmokeStrength,FuelHeat*Profile.CoolingSmoke);SmokeVolume.GetPropertyBlock(block);block.SetFloat(HeatId,h);block.SetFloat(SeedId,Seed+53);block.SetFloat(StepsId,Quality==FireQuality.Balanced?Mathf.Min(Profile.SmokeSteps,12):Profile.SmokeSteps);block.SetVector(DraftId,draft4);SmokeVolume.SetPropertyBlock(block);SmokeVolume.enabled=h>.001f;}
            WriteFuel(FuelHeat*flicker);
            if(Glow){Glow.intensity=Profile.LightIntensity*Mathf.Max(FlameHeat*flicker,FuelHeat*Profile.ResidualLight);Glow.enabled=Glow.intensity>.001f;}
            for(int i=0;i<Mathf.Min(fillBase.Length,FillLights?.Length??0);i++)if(FillLights[i]){FillLights[i].intensity=fillBase[i]*FlameHeat;FillLights[i].enabled=FlameHeat>.001f;}
            if(Sparks){var e=Sparks.emission; e.rateOverTime=Profile.SparksPerSecond*FlameHeat;bool emit=Burning&&FlameHeat>.001f&&Profile.SparksPerSecond>0;if(emit&&!Sparks.isEmitting)Sparks.Play();else if(!emit&&Sparks.isEmitting)Sparks.Stop(true,ParticleSystemStopBehavior.StopEmitting);}
            for (int i = 0; i < emissionBase.Length; i++)
            {
                var particles = FuelParticles[i];
                if (!particles) continue;
                var emission = particles.emission;
                emission.rateOverTimeMultiplier = emissionBase[i] * FuelHeat;
                if (FuelHeat > .01f && !particles.isEmitting) particles.Play(false);
                else if (FuelHeat <= .01f && particles.isEmitting)
                    particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            if(Crackle){Crackle.volume=Profile.AudioVolume*FlameHeat;if(Crackle.volume>.001f&&!Crackle.isPlaying&&Crackle.clip)Crackle.Play();if(Crackle.volume<=.001f&&Crackle.isPlaying)Crackle.Stop();}
            dirty=false;
        }
        void WriteFuel(float heat)
        {
            if(Fuel==null)return;
            for(int i=0;i<Fuel.Length;i++)if(Fuel[i]){
                float weight = fuelWeight.Length == Fuel.Length ? fuelWeight[i] : 1f;
                Fuel[i].GetPropertyBlock(block);
                block.SetFloat(HeatId,heat*weight);
                block.SetFloat(SeedId,Seed+i*1.79f);
                Fuel[i].SetPropertyBlock(block);
            }
        }
        void HideAndClear()
        {
            if (!initialized) return;
            if(Volume)Volume.enabled=false;if(SmokeVolume)SmokeVolume.enabled=false;if(appliedVolume)appliedVolume.enabled=false;if(appliedSmoke)appliedSmoke.enabled=false;
            WriteFuel(0);if(Glow){Glow.intensity=0;Glow.enabled=false;}
            if(FillLights!=null)foreach(var l in FillLights)if(l)l.enabled=false;
            if(Sparks)Sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);if(Crackle)Crackle.Stop();
            ClearFuelParticles();
        }
        void ClearFuelParticles()
        {
            foreach (var particles in FuelParticles)
                if (particles) particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        // Disable freezes stored heat/logic; visible outputs are explicitly cleared. OnEnable reapplies.
        void OnDisable(){HideAndClear();dirty=true;}
    }
}
