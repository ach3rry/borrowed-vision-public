Shader "MVD/Procedural Fire/Volume"
{
 Properties
 {
  _Heat("Flame heat", Range(0,1))=1
  _Smoke("Smoke mode", Range(0,1))=0
  _Seed("Instance seed", Float)=0
  _Steps("Ray samples", Range(12,96))=32
  _Turbulence("Turbulence", Range(0,1))=.65
  _Flow("Upward flow", Range(.1,4))=1.1
  _Density("Optical density", Range(.1,64))=7
  _Radiance("HDR radiance", Range(.1,8))=2.5
  _Field("0 fuel bed, 1 wick, 2 draft", Float)=0
  _Taper("Taper", Float)=1
  _Fragmentation("Fragmentation", Float)=.65
  _NoiseScale("Noise scale", Float)=1
  _BlueBase("Blue base", Float)=0
  _Draft("Local XZ draft", Vector)=(0,0,0,0)
  [HDR] _LowColor("Low temperature", Color)=(.42,.012,.001,1)
  [HDR] _MidColor("Mid temperature", Color)=(1,.16,.008,1)
  [HDR] _HighColor("High temperature", Color)=(1.5,.66,.08,1)
  [HDR] _CoreColor("Core temperature", Color)=(2,1.55,.75,1)
  _SmokeSpread("Smoke spread", Float)=.4
  _SmokeColor("Smoke color", Color)=(.12,.105,.09,1)
  _FuelBaseY("Fuel base heights in unit proxy [0,1]", Vector)=(0,0,0,0)
  _WickAspect("Wick XZ section", Vector)=(1,1,0,0)
  _FlameOpacity("Flame background attenuation", Range(0,1))=.08
  _DepthFade("Surface fade in metres", Float)=.012
  _FuelCount("Fuel sources", Range(1,3))=3
  _FuelA("Fuel A x,z,radius,height", Vector)=(-.19,0,.23,.8)
  _FuelB("Fuel B x,z,radius,height", Vector)=(.16,.1,.20,.95)
  _FuelC("Fuel C x,z,radius,height", Vector)=(.01,-.19,.16,.65)
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent" }
  Pass
  {
   Name "VolumeFire"
   Cull Front ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Heat,_Smoke,_Seed,_Steps,_Turbulence,_Flow,_Density,_Radiance,_FuelCount;
   float4 _FuelA,_FuelB,_FuelC,_Draft,_FuelBaseY,_WickAspect;
   float _FlameOpacity,_DepthFade;
   float _EmitterCount,_Shape,_TargetStep,_TongueSigma,_TongueBreakup;
   float4 _ProxyScale;
   float4 _Emitters[8];
   float4 _EmitterParams[8];
   float _Field,_Taper,_Fragmentation,_NoiseScale,_BlueBase,_SmokeSpread;
   float4 _LowColor,_MidColor,_HighColor,_CoreColor,_SmokeColor;
   CBUFFER_END
   struct Attributes { float4 positionOS:POSITION; };
   struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; };
   Varyings Vert(Attributes v) { Varyings o; o.positionWS=TransformObjectToWorld(v.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.positionWS); return o; }
   float Hash(float3 p) { p=frac(p*.1031); p+=dot(p,p.yzx+33.33); return frac((p.x+p.y)*p.z); }
   float Noise(float3 p)
   {
    float3 i=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x),f.y),f.z);
   }
   float Fbm(float3 p) { return .57*Noise(p)+.28*Noise(p*2.03+13.1)+.15*Noise(p*4.13+7.3); }
   float2 Field(float3 p,float t,float4 fuel,float seed,float baseY)
   {
    float y=p.y+.5-baseY;
    float h=min(max(.001,1-baseY),max(.001,fuel.w*lerp(.27,1,_Heat)));
    float v=y/h;
    if(y<=0||v>=1.03) return 0;
    float3 q=float3(p.x*5,y*3-t*_Flow,p.z*5)*_NoiseScale+seed;
    float2 bend=float2(Noise(q+float3(11,0,2)),Noise(q+float3(3,7,13)))-.5;
    float2 xz=p.xz-fuel.xy-bend*_Turbulence*.32*saturate(v)-_Draft.xy*saturate(v)*saturate(v);
    float radius=max(.008,fuel.z*lerp(1,.10,pow(saturate(v),max(.1,_Taper))));
    float shape=1-length(xz)/radius;
    // FBM lies in [0,1]; even maximal noise cannot create density here.
    if(shape+_Turbulence*_Fragmentation<=-.12) return 0;
    float n=Fbm(float3(xz.x*13,y*4.4-t*_Flow*2,xz.y*13)*_NoiseScale+seed);
    float tongues=shape+(n-.5)*_Turbulence*_Fragmentation*2;
    float envelope=smoothstep(0,.04,y)*(1-smoothstep(.68,1.03,v));
    float d=smoothstep(-.12,.34,tongues)*envelope*_Heat;
    float temp=saturate(.36+.55*(1-saturate(v))+.20*n+.19*d);
    return float2(d,temp);
   }
   // Wick flame: continuous teardrop with thin root, wider lower body and tapered tip.
   // No fragmented fuel-bed field; low-frequency sway only. Still sampled in 3D.
   float2 WickField(float3 p,float t,float4 fuel,float seed,float baseY)
   {
    float y=p.y+.5-baseY, v=y/min(max(.001,1-baseY),max(.001,fuel.w*lerp(.35,1,_Heat)));
    if(y<=0||v>=1) return 0;
    float2 sway=float2(Noise(float3(t*_Flow,seed,1)),Noise(float3(t*_Flow,seed,7)))-.5;
    float2 xz=p.xz-fuel.xy-(sway*_Turbulence*.18+_Draft.xy)*saturate(v)*saturate(v);
    float bulge=pow(saturate(v/.24),.50)*pow(saturate(1-v),max(.2,_Taper));
    float rad=max(.004,fuel.z*bulge*1.35);
    float d=(1-smoothstep(.55,1,length(xz/max(_WickAspect.xy,float2(.1,.1)))/rad))*smoothstep(0,.025,y)*(1-smoothstep(.92,1,v))*_Heat;
    return float2(d,saturate(.48+.45*(1-saturate(v))));
   }
   float3 HeatColor(float t)
   {
    float3 a=_LowColor.rgb,b=_MidColor.rgb,c=_HighColor.rgb,d=_CoreColor.rgb;
    return lerp(lerp(a,b,smoothstep(.16,.52,t)),lerp(c,d,smoothstep(.78,1,t)),smoothstep(.48,.8,t));
   }
   // v1.4 定向火舌：每个发射源是带朝向的椭圆薄片，根部窄、下部略宽、上部细长并局部断裂。
   // 输出线性发光系数 j（每米）与非负消光 sigma（每米），由调用方用同一透射率积分。
   void Tongues(float3 p,float t,out float3 j,out float sigma)
   {
    j=0; sigma=0;
    float3 pM=p*_ProxyScale.xyz;
    float yB=(p.y+.5)*_ProxyScale.y;
    int count=clamp((int)_EmitterCount,0,8);
    [loop] for(int k=0;k<count;k++)
    {
     float4 e=_Emitters[k], q=_EmitterParams[k];
     float H=max(.02,q.y);
     float v=(yB-q.x)/H;
     if(v<=0||v>=1.05) continue;
     float vv=saturate(v);
     float2 bend=float2(Noise(float3(yB*7-t*_Flow*1.3+q.z*11,q.z*7,1))-.5,
                        Noise(float3(q.z*9,yB*7-t*_Flow*1.3,3))-.5)*_Turbulence*.06*smoothstep(0,.3,vv);
     bend+=_Draft.xy*vv*vv*.06;
     float2 rel=pM.xz-e.xy-bend;
     float ca=cos(q.w), sa=sin(q.w);
     float2 r=float2(rel.x*ca-rel.y*sa,rel.x*sa+rel.y*ca);
     float w=max(.004,e.z*(.55+.45*saturate(vv*1.6))*(1-.62*pow(vv,max(.1,_Taper))));
     float th=max(.002,e.w*(.55+.45*saturate(vv*1.6))*(1-.70*pow(vv,max(.1,_Taper))));
     float sLen=length(float2(r.x/w,r.y/th));
     float3 np=float3(r.x*7,yB*3.3-t*_Flow*2.0,r.y*7)/max(.2,_NoiseScale)+_Seed*.73+q.z*17;
     float warp=Fbm(np);
     // 火舌主体：rim 覆盖范围放宽，root/tip 只做短过渡，breakup 只在上部轻微切分，
     // 避免多重衰减叠加后只剩一条暗线。
     float rim=smoothstep(.14,1.06,1-sLen+(warp-.5)*_Turbulence*.9);
     if(rim<=.001) continue;
     float root=smoothstep(0,.03,vv);
     float tip=1-smoothstep(.86,1.04,vv);
     float body=rim*root*tip;
     float breakup=lerp(1,smoothstep(.16,.62,warp+_TongueBreakup*.45*(1-vv)),smoothstep(.45,.95,vv)*.5);
     float core=smoothstep(.10,.92,1-sLen)*(1-smoothstep(.42,.95,vv))*0.85;
     float reaction=body*breakup*_Heat*q.z;
     float emission=(reaction*1.15+core)*_Heat*_Radiance;
     if(emission<=.001) continue;
     float temp=saturate(.40+.50*(1-vv)+.22*warp);
     j+=HeatColor(temp)*emission;
     sigma+=reaction*_TongueSigma;
    }
   }

   bool Slab(float o,float d,inout float lo,inout float hi)
   {
    if(abs(d)<1e-7) return abs(o)<=.5;
    float a=(-.5-o)/d, b=(.5-o)/d;
    lo=max(lo,min(a,b)); hi=min(hi,max(a,b)); return hi>lo;
   }
   float4 Frag(Varyings i):SV_Target
   {
    if(_Heat<=.0001) return 0;
    // Unit cube [-.5,.5]. Parameter t is WORLD metres even with non-uniform proxy scale.
    float3 dirWS=-GetWorldSpaceNormalizeViewDir(i.positionWS);
    float3 originWS=GetCameraPositionWS();
    if(unity_OrthoParams.w>.5) originWS=i.positionWS-dirWS*dot(i.positionWS-originWS,dirWS);
    float3 ro=TransformWorldToObject(originWS), rd=mul((float3x3)GetWorldToObjectMatrix(),dirWS);
    float lo=0,hi=1e5;
    if(!Slab(ro.x,rd.x,lo,hi)||!Slab(ro.y,rd.y,lo,hi)||!Slab(ro.z,rd.z,lo,hi)) return 0;
    float eyePerMetre=-TransformWorldToViewDir(dirWS,false).z;
    if(eyePerMetre<=1e-6) return 0;
    // Reconstruct opaque world position for both perspective and orthographic depth.
    float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
    float raw=SampleSceneDepth(uv);
    #if UNITY_REVERSED_Z
     float deviceDepth=raw;
     bool hasOpaque=raw>1e-6;
    #else
     float deviceDepth=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
     bool hasOpaque=raw<.999999;
    #endif
    float opaqueLimit=1e5;
    if(hasOpaque)
    {
      float3 opaqueWS=ComputeWorldSpacePosition(uv,deviceDepth,UNITY_MATRIX_I_VP);
      opaqueLimit=dot(opaqueWS-originWS,dirWS);
      hi=min(hi,opaqueLimit);
    }
    float originEye=-TransformWorldToView(originWS).z;
    lo=max(lo,(_ProjectionParams.y-originEye)/eyePerMetre);
    hi=min(hi,(_ProjectionParams.z-originEye)/eyePerMetre);
    if(hi<=lo) return 0;
    // 以米制目标步长与质量上限共同决定样本数，避免窄火舌漏采样或条带。
    float rayLen=hi-lo;
    int steps=clamp((int)_Steps,12,96);
    steps=clamp(min(steps,(int)ceil(rayLen/max(.001,_TargetStep))),12,96);
    float ds=rayLen/steps;
    float3 rgb=0; float trans=1; float t=_Time.y+_Seed*.071;
    // Fixed spatial midpoint sampling, no temporal random flicker. Local normalized density is scaled by actual world distance.
    [loop] for(int k=0;k<steps;k++)
    {
     float sampleT=lo+(k+.5)*ds;
     float3 p=ro+rd*sampleT;
     float surfaceFade=_DepthFade>0?saturate((opaqueLimit-sampleT)/max(_DepthFade,1e-5)):1;
     if(_Smoke>.5)
     {
      float y=p.y+.5;
      float3 q=float3(p.x*7,y*4-t*_Flow,p.z*7)+_Seed;
      float2 bend=(float2(Noise(q+5),Noise(q+13))-.5)*.28*y+_Draft.xy*y*y;
      float width=lerp(.12,max(.12,_SmokeSpread),y);
      float density=smoothstep(.08,.8,1-length(p.xz-bend)/width)*smoothstep(.02,.18,y)*(1-smoothstep(.6,1,y));
      density*=smoothstep(.30,.75,Fbm(q))*_Heat*surfaceFade;
      float sa=1-exp(-density*_Density*ds);
      rgb+=trans*sa*_SmokeColor.rgb; trans*=1-sa;
      if(trans<.015) break;
      continue;
     }
     if(_Shape>.5&&!(_Field>.5&&_Field<1.5))
     {
      float3 j; float sigma;
      Tongues(p,t,j,sigma);
      // sigma 接近 0 时极限是 weight -> ds（纯发光无消光），不能直接跳过整段积分。
      float Ts=exp(-sigma*ds*surfaceFade);
      float weight=sigma>1e-5?(1-Ts)/sigma:ds*surfaceFade;
      rgb+=trans*j*weight;
      trans*=Ts;
      if(trans<.015) break;
      continue;
     }
     float2 a=0,b=0,c=0;
     if(_Field>.5&&_Field<1.5) a=WickField(p,t,_FuelA,_Seed+1,_FuelBaseY.x); else a=Field(p,t,_FuelA,_Seed+1,_FuelBaseY.x);
     if(abs(_Field-1)>.4&&_FuelCount>1.5) b=Field(p,t,_FuelB,_Seed+17,_FuelBaseY.y);
     if(abs(_Field-1)>.4&&_FuelCount>2.5) c=Field(p,t,_FuelC,_Seed+31,_FuelBaseY.z);
     float d=a.x+b.x+c.x;
     // 稀薄的边角样本参与累加会在大体积里糊成一块方雾；低于阈值直接跳过，火焰只剩可见的火舌。
     if(d<=.02) continue;
     float temp=(a.x*a.y+b.x*b.y+c.x*c.y)/max(d,1e-5);
     float boundary=1-smoothstep(.43,.50,max(abs(p.x),abs(p.z)));
     float alpha=1-exp(-d*boundary*_Density*ds*surfaceFade);
     float3 color=HeatColor(temp);
     if(_Field>.5&&_Field<1.5) color=lerp(color,float3(.12,.28,1.1),_BlueBase*(1-smoothstep(.015,.12,p.y+.5-_FuelBaseY.x)));
     rgb+=trans*alpha*color*_Radiance;
     trans*=1-alpha;
     if(trans<.015) break;
    }
    // Internal optical accumulation stays intact; visible flame rarely blocks the background like soot.
    // 定向火舌已按同一透射率积分，不再事后乘 FlameOpacity；旧路径保持原有艺术近似。
    return float4(rgb,_Shape>.5&&_Smoke<=.5?(1-trans):(1-trans)*(_Smoke>.5?1:saturate(_FlameOpacity)));
   }
   ENDHLSL
  }
 }
}
