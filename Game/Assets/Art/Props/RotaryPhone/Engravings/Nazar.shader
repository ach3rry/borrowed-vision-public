Shader "MVD/Nazar Enamel"
{
    Properties
    {
        _BaseColor("Cobalt", Color)=(.035,.16,.36,1)
        _Ivory("Ivory", Color)=(.89,.82,.67,1)
        _Iris("Iris", Color)=(.16,.55,.61,1)
        _Brass("Brass", Color)=(.79,.59,.31,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Ivory, _Iris, _Brass;
            CBUFFER_END
            struct Varyings {
                float4 clipPos:SV_POSITION;
                float3 world:TEXCOORD0;
                float2 xy:TEXCOORD1;
                half fog:TEXCOORD2;
            };
            Varyings Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clipPos=TransformWorldToHClip(o.world);
                o.xy=float2(1-2*uv.x,2*uv.y-1);
                o.fog=ComputeFogFactor(o.clipPos.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float r=length(i.xy);
                float aa=max(fwidth(r)*.55,.001);
                float2 dir=i.xy/max(r,.001);
                float wave=.006*sin(12*i.xy.x+3*i.xy.y)*cos(9*i.xy.y);
                float eye=r+wave;
                float brass=1-smoothstep(.016-aa,.016+aa,abs(r-.895));
                brass=max(brass,1-smoothstep(.012-aa,.012+aa,abs(eye-.624)));
                half3 enamel=lerp(_Ivory.rgb,_BaseColor.rgb,smoothstep(.624-aa,.624+aa,eye));
                float iris=length(i.xy-float2(.014,.019))+wave;
                half3 blue=_Iris.rgb*(.86+.14*sin(30*iris)+.065*sin(41*dir.x+22*dir.y));
                enamel=lerp(blue,enamel,smoothstep(.393-aa,.393+aa,iris));
                enamel=lerp(half3(.003,.006,.012),enamel,smoothstep(.194-aa,.194+aa,iris));
                float bevel=clamp((r-.895)*45,-1,1)*brass;
                SurfaceData s=(SurfaceData)0;
                s.albedo=lerp(enamel,_Brass.rgb,brass);
                s.metallic=brass*.78;
                s.smoothness=lerp(.63,.46,brass);
                s.normalTS=half3(0,0,1);
                s.alpha=1;
                s.occlusion=1;
                InputData d=(InputData)0;
                d.positionWS=i.world;
                d.normalWS=TransformObjectToWorldNormal(float3(i.xy*.32+dir*bevel,1));
                d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                d.shadowCoord=TransformWorldToShadowCoord(i.world);
                d.bakedGI=SampleSH(d.normalWS);
                d.shadowMask=half4(1,1,1,1);
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clipPos);
                d.vertexLighting=VertexLighting(i.world,d.normalWS);
                half4 c=UniversalFragmentPBR(d,s);
                return half4(MixFog(c.rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
