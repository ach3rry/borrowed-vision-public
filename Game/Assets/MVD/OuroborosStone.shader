// 衔尾蛇门楣裂纹发光石材 v1（写实参考：黑岩中的橙红高温裂隙）。
// 暗岩底色 + 双层程序裂隙脉（主干+分支）+ 激活蔓延 + 余烬闪烁。Unlit：教堂内昏暗环境
// 下石体近黑、只有裂隙在发光，与参考图一致；后续若需受光再升级 URP Lit 混合。
Shader "MVD/Ouroboros/CrackStone"
{
 Properties
 {
  _BaseMap("Rock base", 2D) = "black" {}
  _RockTint("Rock tint", Color) = (.16, .15, .14, 1)
  _VeinScale("Vein scale", Float) = 9
  _BranchScale("Branch scale", Float) = 23
  _CrackWidth("Crack width", Range(.005, .12)) = .045
  _BranchWidth("Branch width", Range(.002, .08)) = .02
  _Activation("Activation", Range(0, 1)) = 0
  _CharDarken("Char darken", Range(0, 1)) = .75
  _EmberColor("Ember (edges)", Color) = (1, .30, .04, 1)
  _CoreColor("Core (hot)", Color) = (2.2, 1.05, .30, 1)
  _Intensity("Emission intensity", Float) = 3.2
  _PulseSpeed("Pulse speed", Float) = 2.1
  _Seed("Seed", Float) = 0
  [HideInInspector] _Surface("__surface", Float) = 0
  [HideInInspector] _Blend("__blend", Float) = 0
  [HideInInspector] _SrcBlend("__src", Float) = 1
  [HideInInspector] _DstBlend("__dst", Float) = 0
  [HideInInspector] _ZWrite("__zw", Float) = 1
  [HideInInspector] _Cull("__cull", Float) = 2
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass
  {
   Name "CrackStone"
   Cull Back
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

   CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST, _RockTint, _EmberColor, _CoreColor;
   float _VeinScale, _BranchScale, _CrackWidth, _BranchWidth, _Activation, _CharDarken, _Intensity, _PulseSpeed, _Seed;
   CBUFFER_END
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

   float Hash(float3 p) { p=frac(p*.1031); p+=dot(p,p.yzx+33.33); return frac((p.x+p.y)*p.z); }
   float Noise(float3 p)
   {
    float3 i=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x),f.y),f.z);
   }
   float Fbm(float3 p) { return .55*Noise(p)+.27*Noise(p*2.07+11.3)+.18*Noise(p*4.31+5.7); }
   // 山脊噪声：|2*fbm-1| 的脊线正是裂隙走向，两层尺度做出主干+分支。
   float Ridged(float3 p)
   {
    float a=1-abs(2*Fbm(p)-1);
    float b=1-abs(2*Fbm(p*2.4+7.7)-1);
    return max(a, b*.72);
   }

   struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float3 normalOS:NORMAL; };
   struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 positionWS:TEXCOORD1; float3 normalWS:TEXCOORD2; };

   Varyings Vert(Attributes v)
   {
    Varyings o;
    o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.positionWS);
    o.uv=TRANSFORM_TEX(v.uv, _BaseMap);
    o.normalWS=TransformObjectToWorldNormal(v.normalOS);
    return o;
   }

   float4 Frag(Varyings i):SV_Target
   {
    // UV 为主，法线方向补第三维，避免纯平面噪声在大模型上被拉伸。
    float3 p=float3(i.uv*_VeinScale, i.normalWS.y*_VeinScale*.6+_Seed);
    float ridge=Ridged(p);
    float branch=Ridged(float3(i.uv*_BranchScale, _Seed*1.7));

    // 激活度抬升裂隙宽度并点亮更多分支：未激活时只有隐约冷纹。
    float spread=_Activation;
    float mainW=_CrackWidth*(.25+.75*spread);
    float branchW=_BranchWidth*(.1+.9*spread);
    float vein=smoothstep(1-mainW, 1-mainW*.25, ridge);
    float veins=max(vein, smoothstep(1-branchW, 1-branchW*.3, branch)*.62*smoothstep(.35, .75, spread));

    // 焦黑：激活裂隙附近的岩石烧黑，边缘留一点余温红。
    float char=smoothstep(0, mainW*4+branchW*2, veins)*(1-veins*.4);
    float3 rock=SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb*_RockTint.rgb;
    rock*=1-_CharDarken*char;
    rock+=float3(.18,.03,.01)*char*.35;

    // 余烬温度场：主干更热、随机脉段偏冷、整体缓慢脉动+微闪。
    float flicker=Noise(float3(i.uv*37, floor(_Time.y*8)+_Seed))*.5+.5;
    float pulse=.78+.22*sin(_Time.y*_PulseSpeed+_Seed);
    float heat=vein*1.0+veins*.5;
    float3 ember=lerp(_EmberColor.rgb, _CoreColor.rgb, saturate(vein*spread*.9+.1*flicker));
    float3 emission=ember*veins*_Intensity*pulse*(.8+.2*flicker)*smoothstep(.05,.5,spread+.08);

    // 微弱环境可见度：接近全黑里岩石轮廓仍读得出。
    float3 col=rock*(.55+.45*i.normalWS.y)+emission;
    return float4(col, 1);
   }
   ENDHLSL
  }
 }
 Fallback "Universal Render Pipeline/Lit"
}
