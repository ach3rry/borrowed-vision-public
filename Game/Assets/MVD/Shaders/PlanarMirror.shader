// Dedicated flat mirror glass. The frame keeps its existing PBR material; only the glass
// submesh uses this shader. Reflection texture/matrix are written per-renderer by
// PlanarReflectionSurface, so shared materials are not dirtied at runtime.
Shader "Group9/Rendering/PlanarMirror"
{
    Properties
    {
        _BaseColor ("Fallback / aged glass tint", Color) = (0.09, 0.10, 0.10, 1)
        _ReflectionTex ("Planar reflection", 2D) = "black" {}
        _ReflectionValid ("Reflection available", Float) = 0
        _Reflectance ("Reflectance", Range(0, 1)) = 0.88
        _GrimeMap ("Grime mask (white = grime)", 2D) = "black" {}
        _GrimeStrength ("Grime strength", Range(0, 1)) = 0.12
        _ReflectionTint ("Reflection tint", Color) = (0.97, 0.98, 0.98, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "PlanarMirrorForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ReflectionTex); SAMPLER(sampler_ReflectionTex);
            TEXTURE2D(_GrimeMap); SAMPLER(sampler_GrimeMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _ReflectionTint, _GrimeMap_ST;
                float _ReflectionValid, _Reflectance, _GrimeStrength;
                float4x4 _WorldToReflectionClip;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _GrimeMap);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_ReflectionValid < 0.5) return half4(_BaseColor.rgb, 1);
                float4 projected = mul(_WorldToReflectionClip, float4(input.positionWS, 1));
                if (projected.w <= 0.0001) return half4(_BaseColor.rgb, 1);
                float2 uv = ComputeNormalizedDeviceCoordinates(input.positionWS, _WorldToReflectionClip);
                if (any(uv < 0) || any(uv > 1)) return half4(_BaseColor.rgb, 1);
                half3 reflected = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, uv).rgb;
                half grime = SAMPLE_TEXTURE2D(_GrimeMap, sampler_GrimeMap, input.uv).r;
                half weight = saturate(_Reflectance * (1 - grime * _GrimeStrength));
                return half4(lerp(_BaseColor.rgb, reflected * _ReflectionTint.rgb, weight), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
