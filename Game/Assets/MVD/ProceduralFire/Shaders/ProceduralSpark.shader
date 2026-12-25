Shader "MVD/Procedural Fire/Spark"
{
 Properties { _Color("HDR tint", Color)=(2.2,.6,.08,1) }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
  Pass
  {
   Cull Off ZWrite Off Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _Color;
   CBUFFER_END
   struct A {float4 p:POSITION;float2 uv:TEXCOORD0;float4 col:COLOR;};
   struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float4 col:COLOR;};
   V Vert(A a){V v;v.p=TransformObjectToHClip(a.p.xyz);v.uv=a.uv;v.col=a.col;return v;}
   float4 Frag(V v):SV_Target {float2 q=v.uv*2-1; float a=exp(-dot(q,q)*5)*saturate(1-dot(q,q))*v.col.a;return float4(_Color.rgb*v.col.rgb*a,a);}
   ENDHLSL
  }
 }
}
