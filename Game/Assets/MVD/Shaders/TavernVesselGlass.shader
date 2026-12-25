// 酒馆杯瓶的薄玻璃表现：Fresnel 边缘、屏幕折射、轻微主光高光。
// 不写 ZWrite，不改变杯量/交互；只替换 vesselGlass 的材质着色器。
Shader "MVD/Tavern Vessel Glass"
{
    Properties
    {
        _BaseMap ("Base", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (0.62, 0.78, 0.74, 0.24)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _Refraction ("Screen Refraction", Range(0, 0.08)) = 0.012
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4
        _RimColor ("Rim Tint", Color) = (0.82, 0.95, 0.90, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Smoothness;
                float _Refraction;
                float _FresnelPower;
                float4 _RimColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 view = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                float fresnel = pow(1.0 - saturate(dot(normal, view)), _FresnelPower);

                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 offset = normal.xy * _Refraction;
                half3 behind = SAMPLE_TEXTURE2D(_CameraOpaqueTexture, sampler_CameraOpaqueTexture,
                    saturate(screen + offset)).rgb;
                half3 tint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;

                Light mainLight = GetMainLight();
                float3 halfVector = SafeNormalize(mainLight.direction + view);
                float specular = pow(saturate(dot(normal, halfVector)), max(8.0, _Smoothness * 128.0)) * _Smoothness;

                half3 environment = GlossyEnvironmentReflection(reflect(-view, normal), 1.0 - _Smoothness, 1.0);
                half3 color = behind * tint + _RimColor.rgb * fresnel * .75 + mainLight.color * specular * .5
                    + environment * (.22 + fresnel * .78);
                half alpha = saturate(_BaseColor.a + fresnel * .7);
                color = MixFog(color, ComputeFogFactor(input.positionCS.z));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
