Shader "Group9/Immersion/MemoryReveal"
{
    Properties
    {
        _BaseMap("Albedo",2D)="white"{} _BaseColor("Tint",Color)=(1,1,1,1)
        _BumpMap("Normal",2D)="bump"{} _BumpScale("Normal strength",Float)=1
        _MetallicGlossMap("Metal/Smooth",2D)="white"{} _Smoothness("Smoothness",Range(0,1))=.5
        _OcclusionMap("Ambient Occlusion (G)",2D)="white"{}
        _Metallic("Metallic",Range(0,1))=0 _Reveal("Memory visibility",Range(0,1))=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);SAMPLER(sampler_OcclusionMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST,_BaseColor;float _BumpScale,_Smoothness,_Metallic,_Reveal;
            CBUFFER_END
            struct A{float4 p:POSITION;float3 n:NORMAL;float4 t:TANGENT;float2 uv:TEXCOORD0;};
            struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float4 t:TEXCOORD2;float2 uv:TEXCOORD3;float fog:TEXCOORD4;};
            V Vert(A i)
            {
                V o;o.w=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(i.n);o.t=float4(TransformObjectToWorldDir(i.t.xyz),i.t.w*GetOddNegativeScale());
                o.uv=TRANSFORM_TEX(i.uv,_BaseMap);o.fog=ComputeFogFactor(o.p.z);return o;
            }
            half4 Frag(V i):SV_Target
            {
                clip(_Reveal-InterleavedGradientNoise(i.p.xy,0)-.00001);
                half4 colour=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
                half4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv);
                half occlusion=SAMPLE_TEXTURE2D(_OcclusionMap,sampler_OcclusionMap,i.uv).g;
                half3 n=normalize(i.n),t=normalize(i.t.xyz),b=cross(n,t)*i.t.w;
                half3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale);
                InputData input=(InputData)0;input.positionWS=i.w;input.normalWS=normalize(mul(normalTS,half3x3(t,b,n)));
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);input.shadowCoord=TransformWorldToShadowCoord(i.w);
                input.bakedGI=SampleSH(input.normalWS);input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);
                input.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;surface.albedo=colour.rgb;surface.alpha=1;
                #ifdef _METALLICSPECGLOSSMAP
                surface.metallic=mask.r;
                #else
                surface.metallic=_Metallic;
                #endif
                surface.smoothness=mask.a*_Smoothness;surface.occlusion=occlusion;
                half4 result=UniversalFragmentPBR(input,surface);result.rgb=MixFog(result.rgb,i.fog);return result;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags {"LightMode"="ShadowCaster"}
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST,_BaseColor;float _BumpScale,_Smoothness,_Metallic,_Reveal;
            CBUFFER_END
            float3 _LightDirection,_LightPosition;
            struct A{float4 p:POSITION;float3 n:NORMAL;};
            struct V{float4 p:SV_POSITION;};
            V ShadowVert(A i)
            {
                V o;float3 w=TransformObjectToWorld(i.p.xyz);float3 n=TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 light=normalize(_LightPosition-w);
                #else
                float3 light=_LightDirection;
                #endif
                o.p=TransformWorldToHClip(ApplyShadowBias(w,n,light));o.p=ApplyShadowClamping(o.p);return o;
            }
            half4 ShadowFrag(V i):SV_Target
            {
                clip(_Reveal-InterleavedGradientNoise(i.p.xy,0)-.00001);return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST,_BaseColor;float _BumpScale,_Smoothness,_Metallic,_Reveal;
            CBUFFER_END
            struct A{float4 p:POSITION;};
            struct V{float4 p:SV_POSITION;};
            V DepthVert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);return o;}
            half DepthFrag(V i):SV_Target
            {
                clip(_Reveal-InterleavedGradientNoise(i.p.xy,0)-.00001);return i.p.z;
            }
            ENDHLSL
        }
    }
}
